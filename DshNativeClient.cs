using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DshNativeClient
{
    internal sealed class SavedConfig
    {
        public string server { get; set; }
        public string token { get; set; }
    }

    internal static class ConfigStore
    {
        private static string ConfigPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DshNativeClient");
                return Path.Combine(dir, "config.json");
            }
        }

        public static void Load(out string server, out string token)
        {
            server = "";
            token = "";
            try
            {
                if (!File.Exists(ConfigPath)) return;
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                SavedConfig config = serializer.Deserialize<SavedConfig>(File.ReadAllText(ConfigPath, Encoding.UTF8));
                if (config == null) return;
                if (config.server != null) server = config.server;
                if (!string.IsNullOrEmpty(config.token))
                {
                    byte[] data = Convert.FromBase64String(config.token);
                    byte[] clear = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
                    token = Encoding.UTF8.GetString(clear);
                }
            }
            catch
            {
                // A missing/corrupt config or a different Windows account is treated as no saved token.
            }
        }

        public static void Save(string server, string token)
        {
            try
            {
                string dir = Path.GetDirectoryName(ConfigPath);
                Directory.CreateDirectory(dir);
                string encrypted = "";
                if (!string.IsNullOrEmpty(token))
                {
                    byte[] clear = Encoding.UTF8.GetBytes(token);
                    byte[] data = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
                    encrypted = Convert.ToBase64String(data);
                }
                SavedConfig config = new SavedConfig();
                config.server = server ?? "";
                config.token = encrypted;
                File.WriteAllText(ConfigPath, new JavaScriptSerializer().Serialize(config), Encoding.UTF8);
            }
            catch
            {
                // Saving is best-effort; chatting must still work when AppData is read-only.
            }
        }
    }

    internal static class ProtocolClient
    {
        public delegate void EventCallback(string eventName, Dictionary<string, object> data);

        private static string JsonString(Dictionary<string, object> data, string key)
        {
            if (data == null) return "";
            object value;
            if (!data.TryGetValue(key, out value) || value == null) return "";
            return Convert.ToString(value);
        }

        private static string ErrorMessage(WebException error)
        {
            if (error.Response == null) return error.Message;
            try
            {
                using (Stream stream = error.Response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    Dictionary<string, object> data =
                        new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(body);
                    string message = JsonString(data, "error");
                    if (!string.IsNullOrEmpty(message)) return message;
                }
            }
            catch
            {
                // Fall through to the HTTP status line.
            }
            return error.Message;
        }

        public static void StreamChat(
            string server,
            string token,
            string message,
            string sessionId,
            EventCallback callback)
        {
            string baseUrl = server.Trim().TrimEnd('/');
            Uri uri = new Uri(baseUrl + "/v1/chat");
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.Method = "POST";
            request.Accept = "text/event-stream";
            request.ContentType = "application/json; charset=utf-8";
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 15 * 60 * 1000 + 30000;
            request.KeepAlive = false;
            request.AllowReadStreamBuffering = false;
            request.ServicePoint.Expect100Continue = false;

            Dictionary<string, object> requestBody = new Dictionary<string, object>();
            requestBody["message"] = message;
            if (!string.IsNullOrEmpty(sessionId)) requestBody["session_id"] = sessionId;
            byte[] bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(requestBody));
            request.ContentLength = bytes.Length;
            using (Stream requestStream = request.GetRequestStream())
            {
                requestStream.Write(bytes, 0, bytes.Length);
            }

            WebResponse response;
            try
            {
                response = request.GetResponse();
            }
            catch (WebException error)
            {
                throw new Exception(ErrorMessage(error));
            }

            using (response)
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                string eventName = null;
                StringBuilder data = new StringBuilder();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0)
                    {
                        if (eventName != null) Dispatch(eventName, data.ToString(), callback);
                        eventName = null;
                        data.Length = 0;
                        continue;
                    }
                    if (line.StartsWith(":")) continue;
                    if (line.StartsWith("event:"))
                    {
                        eventName = line.Substring(6).Trim();
                    }
                    else if (line.StartsWith("data:"))
                    {
                        if (data.Length > 0) data.Append("\n");
                        data.Append(line.Substring(5).TrimStart());
                    }
                }
                if (eventName != null) Dispatch(eventName, data.ToString(), callback);
            }
        }

        private static void Dispatch(string eventName, string json, EventCallback callback)
        {
            Dictionary<string, object> data;
            try
            {
                data = string.IsNullOrEmpty(json)
                    ? new Dictionary<string, object>()
                    : new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            }
            catch
            {
                data = new Dictionary<string, object>();
                data["raw"] = json;
            }
            callback(eventName, data);
        }

        public static string GetString(Dictionary<string, object> data, string key)
        {
            return JsonString(data, key);
        }
    }

    internal sealed class ChatForm : Form
    {
        private readonly TextBox txtServer;
        private readonly TextBox txtToken;
        private readonly RichTextBox rtbLog;
        private readonly TextBox txtInput;
        private readonly Button btnSend;
        private readonly Button btnSave;
        private readonly Button btnNew;
        private readonly Label lblSession;
        private readonly Label lblStatus;
        private string sessionId;
        private bool busy;

        public ChatForm(string server, string token)
        {
            Text = "DSH Native - Win32 Client";
            Font = new Font("Microsoft YaHei", 9.5F);
            ClientSize = new Size(980, 720);
            MinimumSize = new Size(780, 540);
            StartPosition = FormStartPosition.CenterScreen;
            sessionId = Guid.NewGuid().ToString();

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 128));
            Controls.Add(root);

            Panel top = new Panel();
            top.Dock = DockStyle.Fill;
            top.Padding = new Padding(10, 8, 10, 4);
            root.Controls.Add(top, 0, 0);

            FlowLayoutPanel settings = new FlowLayoutPanel();
            settings.Dock = DockStyle.Top;
            settings.Height = 36;
            settings.WrapContents = false;
            top.Controls.Add(settings);

            Label serverLabel = new Label();
            serverLabel.Text = "服务器";
            serverLabel.AutoSize = true;
            serverLabel.Margin = new Padding(0, 7, 4, 0);
            settings.Controls.Add(serverLabel);

            txtServer = new TextBox();
            txtServer.Width = 420;
            txtServer.Text = string.IsNullOrEmpty(server) ? "http://127.0.0.1:8766" : server;
            txtServer.Margin = new Padding(0, 3, 14, 0);
            settings.Controls.Add(txtServer);

            Label tokenLabel = new Label();
            tokenLabel.Text = "令牌";
            tokenLabel.AutoSize = true;
            tokenLabel.Margin = new Padding(0, 7, 4, 0);
            settings.Controls.Add(tokenLabel);

            txtToken = new TextBox();
            txtToken.Width = 230;
            txtToken.UseSystemPasswordChar = true;
            txtToken.Text = token ?? "";
            txtToken.Margin = new Padding(0, 3, 14, 0);
            settings.Controls.Add(txtToken);

            btnSave = new Button();
            btnSave.Text = "保存配置";
            btnSave.Width = 100;
            btnSave.Height = 28;
            btnSave.Margin = new Padding(0, 1, 0, 0);
            btnSave.Click += BtnSaveClick;
            settings.Controls.Add(btnSave);

            Panel sessionRow = new Panel();
            sessionRow.Dock = DockStyle.Fill;
            top.Controls.Add(sessionRow);

            lblSession = new Label();
            lblSession.AutoSize = true;
            lblSession.Dock = DockStyle.Left;
            lblSession.ForeColor = SystemColors.GrayText;
            lblSession.Location = new Point(0, 8);
            sessionRow.Controls.Add(lblSession);
            UpdateSessionLabel();

            btnNew = new Button();
            btnNew.Text = "新会话";
            btnNew.Width = 100;
            btnNew.Height = 28;
            btnNew.Dock = DockStyle.Right;
            btnNew.Click += BtnNewClick;
            sessionRow.Controls.Add(btnNew);

            rtbLog = new RichTextBox();
            rtbLog.Dock = DockStyle.Fill;
            rtbLog.ReadOnly = true;
            rtbLog.BackColor = Color.FromArgb(250, 250, 250);
            rtbLog.BorderStyle = BorderStyle.FixedSingle;
            rtbLog.DetectUrls = false;
            rtbLog.Font = new Font("Microsoft YaHei", 10F);
            rtbLog.HideSelection = false;
            root.Controls.Add(rtbLog, 0, 1);

            TableLayoutPanel bottom = new TableLayoutPanel();
            bottom.Dock = DockStyle.Fill;
            bottom.Padding = new Padding(10, 8, 10, 10);
            bottom.ColumnCount = 2;
            bottom.RowCount = 2;
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
            bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            root.Controls.Add(bottom, 0, 2);

            txtInput = new TextBox();
            txtInput.Dock = DockStyle.Fill;
            txtInput.Multiline = true;
            txtInput.AcceptsReturn = true;
            txtInput.ScrollBars = ScrollBars.Vertical;
            txtInput.Font = new Font("Microsoft YaHei", 10F);
            txtInput.KeyDown += TxtInputKeyDown;
            bottom.Controls.Add(txtInput, 0, 0);
            bottom.SetRowSpan(txtInput, 2);

            btnSend = new Button();
            btnSend.Text = "发送";
            btnSend.Dock = DockStyle.Fill;
            btnSend.Click += BtnSendClick;
            btnSend.Margin = new Padding(8, 0, 0, 6);
            bottom.Controls.Add(btnSend, 1, 0);

            lblStatus = new Label();
            lblStatus.Text = "就绪 · Ctrl+Enter 发送";
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.AutoEllipsis = true;
            lblStatus.ForeColor = SystemColors.GrayText;
            lblStatus.Margin = new Padding(8, 0, 0, 0);
            bottom.Controls.Add(lblStatus, 1, 1);

            FormClosing += delegate { ConfigStore.Save(txtServer.Text, txtToken.Text); };
            Shown += delegate { txtInput.Focus(); };
        }

        private void UpdateSessionLabel()
        {
            string shortId = sessionId.Length > 8 ? sessionId.Substring(0, 8) : sessionId;
            lblSession.Text = "会话：" + shortId + "…";
        }

        private void OnUi(Action action)
        {
            if (IsDisposed || Disposing) return;
            try
            {
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (InvalidOperationException)
            {
                // The form closed while a background event was being delivered.
            }
        }

        private void SetStatus(string text, Color color)
        {
            OnUi(delegate
            {
                lblStatus.Text = text;
                lblStatus.ForeColor = color;
            });
        }

        private void AppendBlock(string title, string text, Color color)
        {
            OnUi(delegate
            {
                if (rtbLog.TextLength > 0) rtbLog.AppendText("\n");
                rtbLog.SelectionStart = rtbLog.TextLength;
                rtbLog.SelectionColor = color;
                rtbLog.AppendText(title + "\n" + text + "\n");
                rtbLog.SelectionColor = rtbLog.ForeColor;
                rtbLog.SelectionStart = rtbLog.TextLength;
                rtbLog.ScrollToCaret();
            });
        }

        private void AppendInfo(string text)
        {
            OnUi(delegate
            {
                rtbLog.SelectionStart = rtbLog.TextLength;
                rtbLog.SelectionColor = SystemColors.GrayText;
                rtbLog.AppendText(text + "\n");
                rtbLog.SelectionColor = rtbLog.ForeColor;
                rtbLog.SelectionStart = rtbLog.TextLength;
                rtbLog.ScrollToCaret();
            });
        }

        private void BtnSaveClick(object sender, EventArgs e)
        {
            ConfigStore.Save(txtServer.Text.Trim(), txtToken.Text.Trim());
            SetStatus("配置已保存", Color.DimGray);
        }

        private void BtnNewClick(object sender, EventArgs e)
        {
            if (busy) return;
            sessionId = Guid.NewGuid().ToString();
            UpdateSessionLabel();
            rtbLog.Clear();
            AppendInfo("已开始新会话。");
            txtInput.Focus();
        }

        private void TxtInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                StartSend();
            }
        }

        private void BtnSendClick(object sender, EventArgs e)
        {
            StartSend();
        }

        private void StartSend()
        {
            if (busy) return;
            string message = txtInput.Text.Trim();
            string server = txtServer.Text.Trim();
            string token = txtToken.Text.Trim();
            if (message.Length == 0) return;
            if (server.Length == 0 || token.Length == 0)
            {
                AppendInfo("请先填写 Host 桥接器地址和访问令牌。");
                return;
            }
            busy = true;
            btnSend.Enabled = false;
            btnNew.Enabled = false;
            txtInput.Enabled = false;
            SetStatus("DSH 正在处理…", Color.DarkOrange);
            AppendBlock("你", message, Color.RoyalBlue);
            txtInput.Clear();
            ConfigStore.Save(server, token);
            string currentSession = sessionId;
            bool[] assistantSeen = new bool[] { false };
            bool[] hadError = new bool[] { false };

            Thread worker = new Thread(delegate()
            {
                try
                {
                    ProtocolClient.StreamChat(server, token, message, currentSession,
                        delegate(string eventName, Dictionary<string, object> data)
                        {
                            if (eventName == "session")
                            {
                                string newId = ProtocolClient.GetString(data, "sessionId");
                                if (!string.IsNullOrEmpty(newId) && newId != sessionId)
                                {
                                    sessionId = newId;
                                    OnUi(UpdateSessionLabel);
                                }
                            }
                            else if (eventName == "assistant")
                            {
                                string text = ProtocolClient.GetString(data, "text");
                                if (!string.IsNullOrEmpty(text))
                                {
                                    assistantSeen[0] = true;
                                    AppendBlock("DSH", text, Color.FromArgb(0, 105, 92));
                                }
                            }
                            else if (eventName == "status")
                            {
                                string status = ProtocolClient.GetString(data, "status");
                                if (status == "running")
                                    SetStatus("DSH 正在处理…", Color.DarkOrange);
                                else if (status == "idle")
                                    SetStatus("正在收尾…", Color.DimGray);
                            }
                            else if (eventName == "activity")
                            {
                                string kind = ProtocolClient.GetString(data, "type");
                                string name = ProtocolClient.GetString(data, "name");
                                string label = string.IsNullOrEmpty(name) ? kind : kind + " " + name;
                                SetStatus(label, Color.DimGray);
                            }
                            else if (eventName == "error")
                            {
                                hadError[0] = true;
                                string error = ProtocolClient.GetString(data, "message");
                                AppendBlock("错误", string.IsNullOrEmpty(error) ? "未知错误" : error, Color.Firebrick);
                            }
                        });
                    if (!assistantSeen[0] && !hadError[0])
                    {
                        AppendInfo("（本轮没有文本回复）");
                    }
                }
                catch (Exception error)
                {
                    hadError[0] = true;
                    AppendBlock("请求失败", error.Message, Color.Firebrick);
                }
                finally
                {
                    OnUi(delegate
                    {
                        busy = false;
                        btnSend.Enabled = true;
                        btnNew.Enabled = true;
                        txtInput.Enabled = true;
                        SetStatus(hadError[0] ? "出错 · 可重试" : "就绪 · Ctrl+Enter 发送", hadError[0] ? Color.Firebrick : SystemColors.GrayText);
                        if (!IsDisposed) txtInput.Focus();
                    });
                }
            });
            worker.IsBackground = true;
            worker.Start();
        }
    }

    internal static class Program
    {
        private static void SelfTest(string output, string server, string token, string message)
        {
            StringBuilder transcript = new StringBuilder();
            try
            {
                Console.WriteLine("DSH native selftest starting");
                ProtocolClient.StreamChat(server, token, message, null,
                    delegate(string eventName, Dictionary<string, object> data)
                    {
                        transcript.Append(eventName);
                        transcript.Append(": ");
                        transcript.Append(new JavaScriptSerializer().Serialize(data));
                        transcript.Append("\n");
                    });
                File.WriteAllText(output, transcript.ToString(), new UTF8Encoding(false));
                Console.WriteLine("DSH native selftest OK");
                Environment.ExitCode = 0;
            }
            catch (Exception error)
            {
                File.WriteAllText(output, "ERROR: " + error.Message + "\n", new UTF8Encoding(false));
                Console.Error.WriteLine("DSH native selftest failed: " + error);
                Environment.ExitCode = 1;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // TLS 1.2 is required by the public HTTPS deployments documented in the README.
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            ServicePointManager.Expect100Continue = false;

            string server = null;
            string token = null;
            string selfTestOutput = null;
            string message = "请只回复：WIN32_OK";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--server" && i + 1 < args.Length) server = args[++i];
                else if (args[i] == "--token" && i + 1 < args.Length) token = args[++i];
                else if (args[i] == "--selftest" && i + 1 < args.Length) selfTestOutput = args[++i];
                else if (args[i] == "--message" && i + 1 < args.Length) message = args[++i];
            }

            string savedServer;
            string savedToken;
            ConfigStore.Load(out savedServer, out savedToken);
            if (string.IsNullOrEmpty(server)) server = savedServer;
            if (string.IsNullOrEmpty(token)) token = savedToken;

            if (!string.IsNullOrEmpty(selfTestOutput))
            {
                SelfTest(selfTestOutput, server ?? "", token ?? "", message);
                return Environment.ExitCode;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ChatForm(server ?? "", token ?? ""));
            return 0;
        }
    }
}
