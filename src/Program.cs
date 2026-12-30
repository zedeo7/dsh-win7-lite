using System;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Forms;

namespace DshNativeClient
{
    internal static class AppInfo
    {
        public const string Name = "DSH Win7 Lite";
        public const string Version = "0.3.0";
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
                    delegate(string eventName, System.Collections.Generic.Dictionary<string, object> data)
                    {
                        transcript.Append(eventName);
                        transcript.Append(": ");
                        transcript.Append(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(data));
                        transcript.Append("\n");
                    });
                File.WriteAllText(output, transcript.ToString(), new UTF8Encoding(false));
                Console.WriteLine("DSH native selftest OK");
                Environment.ExitCode = 0;
            }
            catch (Exception error)
            {
                ClientException friendly = ProtocolClient.TranslateException(error);
                File.WriteAllText(output, "ERROR: " + friendly.Message + "\n", new UTF8Encoding(false));
                Console.Error.WriteLine("DSH native selftest failed: " + friendly.Message);
                Environment.ExitCode = 1;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
            }
            catch
            {
                // A windowed process can start without a console; diagnostics are best effort.
            }

            // TLS 1.2 is required for the public HTTPS bridges and discovery feeds.
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            ServicePointManager.Expect100Continue = false;

            string server = null;
            string token = null;
            string selfTestOutput = null;
            string previewOutput = null;
            string discoveryUrl = null;
            bool discoverOnly = false;
            bool healthCheck = false;
            string message = "请只回复：WIN32_OK";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--server" && i + 1 < args.Length) server = args[++i];
                else if (args[i] == "--token" && i + 1 < args.Length) token = args[++i];
                else if (args[i] == "--selftest" && i + 1 < args.Length) selfTestOutput = args[++i];
                else if (args[i] == "--preview" && i + 1 < args.Length) previewOutput = args[++i];
                else if (args[i] == "--discovery-url" && i + 1 < args.Length) discoveryUrl = args[++i];
                else if (args[i] == "--discover") discoverOnly = true;
                else if (args[i] == "--check") healthCheck = true;
                else if (args[i] == "--message" && i + 1 < args.Length) message = args[++i];
            }

            if (!string.IsNullOrEmpty(discoveryUrl))
            {
                try
                {
                    DiscoveryClient.SetManifestUrl(discoveryUrl);
                }
                catch (Exception error)
                {
                    ClientException friendly = ProtocolClient.TranslateException(error);
                    Console.Error.WriteLine("DSH native discovery config failed: " + friendly.Message);
                    return 1;
                }
            }

            if (discoverOnly)
            {
                try
                {
                    RelayAnnouncement announcement = DiscoveryClient.Fetch();
                    Console.WriteLine(
                        "DSH native discovery OK  url={0}  issuedAt={1:yyyy-MM-ddTHH:mm:ssZ}  expiresAt={2:yyyy-MM-ddTHH:mm:ssZ}",
                        announcement.Url,
                        announcement.IssuedUtc,
                        announcement.ExpiresUtc);
                    return 0;
                }
                catch (Exception error)
                {
                    ClientException friendly = ProtocolClient.TranslateException(error);
                    Console.Error.WriteLine("DSH native discovery failed: " + friendly.Message);
                    return 1;
                }
            }

            if (!string.IsNullOrEmpty(previewOutput))
            {
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    ChatForm.SavePreview(previewOutput);
                    Console.WriteLine("DSH native UI preview saved");
                    return 0;
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine("DSH native UI preview failed: " + error);
                    return 1;
                }
            }

            string savedServer;
            string savedToken;
            ConfigStore.Load(out savedServer, out savedToken);
            if (string.IsNullOrEmpty(server)) server = savedServer;
            if (string.IsNullOrEmpty(token)) token = savedToken;

            if (healthCheck)
            {
                try
                {
                    HealthInfo health = ProtocolClient.Probe(server ?? "", token ?? "");
                    Console.WriteLine(
                        "DSH native health OK  model={0}  bridge={1}  latency_ms={2}",
                        health.Model,
                        health.BridgeVersion,
                        health.LatencyMs);
                    return 0;
                }
                catch (Exception error)
                {
                    ClientException friendly = ProtocolClient.TranslateException(error);
                    Console.Error.WriteLine("DSH native health failed: " + friendly.Message);
                    return 1;
                }
            }

            if (!string.IsNullOrEmpty(selfTestOutput))
            {
                SelfTest(selfTestOutput, server ?? "", token ?? "", message);
                return Environment.ExitCode;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ChatForm(server ?? "", token ?? "", false));
            return 0;
        }
    }
}
