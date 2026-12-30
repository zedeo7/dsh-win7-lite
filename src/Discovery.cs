using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Cache;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace DshNativeClient
{
    internal sealed class RelayAnnouncement
    {
        public string Url { get; set; }
        public DateTime IssuedUtc { get; set; }
        public DateTime ExpiresUtc { get; set; }
        public string AnnouncementUrl { get; set; }
    }

    internal static class DiscoveryClient
    {
        public const string DefaultManifestUrl =
            "https://api.github.com/repos/zedeo7/dsh-win7-lite/contents/relay.json?ref=relay";

        private static readonly string[] DefaultCandidates = new string[]
        {
            DefaultManifestUrl,
            "https://raw.githubusercontent.com/zedeo7/dsh-win7-lite/relay/relay.json",
            "https://github.com/zedeo7/dsh-win7-lite/raw/refs/heads/relay/relay.json"
        };

        private static string[] candidates = DefaultCandidates;

        // Public half of the host announcement-signing key. The private key is
        // protected by Windows DPAPI and never leaves the host.
        private const string PublicKeyXml =
            "<RSAKeyValue><Modulus>uKDvH5sTrhrZun4o44WfSfZMm3SUUfOXCoXD0ldEh5nwTP2V6gYXVM9AyPLzwnvtTi/gfPFnythrZIqLSq8UOwZZPDXc738T37KpshpCMWh0O7NIj64iXhkOQONtA8ElIKuWdrerzLDOiTdlk5NCakYzq6jPEY/BNN/fHYg9w7rsVmqy9qiXK1XiArSEmtK+v1tIs4cVif7L5mubF4/7BDwcJj8aOc7i+StrVgE2qx0rIyBSwQXfIwaA/HdaWDuDDSA8esyF5LPt0kdCagoBtB2DDP9QaEA7vLG4JMEScf5htp8xeJflMorFJox7nmFIbgK2DSM4wXeH0JAly+4MJQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        public static string ManifestUrl
        {
            get { return candidates[0]; }
        }

        public static void SetManifestUrl(string url)
        {
            ValidateManifestUrl(url);
            candidates = new string[] { url.Trim() };
        }

        private static void ValidateManifestUrl(string url)
        {
            if (string.IsNullOrEmpty(url) || url.Trim().Length == 0)
            {
                throw new ClientException(FailureKind.Input, "地址公告 URL 不能为空。");
            }
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
            {
                throw new ClientException(FailureKind.Input, "地址公告 URL 格式不正确。");
            }
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                !(string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) && uri.IsLoopback))
            {
                throw new ClientException(
                    FailureKind.Input,
                    "地址公告必须使用 https://。只有本机测试地址允许使用 http://。");
            }
        }

        public static bool IsPinggyUrl(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
            string host = uri.Host.ToLowerInvariant();
            const string freeLink = ".run.pinggy-free.link";
            const string pinggyNet = ".free.pinggy.net";
            return (host.EndsWith(freeLink, StringComparison.Ordinal) && host.Length > freeLink.Length) ||
                   (host.EndsWith(pinggyNet, StringComparison.Ordinal) && host.Length > pinggyNet.Length);
        }

        public static RelayAnnouncement Fetch()
        {
            ClientException last = null;
            foreach (string candidate in candidates)
            {
                try
                {
                    return FetchOne(candidate);
                }
                catch (ClientException error)
                {
                    last = error;
                }
            }
            if (last != null) throw last;
            throw new ClientException(FailureKind.Network, "自动检测新地址失败：没有可用的地址公告。");
        }

        private static RelayAnnouncement FetchOne(string manifestUrl)
        {
            ValidateManifestUrl(manifestUrl);
            string requestUrl = manifestUrl.Trim();
            requestUrl += (requestUrl.IndexOf('?') >= 0 ? "&" : "?") + "ts=" +
                DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            string json;
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(requestUrl);
                request.Method = "GET";
                Uri manifestUri = new Uri(requestUrl);
                request.Accept = string.Equals(manifestUri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase)
                    ? "application/vnd.github.raw"
                    : "application/json";
                request.UserAgent = "DSH-Win7-Lite/" + AppInfo.Version;
                request.Timeout = 15000;
                request.ReadWriteTimeout = 15000;
                request.KeepAlive = false;
                request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                using (WebResponse response = request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    json = reader.ReadToEnd();
                }
            }
            catch (WebException error)
            {
                throw new ClientException(
                    FailureKind.Network,
                    "自动检测新地址失败：无法获取签名地址公告（" + error.Status + "）。\n" +
                    "请检查网络和系统时间，或稍后点击“检测新地址”重试。");
            }
            catch (Exception error)
            {
                throw new ClientException(
                    FailureKind.Network,
                    "自动检测新地址失败：" + error.Message);
            }

            if (string.IsNullOrEmpty(json) || json.Length > 65536)
            {
                throw new ClientException(FailureKind.Protocol, "地址公告内容为空或过大，已拒绝自动填入。");
            }

            Dictionary<string, object> data;
            try
            {
                data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            }
            catch
            {
                throw new ClientException(FailureKind.Protocol, "地址公告不是有效的 JSON，已拒绝自动填入。");
            }
            if (data == null)
            {
                throw new ClientException(FailureKind.Protocol, "地址公告为空，已拒绝自动填入。");
            }

            object schemaValue;
            int schema;
            if (!data.TryGetValue("schema", out schemaValue) || !int.TryParse(Convert.ToString(schemaValue), out schema) || schema != 1)
            {
                throw new ClientException(FailureKind.Protocol, "地址公告版本不受支持，已拒绝自动填入。");
            }
            string url = ReadString(data, "url");
            string issuedText = ReadString(data, "issuedAt");
            string expiresText = ReadString(data, "expiresAt");
            string signatureText = ReadString(data, "signature");
            if (url.Length == 0 || issuedText.Length == 0 || expiresText.Length == 0 || signatureText.Length == 0)
            {
                throw new ClientException(FailureKind.Protocol, "地址公告缺少必要字段，已拒绝自动填入。");
            }
            if (!IsPinggyUrl(url))
            {
                throw new ClientException(FailureKind.Protocol, "地址公告中的地址不是受信任的 Pinggy HTTPS 地址，已拒绝自动填入。");
            }

            DateTime issuedUtc;
            DateTime expiresUtc;
            if (!DateTime.TryParse(issuedText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out issuedUtc) ||
                !DateTime.TryParse(expiresText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out expiresUtc))
            {
                throw new ClientException(FailureKind.Protocol, "地址公告的时间格式无效，已拒绝自动填入。");
            }
            if (expiresUtc <= issuedUtc)
            {
                throw new ClientException(FailureKind.Protocol, "地址公告的有效期无效，已拒绝自动填入。");
            }
            DateTime now = DateTime.UtcNow;
            if (issuedUtc > now.AddMinutes(10))
            {
                throw new ClientException(FailureKind.Protocol, "地址公告时间戳异常，请检查本机系统时间。");
            }
            if (now > expiresUtc.AddMinutes(2))
            {
                throw new ClientException(FailureKind.Protocol, "地址公告已过期，已拒绝自动填入。请稍后重试或检查主机端监视程序。");
            }

            byte[] signature;
            try
            {
                signature = Convert.FromBase64String(signatureText);
            }
            catch
            {
                throw new ClientException(FailureKind.Protocol, "地址公告签名格式无效，已拒绝自动填入。");
            }
            string payload = schema.ToString(CultureInfo.InvariantCulture) + "\n" +
                url + "\n" + issuedText + "\n" + expiresText;
            if (!VerifySignature(payload, signature))
            {
                throw new ClientException(FailureKind.Auth, "地址公告签名无效，已拒绝自动填入。");
            }

            RelayAnnouncement announcement = new RelayAnnouncement();
            announcement.Url = url;
            announcement.IssuedUtc = issuedUtc;
            announcement.ExpiresUtc = expiresUtc;
            announcement.AnnouncementUrl = manifestUrl.Trim();
            return announcement;
        }

        private static string ReadString(Dictionary<string, object> data, string key)
        {
            object value;
            if (!data.TryGetValue(key, out value) || value == null) return "";
            return Convert.ToString(value).Trim();
        }

        private static bool VerifySignature(string payload, byte[] signature)
        {
            try
            {
                using (RSA rsa = RSA.Create())
                {
                    rsa.FromXmlString(PublicKeyXml);
                    return rsa.VerifyData(
                        Encoding.UTF8.GetBytes(payload),
                        signature,
                        HashAlgorithmName.SHA256,
                        RSASignaturePadding.Pkcs1);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
