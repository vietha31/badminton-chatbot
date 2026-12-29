using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace BadmintonChatbot
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch
            {
                // Ignore if console handle is unavailable
            }

            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            int port = ParsePort(GetEnv("PORT"), 8080);
            string passcode = GetEnv("TEACHER_PASSCODE");
            if (string.IsNullOrWhiteSpace(passcode))
            {
                passcode = "giaovien10";
            }

            string dataDir = GetEnv("DATA_DIR");
            if (string.IsNullOrWhiteSpace(dataDir))
            {
                dataDir = Path.Combine(Directory.GetCurrentDirectory(), "data");
            }

            string publicDir = GetEnv("PUBLIC_DIR");
            bool loopbackOnly = ParseBool(GetEnv("LOOPBACK_ONLY"), false);

            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i] ?? "";
                    if ((arg == "--port" || arg == "-p") && i + 1 < args.Length)
                    {
                        port = ParsePort(args[++i], port);
                    }
                    else if (arg == "--data-dir" && i + 1 < args.Length)
                    {
                        dataDir = args[++i];
                    }
                    else if (arg == "--passcode" && i + 1 < args.Length)
                    {
                        if (!string.IsNullOrWhiteSpace(args[i + 1]))
                        {
                            passcode = args[i + 1];
                        }
                        i++;
                    }
                    else if (arg == "--public-dir" && i + 1 < args.Length)
                    {
                        publicDir = args[++i];
                    }
                    else if (arg == "--loopback")
                    {
                        loopbackOnly = true;
                    }
                }
            }

            string resolvedPublicDir = HttpServer.ResolvePublicDir(publicDir);
            StorageService storage = new StorageService(dataDir);
            ChatbotEngine chatbot = new ChatbotEngine();

            using (ManualResetEvent stopEvent = new ManualResetEvent(false))
            using (HttpServer server = new HttpServer(storage, chatbot, resolvedPublicDir, passcode, port, loopbackOnly))
            {
                ConsoleCancelEventHandler cancelHandler = delegate(object sender, ConsoleCancelEventArgs e)
                {
                    e.Cancel = true;
                    stopEvent.Set();
                };

                bool attachedCancel = false;
                try
                {
                    Console.CancelKeyPress += cancelHandler;
                    attachedCancel = true;
                }
                catch
                {
                    // Ignore when running without console input
                }

                EventHandler processExitHandler = delegate(object sender, EventArgs e)
                {
                    stopEvent.Set();
                };
                AppDomain.CurrentDomain.ProcessExit += processExitHandler;

                try
                {
                    server.Start();
                    AppSettings settings = storage.GetEffectiveSettings();

                    Console.WriteLine("============================================================");
                    Console.WriteLine("Tro ly ao Giao duc the chat 10 - Cau long");
                    Console.WriteLine(string.Format("Trang hoc sinh : http://localhost:{0}/", server.ListeningPort));
                    Console.WriteLine(string.Format("Trang giao vien: http://localhost:{0}/teacher", server.ListeningPort));
                    Console.WriteLine(string.Format("Kiem tra he thong: http://localhost:{0}/api/health", server.ListeningPort));
                    Console.WriteLine(string.Format("Thu muc du lieu: {0}", storage.DataDir));
                    Console.WriteLine(string.Format("Thu muc giao dien: {0}", server.PublicDir));
                    Console.WriteLine(string.Format("Email giao vien: {0}", settings.teacherEmail));
                    Console.WriteLine("Nhan Ctrl+C de dung may chu.");
                    Console.WriteLine("============================================================");

                    stopEvent.WaitOne();
                    server.Stop();
                }
                finally
                {
                    AppDomain.CurrentDomain.ProcessExit -= processExitHandler;
                    if (attachedCancel)
                    {
                        try
                        {
                            Console.CancelKeyPress -= cancelHandler;
                        }
                        catch
                        {
                            // Ignore detach errors
                        }
                    }
                }
            }

            return 0;
        }

        private static string GetEnv(string name)
        {
            string val = Environment.GetEnvironmentVariable(name);
            return val == null ? "" : val.Trim();
        }

        private static int ParsePort(string raw, int fallback)
        {
            int p;
            if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw.Trim(), out p) && p >= 0 && p <= 65535)
            {
                return p;
            }
            return fallback;
        }

        private static bool ParseBool(string raw, bool fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            string lower = raw.Trim().ToLowerInvariant();
            if (lower == "true" || lower == "1" || lower == "yes") return true;
            if (lower == "false" || lower == "0" || lower == "no") return false;
            return fallback;
        }
    }
}
