using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace DshNativeClient
{
    internal enum FailureKind
    {
        Input,
        Network,
        Tunnel,
        Auth,
        Busy,
        Server,
        Protocol
    }

    internal sealed class ClientException : Exception
    {
        public FailureKind Kind { get; private set; }
        public int HttpStatus { get; private set; }

        public ClientException(FailureKind kind, string message)
            : this(kind, message, 0)
        {
        }

        public ClientException(FailureKind kind, string message, int httpStatus)
            : base(message)
        {
            Kind = kind;
            HttpStatus = httpStatus;
        }
    }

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
                // Missing/corrupt configuration or another Windows account:
                // treat as a first run rather than breaking startup.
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
                File.WriteAllText(
                    ConfigPath,
                    new JavaScriptSerializer().Serialize(config),
                    new UTF8Encoding(false));
            }
            catch
            {
                // Saving is best effort. Chatting still works if AppData is read-only.
            }
        }
    }

    internal sealed class HealthInfo
    {
        public bool Ok { get; set; }
        public string BridgeVersion { get; set; }
        public string Model { get; set; }
        public string Provider { get; set; }
        public long LatencyMs { get; set; }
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

        private static HttpWebRequest CreateRequest(Uri uri, string method, string token, string accept)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.Method = method;
            request.Accept = accept;
            request.Headers[HttpRequestHeader.Authorization] = "Bearer " + token;
            request.KeepAlive = false;
            request.ServicePoint.Expect100Continue = false;
            return request;
        }

        private static int GetHttpStatus(WebException error)
        {
            HttpWebResponse response = error.Response as HttpWebResponse;
            return response == null ? 0 : (int)response.StatusCode;
        }

        private static string ReadErrorDetail(WebException error)
        {
            if (error.Response == null) return "";
            try
            {
                using (Stream stream = error.Response.GetResponseStream())
                {
                    if (stream == null) return "";
                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string body = reader.ReadToEnd();
                        if (string.IsNullOrEmpty(body) || body.Length > 4000) return "";
                        if (body.TrimStart().StartsWith("<")) return "";
                        Dictionary<string, object> data =
                            new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(body);
                        return JsonString(data, "error").Trim();
                    }
                }
            }
            catch
            {
                return "";
            }
        }

        private static ClientException TranslateWebException(WebException error)
        {
            int status = GetHttpStatus(error);
            string detail = status == 0 ? "" : ReadErrorDetail(error);

            if (status == 502 || status == 504)
            {
                return new ClientException(
                    FailureKind.Tunnel,
                    "Pinggy 隧道当前不可用或地址已经更新（HTTP " + status + "）。\n" +
                    "请在主机上获取新的 HTTPS 地址，粘贴到左侧“服务器 URL”，点“测试连接”后重试。\n" +
                    "刚才输入的草稿已保留。",
                    status);
            }
            if (status == 401 || status == 403)
            {
                return new ClientException(
                    FailureKind.Auth,
                    "访问令牌无效或已更换（HTTP " + status + "）。\n" +
                    "请从主机的 %LOCALAPPDATA%\\DshNativeBridge\\token 重新复制令牌。",
                    status);
            }
            if (status == 409)
            {
                return new ClientException(
                    FailureKind.Busy,
                    "上一条消息仍在处理中（HTTP 409）。请等它结束，或稍后再重试。",
                    status);
            }
            if (status == 503)
            {
                return new ClientException(
                    FailureKind.Server,
                    "桥接器已启动，但 DSH SDK 运行时尚未就绪（HTTP 503）。\n" +
                    "请在主机上重启桥接器，然后测试连接。草稿已保留。",
                    status);
            }
            if (status == 404)
            {
                return new ClientException(
                    FailureKind.Protocol,
                    "没有找到 DSH Native Bridge 接口（HTTP 404）。\n" +
                    "请确认服务器地址是桥接器的根地址，而不是 DSH Web 页面、GitHub 链接或其他服务。",
                    status);
            }

            if (status != 0)
            {
                string extra = string.IsNullOrEmpty(detail) ? "" : "\n桥接器说明：" + detail;
                return new ClientException(
                    status == 400 ? FailureKind.Input : FailureKind.Server,
                    "请求失败（HTTP " + status + "）。" + extra,
                    status);
            }

            switch (error.Status)
            {
                case WebExceptionStatus.TrustFailure:
                case WebExceptionStatus.SecureChannelFailure:
                    return new ClientException(
                        FailureKind.Network,
                        "HTTPS 证书或 TLS 握手失败。\n" +
                        "Windows 7 需要 .NET Framework 4.8，以及支持 TLS 1.2 和受信任根证书的系统更新。");
                case WebExceptionStatus.NameResolutionFailure:
                    return new ClientException(
                        FailureKind.Network,
                        "无法解析服务器地址。请检查 Pinggy 地址是否复制完整、DNS 是否正常。");
                case WebExceptionStatus.Timeout:
                    return new ClientException(
                        FailureKind.Tunnel,
                        "连接超时。Pinggy 免费隧道可能已过期、正在轮换地址或当前网络较慢。\n" +
                        "请稍后重试，或更新服务器地址后点“测试连接”。");
                case WebExceptionStatus.ConnectFailure:
                    return new ClientException(
                        FailureKind.Network,
                        "无法连接到服务器。请检查网络连接，以及 HTTPS 地址是否仍然有效。");
                default:
                    return new ClientException(
                        FailureKind.Network,
                        "网络请求失败：" + error.Message + "\n" +
                        "Pinggy 免费隧道会过期或更换地址；地址变化时请更新服务器 URL。");
            }
        }

        public static ClientException TranslateException(Exception error)
        {
            ClientException known = error as ClientException;
            if (known != null) return known;
            WebException web = error as WebException;
            if (web != null) return TranslateWebException(web);
            return new ClientException(FailureKind.Network, "请求失败：" + error.Message);
        }

        public static string NormalizeServer(string server)
        {
            if (string.IsNullOrEmpty(server) || server.Trim().Length == 0)
            {
                throw new ClientException(FailureKind.Input, "请先填写服务器 URL。");
            }

            string normalized = server.Trim().TrimEnd('/');
            Uri uri;
            if (!Uri.TryCreate(normalized, UriKind.Absolute, out uri))
            {
                throw new ClientException(FailureKind.Input, "服务器 URL 格式不正确。Pinggy 地址应类似 https://xxxx.run.pinggy-free.link。");
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                throw new ClientException(FailureKind.Input, "服务器 URL 只支持 http://（仅本机回环）或 https://。");
            }
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                throw new ClientException(FailureKind.Input, "服务器 URL 中不要包含用户名或密码。");
            }
            if (uri.Query.Length > 0 || uri.Fragment.Length > 0)
            {
                throw new ClientException(FailureKind.Input, "服务器 URL 中不要包含查询参数或 # 片段。");
            }
            string path = uri.AbsolutePath.TrimEnd('/');
            if (path.EndsWith("/v1/health", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/v1/chat", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/v1/shutdown", StringComparison.OrdinalIgnoreCase))
            {
                throw new ClientException(FailureKind.Input, "服务器 URL 只需填写到隧道根地址，不要包含 /v1/health、/v1/chat 等接口路径。");
            }
            if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) && !uri.IsLoopback)
            {
                throw new ClientException(
                    FailureKind.Input,
                    "为避免令牌和聊天内容被明文传输，公网连接必须使用 https://。\n" +
                    "只有本机回环地址（例如 http://127.0.0.1:8766）允许使用 http://。");
            }
            return normalized;
        }

        public static HealthInfo Probe(string server, string token)
        {
            if (string.IsNullOrEmpty(token) || token.Trim().Length == 0)
            {
                throw new ClientException(FailureKind.Input, "请先填写访问令牌。");
            }
            string baseUrl = NormalizeServer(server);
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                Uri uri = new Uri(baseUrl + "/v1/health");
                HttpWebRequest request = CreateRequest(uri, "GET", token.Trim(), "application/json");
                request.Timeout = 25000;
                request.ReadWriteTimeout = 30000;
                string json;
                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    json = reader.ReadToEnd();
                }
                stopwatch.Stop();

                Dictionary<string, object> data;
                try
                {
                    data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                }
                catch
                {
                    throw new ClientException(
                        FailureKind.Protocol,
                        "服务器返回了无法识别的健康检查数据，它可能不是 DSH Native Bridge。");
                }
                if (data == null)
                {
                    throw new ClientException(FailureKind.Protocol, "桥接器返回了空响应。");
                }
                object okValue;
                bool ok = data.TryGetValue("ok", out okValue) && okValue is bool && (bool)okValue;
                if (!ok)
                {
                    throw new ClientException(FailureKind.Server, "桥接器健康检查未通过：DSH SDK 运行时可能未就绪。");
                }
                HealthInfo health = new HealthInfo();
                health.Ok = true;
                health.LatencyMs = stopwatch.ElapsedMilliseconds;
                health.BridgeVersion = JsonString(data, "bridgeVersion");
                health.Model = JsonString(data, "model");
                health.Provider = JsonString(data, "provider");
                return health;
            }
            catch (WebException error)
            {
                throw TranslateWebException(error);
            }
            catch (ClientException)
            {
                throw;
            }
            catch (Exception error)
            {
                throw new ClientException(FailureKind.Protocol, "健康检查失败：" + error.Message);
            }
        }

        public static void StreamChat(
            string server,
            string token,
            string message,
            string sessionId,
            EventCallback callback)
        {
            string baseUrl = NormalizeServer(server);
            try
            {
                Uri uri = new Uri(baseUrl + "/v1/chat");
                HttpWebRequest request = CreateRequest(uri, "POST", token.Trim(), "text/event-stream");
                request.ContentType = "application/json; charset=utf-8";
                request.Timeout = 30000;
                request.ReadWriteTimeout = 15 * 60 * 1000 + 30000;
                request.AllowReadStreamBuffering = false;

                Dictionary<string, object> requestBody = new Dictionary<string, object>();
                requestBody["message"] = message;
                if (!string.IsNullOrEmpty(sessionId)) requestBody["session_id"] = sessionId;
                byte[] bytes = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(requestBody));
                request.ContentLength = bytes.Length;
                using (Stream requestStream = request.GetRequestStream())
                {
                    requestStream.Write(bytes, 0, bytes.Length);
                }

                using (WebResponse response = request.GetResponse())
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
            catch (ClientException)
            {
                throw;
            }
            catch (WebException error)
            {
                throw TranslateWebException(error);
            }
            catch (IOException error)
            {
                throw new ClientException(
                    FailureKind.Tunnel,
                    "连接在读取回复时中断：" + error.Message + "\n" +
                    "Pinggy 地址可能已经更新。请测试连接后重试，刚才的草稿已保留。");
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
}
