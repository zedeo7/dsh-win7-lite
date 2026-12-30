using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace DshNativeClient
{
    internal sealed class ChatForm : Form
    {
        private enum ConnectionState
        {
            Unconfigured,
            Untested,
            Working,
            Connected,
            Failed
        }

        private const string DefaultFooter = "Ctrl+Enter 发送  ·  Enter 换行  ·  右键气泡可复制消息";

        private TextBox txtServer;
        private TextBox txtToken;
        private TextBox txtInput;
        private CheckBox chkShowToken;
        private RoundedButton btnTest;
        private RoundedButton btnSave;
        private RoundedButton btnNew;
        private RoundedButton btnSend;
        private RoundedButton btnCopy;
        private StatusDot dotConnection;
        private Label lblConnection;
        private Label lblConnectionDetail;
        private Label lblSession;
        private Label lblInputHint;
        private Label lblFooter;
        private LinkLabel lnkAutoDetect;
        private LinkLabel lnkPinggyHelp;
        private ChatView chatView;
        private System.Windows.Forms.Timer footerTimer;
        private System.Windows.Forms.Timer discoveryTimer;
        private string sessionId;
        private bool busy;
        private bool probing;
        private bool discovering;
        private readonly bool previewMode;
        private HealthInfo lastHealth;
        private RelayAnnouncement lastAnnouncement;

        public ChatForm(string server, string token)
            : this(server, token, false)
        {
        }

        public ChatForm(string server, string token, bool preview)
        {
            previewMode = preview;
            Font = new Font("Microsoft YaHei", 9.5F, FontStyle.Regular);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "DSH Win7 Lite  ·  v" + AppInfo.Version;
            BackColor = Theme.Canvas;
            ClientSize = new Size(1100, 690);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            sessionId = Guid.NewGuid().ToString();

            footerTimer = new System.Windows.Forms.Timer();
            footerTimer.Interval = 3500;
            discoveryTimer = new System.Windows.Forms.Timer();
            discoveryTimer.Interval = 7000;

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Canvas;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.Margin = new Padding(0);
            root.Padding = new Padding(0);
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 308F));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Controls.Add(root);

            BuildSidebar(root);
            BuildMain(root);

            txtServer.Text = server ?? "";
            txtToken.Text = token ?? "";
            AttachEvents();

            UpdateSessionLabel();
            UpdateInputHint();
            UpdateControls();
            if (txtServer.Text.Trim().Length == 0 || txtToken.Text.Trim().Length == 0)
            {
                SetConnectionState(
                    ConnectionState.Unconfigured,
                    "待配置",
                    "正在自动检测 Pinggy 地址；也可手动粘贴地址和访问令牌。");
            }
            else
            {
                SetConnectionState(
                    ConnectionState.Untested,
                    "尚未测试",
                    "点击“测试连接”检查当前地址是否仍然有效。");
            }
        }

        private void BuildSidebar(TableLayoutPanel root)
        {
            Panel sidebar = new Panel();
            sidebar.Dock = DockStyle.Fill;
            sidebar.BackColor = Theme.White;
            sidebar.AutoScroll = true;
            sidebar.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.Border, 1F))
                {
                    e.Graphics.DrawLine(pen, sidebar.ClientSize.Width - 1, 0, sidebar.ClientSize.Width - 1, sidebar.ClientSize.Height);
                }
            };
            root.Controls.Add(sidebar, 0, 0);

            BrandMark mark = new BrandMark();
            mark.Location = new Point(22, 21);
            mark.Size = new Size(38, 38);
            mark.BackColor = Theme.White;
            sidebar.Controls.Add(mark);

            Label brand = new Label();
            brand.AutoSize = true;
            brand.Text = "DSH Win7 Lite";
            brand.Font = new Font(Font.FontFamily, 14.5F, FontStyle.Bold);
            brand.ForeColor = Theme.Ink;
            brand.BackColor = Theme.White;
            brand.Location = new Point(70, 20);
            sidebar.Controls.Add(brand);

            Label subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.Text = "Native Client  ·  v" + AppInfo.Version;
            subtitle.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            subtitle.ForeColor = Theme.Muted;
            subtitle.BackColor = Theme.White;
            subtitle.Location = new Point(71, 48);
            sidebar.Controls.Add(subtitle);

            CardPanel connectionCard = new CardPanel();
            connectionCard.Location = new Point(18, 84);
            connectionCard.Size = new Size(272, 354);
            connectionCard.BackColor = Theme.White;
            connectionCard.FillColor = Theme.Field;
            connectionCard.BorderColor = Theme.Border;
            connectionCard.CornerRadius = 16;
            sidebar.Controls.Add(connectionCard);

            Label connectionTitle = new Label();
            connectionTitle.AutoSize = true;
            connectionTitle.Text = "连接";
            connectionTitle.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold);
            connectionTitle.ForeColor = Theme.Ink;
            connectionTitle.BackColor = Theme.Field;
            connectionTitle.Location = new Point(16, 14);
            connectionCard.Controls.Add(connectionTitle);

            Label modePill = new Label();
            modePill.AutoSize = true;
            modePill.Text = "PINGGY HTTPS";
            modePill.Font = new Font(Font.FontFamily, 7.25F, FontStyle.Bold);
            modePill.ForeColor = Theme.UserTitle;
            modePill.BackColor = Theme.UserFill;
            modePill.Padding = new Padding(7, 3, 7, 3);
            modePill.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            modePill.Location = new Point(connectionCard.Width - 16 - 100, 13);
            connectionCard.Controls.Add(modePill);

            dotConnection = new StatusDot();
            dotConnection.BackColor = Theme.Field;
            dotConnection.Location = new Point(16, 46);
            connectionCard.Controls.Add(dotConnection);

            lblConnection = new Label();
            lblConnection.AutoSize = true;
            lblConnection.Text = "待配置";
            lblConnection.Font = new Font(Font.FontFamily, 9.25F, FontStyle.Bold);
            lblConnection.ForeColor = Theme.Muted;
            lblConnection.BackColor = Theme.Field;
            lblConnection.Location = new Point(36, 42);
            connectionCard.Controls.Add(lblConnection);

            btnTest = new RoundedButton();
            btnTest.Kind = ButtonKind.Secondary;
            btnTest.Text = "测试连接";
            btnTest.Font = new Font(Font.FontFamily, 8.5F, FontStyle.Regular);
            btnTest.BackColor = Theme.Field;
            btnTest.CornerRadius = 10;
            btnTest.Size = new Size(92, 30);
            btnTest.Location = new Point(connectionCard.Width - 16 - 92, 36);
            connectionCard.Controls.Add(btnTest);

            Label serverLabel = new Label();
            serverLabel.AutoSize = true;
            serverLabel.Text = "服务器 URL";
            serverLabel.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            serverLabel.ForeColor = Theme.Muted;
            serverLabel.BackColor = Theme.Field;
            serverLabel.Location = new Point(16, 81);
            connectionCard.Controls.Add(serverLabel);

            txtServer = new TextBox();
            txtServer.AutoSize = false;
            txtServer.BorderStyle = BorderStyle.FixedSingle;
            txtServer.Font = new Font(Font.FontFamily, 9F, FontStyle.Regular);
            txtServer.ForeColor = Theme.Ink;
            txtServer.BackColor = Theme.White;
            txtServer.Location = new Point(16, 101);
            txtServer.Size = new Size(240, 32);
            txtServer.MaxLength = 500;
            connectionCard.Controls.Add(txtServer);
            NativeText.SetCueBanner(txtServer, "https://xxxx.run.pinggy-free.link");

            FlowLayoutPanel linkRow = new FlowLayoutPanel();
            linkRow.FlowDirection = FlowDirection.LeftToRight;
            linkRow.WrapContents = false;
            linkRow.AutoSize = false;
            linkRow.BackColor = Theme.Field;
            linkRow.Location = new Point(13, 134);
            linkRow.Size = new Size(246, 24);
            linkRow.Margin = new Padding(0);
            linkRow.Padding = new Padding(0);
            connectionCard.Controls.Add(linkRow);

            lnkAutoDetect = new LinkLabel();
            lnkAutoDetect.AutoSize = true;
            lnkAutoDetect.Text = "检测新地址";
            lnkAutoDetect.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            lnkAutoDetect.LinkColor = Theme.Accent;
            lnkAutoDetect.VisitedLinkColor = Theme.Accent;
            lnkAutoDetect.ActiveLinkColor = Theme.AccentDark;
            lnkAutoDetect.LinkBehavior = LinkBehavior.HoverUnderline;
            lnkAutoDetect.BackColor = Theme.Field;
            lnkAutoDetect.Margin = new Padding(3, 1, 0, 0);
            linkRow.Controls.Add(lnkAutoDetect);

            lnkPinggyHelp = new LinkLabel();
            lnkPinggyHelp.AutoSize = true;
            lnkPinggyHelp.Text = "如何自动更新？";
            lnkPinggyHelp.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            lnkPinggyHelp.LinkColor = Theme.Accent;
            lnkPinggyHelp.VisitedLinkColor = Theme.Accent;
            lnkPinggyHelp.ActiveLinkColor = Theme.AccentDark;
            lnkPinggyHelp.LinkBehavior = LinkBehavior.HoverUnderline;
            lnkPinggyHelp.BackColor = Theme.Field;
            lnkPinggyHelp.Margin = new Padding(10, 1, 0, 0);
            linkRow.Controls.Add(lnkPinggyHelp);

            Label tokenLabel = new Label();
            tokenLabel.AutoSize = true;
            tokenLabel.Text = "访问令牌";
            tokenLabel.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            tokenLabel.ForeColor = Theme.Muted;
            tokenLabel.BackColor = Theme.Field;
            tokenLabel.Location = new Point(16, 164);
            connectionCard.Controls.Add(tokenLabel);

            txtToken = new TextBox();
            txtToken.AutoSize = false;
            txtToken.BorderStyle = BorderStyle.FixedSingle;
            txtToken.Font = new Font(Font.FontFamily, 9F, FontStyle.Regular);
            txtToken.ForeColor = Theme.Ink;
            txtToken.BackColor = Theme.White;
            txtToken.Location = new Point(16, 184);
            txtToken.Size = new Size(240, 32);
            txtToken.MaxLength = 512;
            txtToken.UseSystemPasswordChar = true;
            connectionCard.Controls.Add(txtToken);
            NativeText.SetCueBanner(txtToken, "粘贴访问令牌");

            chkShowToken = new CheckBox();
            chkShowToken.AutoSize = true;
            chkShowToken.Text = "显示令牌";
            chkShowToken.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            chkShowToken.ForeColor = Theme.Muted;
            chkShowToken.BackColor = Theme.Field;
            chkShowToken.Location = new Point(16, 221);
            connectionCard.Controls.Add(chkShowToken);

            btnSave = new RoundedButton();
            btnSave.Kind = ButtonKind.Primary;
            btnSave.Text = "保存配置";
            btnSave.Font = new Font(Font.FontFamily, 9F, FontStyle.Bold);
            btnSave.BackColor = Theme.Field;
            btnSave.CornerRadius = 11;
            btnSave.Size = new Size(240, 36);
            btnSave.Location = new Point(16, 249);
            connectionCard.Controls.Add(btnSave);

            lblConnectionDetail = new Label();
            lblConnectionDetail.AutoSize = false;
            lblConnectionDetail.Text = "";
            lblConnectionDetail.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            lblConnectionDetail.ForeColor = Theme.Muted;
            lblConnectionDetail.BackColor = Theme.Field;
            lblConnectionDetail.Location = new Point(16, 294);
            lblConnectionDetail.Size = new Size(240, 48);
            lblConnectionDetail.TextAlign = ContentAlignment.TopLeft;
            connectionCard.Controls.Add(lblConnectionDetail);

            btnNew = new RoundedButton();
            btnNew.Kind = ButtonKind.Soft;
            btnNew.Text = "＋  新会话";
            btnNew.Font = new Font(Font.FontFamily, 9.5F, FontStyle.Bold);
            btnNew.BackColor = Theme.White;
            btnNew.CornerRadius = 12;
            btnNew.Location = new Point(18, 452);
            btnNew.Size = new Size(272, 38);
            sidebar.Controls.Add(btnNew);

            lblSession = new Label();
            lblSession.AutoSize = true;
            lblSession.Text = "";
            lblSession.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            lblSession.ForeColor = Theme.Muted;
            lblSession.BackColor = Theme.White;
            lblSession.Location = new Point(21, 498);
            sidebar.Controls.Add(lblSession);

            Panel divider = new Panel();
            divider.BackColor = Theme.Border;
            divider.Location = new Point(22, 528);
            divider.Size = new Size(264, 1);
            sidebar.Controls.Add(divider);

            Label tipTitle = new Label();
            tipTitle.AutoSize = true;
            tipTitle.Text = "小提示";
            tipTitle.Font = new Font(Font.FontFamily, 9F, FontStyle.Bold);
            tipTitle.ForeColor = Theme.Ink;
            tipTitle.BackColor = Theme.White;
            tipTitle.Location = new Point(22, 541);
            sidebar.Controls.Add(tipTitle);

            Label tips = new Label();
            tips.AutoSize = false;
            tips.Text = "•  失败时会保留输入草稿。\n•  502 时会自动检测并填入新 Pinggy 地址。\n•  公网连接必须使用 https://。\n•  令牌仅通过 DPAPI 保存在本机。";
            tips.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            tips.ForeColor = Theme.Muted;
            tips.BackColor = Theme.White;
            tips.Location = new Point(22, 565);
            tips.Size = new Size(266, 92);
            sidebar.Controls.Add(tips);

            Label footer = new Label();
            footer.AutoSize = true;
            footer.Text = "Win7 SP1  ·  .NET Framework 4.8";
            footer.Font = new Font(Font.FontFamily, 7.75F, FontStyle.Regular);
            footer.ForeColor = Theme.Subtle;
            footer.BackColor = Theme.White;
            footer.Location = new Point(22, 668);
            sidebar.Controls.Add(footer);
        }

        private void BuildMain(TableLayoutPanel root)
        {
            Panel main = new Panel();
            main.Dock = DockStyle.Fill;
            main.BackColor = Theme.Canvas;
            main.Padding = new Padding(26, 18, 26, 14);
            root.Controls.Add(main, 1, 0);

            TableLayoutPanel mainLayout = new TableLayoutPanel();
            mainLayout.Dock = DockStyle.Fill;
            mainLayout.BackColor = Theme.Canvas;
            mainLayout.ColumnCount = 1;
            mainLayout.RowCount = 4;
            mainLayout.Margin = new Padding(0);
            mainLayout.Padding = new Padding(0);
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 132F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            main.Controls.Add(mainLayout);

            Panel header = new Panel();
            header.Dock = DockStyle.Fill;
            header.BackColor = Theme.Canvas;
            header.Margin = new Padding(0);
            mainLayout.Controls.Add(header, 0, 0);

            TableLayoutPanel headerGrid = new TableLayoutPanel();
            headerGrid.Dock = DockStyle.Fill;
            headerGrid.BackColor = Theme.Canvas;
            headerGrid.ColumnCount = 2;
            headerGrid.RowCount = 1;
            headerGrid.Margin = new Padding(0);
            headerGrid.Padding = new Padding(0);
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100F));
            headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            header.Controls.Add(headerGrid);

            Panel heading = new Panel();
            heading.Dock = DockStyle.Fill;
            heading.BackColor = Theme.Canvas;
            heading.Margin = new Padding(0);
            headerGrid.Controls.Add(heading, 0, 0);

            Label title = new Label();
            title.AutoSize = true;
            title.Text = "对话";
            title.Font = new Font(Font.FontFamily, 17F, FontStyle.Bold);
            title.ForeColor = Theme.Ink;
            title.BackColor = Theme.Canvas;
            title.Location = new Point(0, 0);
            heading.Controls.Add(title);

            Label subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.Text = "Pinggy 公网隧道  ·  自动同步新地址";
            subtitle.Font = new Font(Font.FontFamily, 8.75F, FontStyle.Regular);
            subtitle.ForeColor = Theme.Muted;
            subtitle.BackColor = Theme.Canvas;
            subtitle.Location = new Point(1, 33);
            heading.Controls.Add(subtitle);

            btnCopy = new RoundedButton();
            btnCopy.Kind = ButtonKind.Secondary;
            btnCopy.Text = "复制对话";
            btnCopy.Font = new Font(Font.FontFamily, 8.5F, FontStyle.Regular);
            btnCopy.BackColor = Theme.Canvas;
            btnCopy.CornerRadius = 10;
            btnCopy.Size = new Size(92, 32);
            btnCopy.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCopy.Margin = new Padding(8, 6, 0, 0);
            headerGrid.Controls.Add(btnCopy, 1, 0);

            chatView = new ChatView();
            chatView.Dock = DockStyle.Fill;
            chatView.Margin = new Padding(0);
            mainLayout.Controls.Add(chatView, 0, 1);

            CardPanel composer = new CardPanel();
            composer.Dock = DockStyle.Fill;
            composer.BackColor = Theme.Canvas;
            composer.FillColor = Theme.White;
            composer.BorderColor = Theme.Border;
            composer.BorderWidth = 1;
            composer.CornerRadius = 16;
            composer.Padding = new Padding(12);
            composer.Margin = new Padding(0, 4, 0, 6);
            mainLayout.Controls.Add(composer, 0, 2);

            TableLayoutPanel composerGrid = new TableLayoutPanel();
            composerGrid.Dock = DockStyle.Fill;
            composerGrid.BackColor = Theme.White;
            composerGrid.ColumnCount = 2;
            composerGrid.RowCount = 1;
            composerGrid.Margin = new Padding(0);
            composerGrid.Padding = new Padding(0);
            composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            composerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124F));
            composerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            composer.Controls.Add(composerGrid);

            Panel inputHost = new Panel();
            inputHost.Dock = DockStyle.Fill;
            inputHost.BackColor = Theme.White;
            inputHost.Margin = new Padding(0);
            composerGrid.Controls.Add(inputHost, 0, 0);

            txtInput = new TextBox();
            txtInput.Dock = DockStyle.Fill;
            txtInput.Multiline = true;
            txtInput.AcceptsReturn = true;
            txtInput.ScrollBars = ScrollBars.Vertical;
            txtInput.BorderStyle = BorderStyle.None;
            txtInput.Font = new Font(Font.FontFamily, 10F, FontStyle.Regular);
            txtInput.ForeColor = Theme.Ink;
            txtInput.BackColor = Theme.White;
            txtInput.MaxLength = 16000;
            inputHost.Controls.Add(txtInput);

            lblInputHint = new Label();
            lblInputHint.AutoSize = true;
            lblInputHint.Text = "输入消息…（Ctrl+Enter 发送）";
            lblInputHint.Font = new Font(Font.FontFamily, 10F, FontStyle.Regular);
            lblInputHint.ForeColor = Theme.Subtle;
            lblInputHint.BackColor = Theme.White;
            lblInputHint.Location = new Point(2, 1);
            lblInputHint.Cursor = Cursors.IBeam;
            inputHost.Controls.Add(lblInputHint);
            lblInputHint.BringToFront();

            btnSend = new RoundedButton();
            btnSend.Kind = ButtonKind.Primary;
            btnSend.Text = "发送";
            btnSend.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold);
            btnSend.BackColor = Theme.White;
            btnSend.CornerRadius = 13;
            btnSend.Size = new Size(110, 44);
            btnSend.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnSend.Margin = new Padding(12, 0, 0, 6);
            composerGrid.Controls.Add(btnSend, 1, 0);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Fill;
            footer.BackColor = Theme.Canvas;
            footer.Margin = new Padding(0);
            mainLayout.Controls.Add(footer, 0, 3);

            lblFooter = new Label();
            lblFooter.AutoSize = false;
            lblFooter.Dock = DockStyle.Fill;
            lblFooter.Text = DefaultFooter;
            lblFooter.Font = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);
            lblFooter.ForeColor = Theme.Muted;
            lblFooter.BackColor = Theme.Canvas;
            lblFooter.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.Add(lblFooter);
        }

        private void AttachEvents()
        {
            chkShowToken.CheckedChanged += delegate
            {
                txtToken.UseSystemPasswordChar = !chkShowToken.Checked;
            };
            btnTest.Click += delegate { TestConnection(true); };
            btnSave.Click += delegate { SaveConfiguration(); };
            btnNew.Click += delegate { StartNewSession(); };
            btnSend.Click += delegate { StartSend(); };
            btnCopy.Click += delegate { CopyConversation(); };
            lnkAutoDetect.LinkClicked += delegate { CheckForNewAddress(true); };
            lnkPinggyHelp.LinkClicked += delegate { ShowPinggyHelp(); };
            lblInputHint.Click += delegate { txtInput.Focus(); };
            txtInput.TextChanged += delegate
            {
                UpdateInputHint();
                UpdateControls();
            };
            txtInput.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                    StartSend();
                }
            };
            txtServer.TextChanged += delegate { ConnectionFieldsChanged(); };
            txtToken.TextChanged += delegate { ConnectionFieldsChanged(); };

            footerTimer.Tick += delegate
            {
                footerTimer.Stop();
                lblFooter.Text = DefaultFooter;
                lblFooter.ForeColor = Theme.Muted;
            };
            discoveryTimer.Tick += delegate
            {
                discoveryTimer.Stop();
                discoveryTimer.Interval = 180000;
                discoveryTimer.Start();
                CheckForNewAddress(false);
            };

            FormClosing += delegate
            {
                footerTimer.Stop();
                discoveryTimer.Stop();
                if (!previewMode)
                {
                    ConfigStore.Save(txtServer.Text.Trim(), txtToken.Text.Trim());
                }
            };

            Shown += delegate
            {
                txtInput.Focus();
                if (!previewMode)
                {
                    discoveryTimer.Start();
                    if (txtServer.Text.Trim().Length > 0 &&
                        txtToken.Text.Trim().Length > 0)
                    {
                        BeginInvoke(new Action(delegate { TestConnection(false); }));
                    }
                }
            };
        }

        public static void SavePreview(string outputPath)
        {
            string fullPath = Path.GetFullPath(outputPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            using (ChatForm form = new ChatForm("", "", true))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-3000, -3000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                form.SeedPreview();
                form.Refresh();
                Application.DoEvents();
                Thread.Sleep(250);
                Application.DoEvents();

                Rectangle bounds = new Rectangle(0, 0, form.Width, form.Height);
                using (Bitmap bitmap = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    form.DrawToBitmap(bitmap, bounds);
                    bitmap.Save(fullPath, System.Drawing.Imaging.ImageFormat.Png);
                }
                form.Close();
            }
        }

        private void SeedPreview()
        {
            txtServer.Text = "https://a1b2c3.run.pinggy-free.link";
            txtToken.Text = "preview-token-not-saved";
            chkShowToken.Checked = false;
            sessionId = "7f3a9c2e-62b5-4c72-8cb0-preview";
            UpdateSessionLabel();
            lastHealth = new HealthInfo();
            lastHealth.Ok = true;
            lastHealth.Model = "deepseek-flash";
            lastHealth.Provider = "deepseek-account";
            lastHealth.BridgeVersion = "0.1.0";
            lastHealth.LatencyMs = 38;
            SetConnectionState(
                ConnectionState.Connected,
                "已连接  ·  38 ms",
                "模型 deepseek-flash\nHTTPS 地址有效，可发送消息。");

            chatView.AddMessage(
                BubbleKind.User,
                Ui.Clock("你"),
                "帮我把这份需求整理成给 Win7 用户的下载说明。");
            chatView.AddMessage(
                BubbleKind.Assistant,
                Ui.Clock("DSH"),
                "可以，建议用三步：先下载新版压缩包，再核对 SHA-256，最后解压并运行 DshNativeClient.exe。\n\n如果隧道地址发生变化，客户端会自动检测并填入新的 Pinggy 地址，然后自动测试连接；令牌和草稿都会保留。");
            chatView.AddMessage(
                BubbleKind.Info,
                Ui.Clock("提示"),
                "收到 HTTP 502 时，客户端会立即检测签名地址公告并尝试自动恢复，聊天记录和配置不会丢失。");

            txtInput.Text = "新的 Pinggy 地址会自动出现并测试好吗？";
            txtInput.SelectionStart = txtInput.TextLength;
            UpdateInputHint();
            UpdateControls();
            Application.DoEvents();
        }

        private void ConnectionFieldsChanged()
        {
            if (previewMode || busy || probing) return;
            lastHealth = null;
            SetConnectionState(
                ConnectionState.Untested,
                "尚未测试",
                "地址或令牌已修改，点击“测试连接”验证新配置。");
        }

        private void SetConnectionState(ConnectionState state, string title, string detail)
        {
            Color dotColor;
            Color titleColor;
            switch (state)
            {
                case ConnectionState.Connected:
                    dotColor = Theme.Success;
                    titleColor = Theme.AccentDark;
                    break;
                case ConnectionState.Failed:
                    dotColor = Theme.Error;
                    titleColor = Theme.Error;
                    break;
                case ConnectionState.Working:
                    dotColor = Theme.Warning;
                    titleColor = Theme.Warning;
                    break;
                case ConnectionState.Untested:
                    dotColor = Theme.Idle;
                    titleColor = Theme.Ink;
                    break;
                default:
                    dotColor = Theme.Idle;
                    titleColor = Theme.Muted;
                    break;
            }
            dotConnection.SetState(dotColor);
            lblConnection.Text = title;
            lblConnection.ForeColor = titleColor;
            lblConnectionDetail.Text = detail ?? "";
        }

        private void UpdateSessionLabel()
        {
            string shortId = sessionId.Length > 8 ? sessionId.Substring(0, 8) : sessionId;
            lblSession.Text = "会话：" + shortId + "…";
        }

        private void UpdateInputHint()
        {
            lblInputHint.Visible = txtInput.TextLength == 0;
        }

        private void UpdateControls()
        {
            bool locked = busy || probing;
            txtServer.Enabled = !locked;
            txtToken.Enabled = !locked;
            chkShowToken.Enabled = !locked;
            btnTest.Enabled = !locked;
            btnSave.Enabled = !locked;
            btnNew.Enabled = !locked;
            txtInput.Enabled = !locked;
            lnkAutoDetect.Enabled = !locked;
            btnSend.Enabled = !locked && txtInput.Text.Trim().Length > 0;
            btnCopy.Enabled = !busy && chatView != null && chatView.MessageCount > 0;
        }

        private void ShowFooterMessage(string message)
        {
            footerTimer.Stop();
            lblFooter.Text = message;
            lblFooter.ForeColor = Theme.AccentDark;
            footerTimer.Start();
        }

        private static bool SameUrl(string left, string right)
        {
            string a = (left ?? "").Trim().TrimEnd('/');
            string b = (right ?? "").Trim().TrimEnd('/');
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private bool ShouldAutoCheckAddress()
        {
            string current = txtServer.Text.Trim();
            return current.Length == 0 || DiscoveryClient.IsPinggyUrl(current);
        }

        private void CheckForNewAddress(bool userInitiated)
        {
            if (previewMode) return;
            if (discovering)
            {
                if (userInitiated) ShowFooterMessage("正在检测新地址，请稍候…");
                return;
            }
            if (busy || probing)
            {
                if (userInitiated) ShowFooterMessage("当前有请求进行中，请稍后再检测新地址");
                return;
            }
            if (!userInitiated && !ShouldAutoCheckAddress()) return;

            discovering = true;
            string serverAtStart = txtServer.Text.Trim();
            if (userInitiated) ShowFooterMessage("正在检测签名地址公告…");

            Thread worker = new Thread(delegate()
            {
                RelayAnnouncement announcement = null;
                ClientException failure = null;
                try
                {
                    announcement = DiscoveryClient.Fetch();
                }
                catch (Exception error)
                {
                    failure = ProtocolClient.TranslateException(error);
                }

                OnUi(delegate
                {
                    if (IsDisposed) return;
                    discovering = false;
                    if (failure != null)
                    {
                        if (userInitiated)
                        {
                            ShowErrorDialog("自动检测新地址失败", failure.Message);
                        }
                        return;
                    }

                    lastAnnouncement = announcement;
                    string current = txtServer.Text.Trim();
                    if (!userInitiated && !SameUrl(serverAtStart, current))
                    {
                        // The user typed an address while the lookup was running.
                        return;
                    }
                    if (SameUrl(current, announcement.Url))
                    {
                        if (userInitiated) ShowFooterMessage("当前 Pinggy 地址已是最新公告");
                        return;
                    }
                    if (busy || probing)
                    {
                        if (userInitiated)
                        {
                            ShowFooterMessage("已检测到新地址，但当前有请求进行中；请稍后再试");
                        }
                        return;
                    }

                    txtServer.Text = announcement.Url;
                    lastHealth = null;
                    if (txtToken.Text.Trim().Length > 0)
                    {
                        SetConnectionState(
                            ConnectionState.Untested,
                            "发现新地址",
                            "已自动填入新的 Pinggy 地址，正在验证连接…");
                        ShowFooterMessage("已自动检测并填入新地址");
                        TestConnection(false, true);
                    }
                    else
                    {
                        SetConnectionState(
                            ConnectionState.Untested,
                            "发现新地址",
                            "已自动填入新的 Pinggy 地址，请填写访问令牌并测试连接。");
                        ShowFooterMessage("已自动填入新的 Pinggy 地址");
                    }
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private static string FirstLine(string message)
        {
            if (string.IsNullOrEmpty(message)) return "";
            int newline = message.IndexOf('\n');
            string first = newline >= 0 ? message.Substring(0, newline) : message;
            first = first.Trim();
            if (first.Length > 78) first = first.Substring(0, 77) + "…";
            return first;
        }

        private void ShowErrorDialog(string title, string message)
        {
            if (IsDisposed) return;
            MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void SaveConfiguration()
        {
            if (busy || probing) return;
            string server = txtServer.Text.Trim();
            string token = txtToken.Text.Trim();
            if (server.Length == 0 || token.Length == 0)
            {
                ShowErrorDialog("无法保存", "请先填写服务器 URL 和访问令牌。");
                return;
            }
            try
            {
                ProtocolClient.NormalizeServer(server);
            }
            catch (ClientException error)
            {
                ShowErrorDialog("配置有误", error.Message);
                return;
            }
            ConfigStore.Save(server, token);
            ShowFooterMessage("配置已保存到本机");
        }

        private void TestConnection(bool showDialog, bool fromDiscovery = false)
        {
            if (busy || probing) return;
            string server = txtServer.Text.Trim();
            string token = txtToken.Text.Trim();
            string normalized = null;
            ClientException configError = null;
            try
            {
                normalized = ProtocolClient.NormalizeServer(server);
                if (token.Length == 0)
                {
                    throw new ClientException(FailureKind.Input, "请先填写访问令牌。");
                }
            }
            catch (ClientException error)
            {
                configError = error;
            }
            if (configError != null)
            {
                SetConnectionState(ConnectionState.Failed, "配置有误", FirstLine(configError.Message));
                if (showDialog) ShowErrorDialog("无法测试连接", configError.Message);
                return;
            }

            probing = true;
            btnTest.Text = "测试中…";
            SetConnectionState(ConnectionState.Working, "测试中…", "正在验证 HTTPS 地址与访问令牌…");
            UpdateControls();

            Thread worker = new Thread(delegate()
            {
                HealthInfo health = null;
                ClientException failure = null;
                try
                {
                    health = ProtocolClient.Probe(normalized, token);
                }
                catch (Exception error)
                {
                    failure = ProtocolClient.TranslateException(error);
                }
                OnUi(delegate
                {
                    if (IsDisposed) return;
                    probing = false;
                    btnTest.Text = "测试连接";
                    UpdateControls();
                    if (failure != null)
                    {
                        lastHealth = null;
                        SetConnectionState(ConnectionState.Failed, "连接失败", FirstLine(failure.Message));
                        if (showDialog) ShowErrorDialog("连接失败", failure.Message);
                        if (!fromDiscovery &&
                            (failure.Kind == FailureKind.Tunnel || failure.Kind == FailureKind.Network))
                        {
                            CheckForNewAddress(false);
                        }
                    }
                    else
                    {
                        lastHealth = health;
                        ConfigStore.Save(normalized, token);
                        SetConnectionState(
                            ConnectionState.Connected,
                            "已连接  ·  " + health.LatencyMs + " ms",
                            "模型 " + health.Model + "\nHTTPS 地址有效，可发送消息。");
                        ShowFooterMessage(fromDiscovery ? "已自动更新 Pinggy 地址并通过验证" : "连接测试成功");
                    }
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private bool TryDescribeActivity(Dictionary<string, object> data, out string label, out string detail)
        {
            label = "正在处理…";
            detail = "DSH 正在处理你的请求。";
            string kind = ProtocolClient.GetString(data, "type");
            string name = ProtocolClient.GetString(data, "name");
            if (kind == "step/start")
            {
                label = "正在思考…";
                detail = "DSH 正在理解问题并规划步骤。";
                return true;
            }
            if (kind == "tool/call")
            {
                label = "正在调用工具…";
                detail = string.IsNullOrEmpty(name) ? "DSH 正在调用工作区工具。" : "工具：" + name;
                return true;
            }
            if (kind == "tool/result")
            {
                label = "正在整理工具结果…";
                detail = "DSH 正在读取工具返回的结果。";
                return true;
            }
            if (kind == "step/end")
            {
                label = "正在整理回复…";
                detail = "DSH 正在完成这一段回复。";
                return true;
            }
            if (kind == "turn/end")
            {
                label = "正在收尾…";
                detail = "DSH 已完成本轮处理。";
                return true;
            }
            return false;
        }

        private void StartSend()
        {
            if (busy || probing) return;
            string message = txtInput.Text.Trim();
            if (message.Length == 0) return;

            string token = txtToken.Text.Trim();
            string normalized = null;
            ClientException configError = null;
            try
            {
                normalized = ProtocolClient.NormalizeServer(txtServer.Text.Trim());
                if (token.Length == 0)
                {
                    throw new ClientException(FailureKind.Input, "请先填写访问令牌。");
                }
            }
            catch (ClientException error)
            {
                configError = error;
            }
            if (configError != null)
            {
                SetConnectionState(ConnectionState.Failed, "配置有误", FirstLine(configError.Message));
                ShowErrorDialog("无法发送消息", configError.Message);
                return;
            }

            busy = true;
            btnSend.Text = "发送中…";
            UpdateControls();

            chatView.AddMessage(BubbleKind.User, Ui.Clock("你"), message);
            txtInput.Clear();
            UpdateInputHint();
            ConfigStore.Save(normalized, token);
            SetConnectionState(ConnectionState.Working, "正在处理…", "DSH 正在准备回复。");

            string currentSession = sessionId;
            bool sawDone = false;
            bool assistantSeen = false;
            string streamError = null;

            Thread worker = new Thread(delegate()
            {
                ClientException failure = null;
                bool success = false;
                try
                {
                    ProtocolClient.StreamChat(
                        normalized,
                        token,
                        message,
                        currentSession,
                        delegate(string eventName, Dictionary<string, object> data)
                        {
                            if (eventName == "session")
                            {
                                string newId = ProtocolClient.GetString(data, "sessionId");
                                if (!string.IsNullOrEmpty(newId))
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
                                    assistantSeen = true;
                                    OnUi(delegate
                                    {
                                        chatView.AddMessage(BubbleKind.Assistant, Ui.Clock("DSH"), text);
                                        UpdateControls();
                                    });
                                }
                            }
                            else if (eventName == "activity")
                            {
                                string label;
                                string detail;
                                if (TryDescribeActivity(data, out label, out detail))
                                {
                                    OnUi(delegate
                                    {
                                        if (busy) SetConnectionState(ConnectionState.Working, label, detail);
                                    });
                                }
                            }
                            else if (eventName == "status")
                            {
                                string status = ProtocolClient.GetString(data, "status");
                                if (status == "idle")
                                {
                                    OnUi(delegate
                                    {
                                        if (busy) SetConnectionState(ConnectionState.Working, "正在收尾…", "收到完成信号，准备结束本轮。");
                                    });
                                }
                            }
                            else if (eventName == "error")
                            {
                                streamError = ProtocolClient.GetString(data, "message");
                                if (string.IsNullOrEmpty(streamError)) streamError = "DSH SDK 返回了未知错误。";
                            }
                            else if (eventName == "done")
                            {
                                sawDone = true;
                            }
                        });

                    if (!string.IsNullOrEmpty(streamError))
                    {
                        throw new ClientException(FailureKind.Server, streamError);
                    }
                    if (!sawDone)
                    {
                        throw new ClientException(
                            FailureKind.Tunnel,
                            "连接在回复完成前中断，没有收到 done 事件。\n" +
                            "Pinggy 地址可能已更新或网络暂时不稳定。草稿已保留，请测试连接后重试。");
                    }
                    success = true;
                }
                catch (Exception error)
                {
                    failure = ProtocolClient.TranslateException(error);
                }

                OnUi(delegate
                {
                    if (IsDisposed) return;
                    busy = false;
                    btnSend.Text = "发送";
                    UpdateControls();
                    if (success)
                    {
                        if (!assistantSeen)
                        {
                            chatView.AddMessage(BubbleKind.Info, Ui.Clock("提示"), "（本轮没有文本回复）");
                        }
                        if (lastHealth != null)
                        {
                            SetConnectionState(
                                ConnectionState.Connected,
                                "已连接",
                                "模型 " + lastHealth.Model + "\nHTTPS 地址有效，可发送消息。");
                        }
                        else
                        {
                            SetConnectionState(ConnectionState.Connected, "已连接", "最近一次请求成功。");
                        }
                        ShowFooterMessage("回复完成");
                    }
                    else
                    {
                        if (failure == null)
                        {
                            failure = new ClientException(FailureKind.Network, "请求失败，请稍后重试。");
                        }
                        chatView.AddMessage(BubbleKind.Error, Ui.Clock("连接提示"), failure.Message);
                        if (failure.Kind == FailureKind.Busy)
                        {
                            SetConnectionState(ConnectionState.Connected, "已连接", "上一条消息仍处理中，请稍后重试。");
                        }
                        else
                        {
                            SetConnectionState(ConnectionState.Failed, "连接失败", FirstLine(failure.Message));
                        }
                        if (txtInput.TextLength == 0)
                        {
                            txtInput.Text = message;
                            txtInput.SelectionStart = txtInput.TextLength;
                        }
                        UpdateInputHint();
                        txtInput.Focus();
                        if (failure.Kind == FailureKind.Tunnel || failure.Kind == FailureKind.Network)
                        {
                            CheckForNewAddress(false);
                        }
                    }
                });
            });
            worker.IsBackground = true;
            worker.Start();
        }

        private void StartNewSession()
        {
            if (busy || probing) return;
            sessionId = Guid.NewGuid().ToString();
            UpdateSessionLabel();
            chatView.ClearMessages();
            UpdateControls();
            txtInput.Focus();
            ShowFooterMessage("已开始新会话");
        }

        private void CopyConversation()
        {
            string transcript = chatView.GetTranscriptText();
            if (string.IsNullOrEmpty(transcript))
            {
                ShowFooterMessage("当前没有可复制的对话");
                return;
            }
            try
            {
                Clipboard.SetText(transcript);
                ShowFooterMessage("已复制整段对话");
            }
            catch
            {
                ShowFooterMessage("复制失败，剪贴板正被其他程序占用");
            }
        }

        private void ShowPinggyHelp()
        {
            string text =
                "Pinggy 免费隧道是临时 HTTPS 入口，地址大约每 60 分钟到期或可能中途更新。\n\n" +
                "自动检测如何工作：\n" +
                "• 客户端会读取一份由主机私钥签名的当前地址公告。\n" +
                "• 签名和有效期验证通过后，新地址会自动填入“服务器 URL”。\n" +
                "• 如果令牌已在窗口中，客户端还会自动测试连接并在成功后保存配置。\n" +
                "• 公告被篡改、过期或不是 Pinggy HTTPS 地址时，会被拒绝，不会自动填入。\n\n" +
                "如果自动检测不可用，也可以手动更新：\n" +
                "1. 从主机获取当前 Pinggy HTTPS 地址。\n" +
                "2. 粘贴到左侧“服务器 URL”，令牌通常保持不变。\n" +
                "3. 点击“测试连接”，显示“已连接”后再发送消息。\n\n" +
                "聊天收到 HTTP 502 时，客户端会立即检测新地址；草稿会自动保留。\n\n" +
                "本机调试地址：http://127.0.0.1:8766\n" +
                "只有本机回环地址允许使用 http://，公网地址必须是 https://。";
            if (lastAnnouncement != null)
            {
                text += "\n\n最近一次已验证公告：\n" +
                    lastAnnouncement.Url + "\n" +
                    "签发时间（UTC）：" + lastAnnouncement.IssuedUtc.ToString("yyyy-MM-dd HH:mm") + "Z";
            }
            MessageBox.Show(this, text, "更新 Pinggy 地址", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OnUi(Action action)
        {
            if (IsDisposed || Disposing) return;
            try
            {
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
                // The form closed while a worker event was being delivered.
            }
        }
    }
}
