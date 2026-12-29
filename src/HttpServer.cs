using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml;

namespace BadmintonChatbot
{
    public class HttpServer : IDisposable
    {
        private const int MaxHeaderBytes = 65536;
        private const int MaxBodyBytes = 2 * 1024 * 1024;
        private const int SocketTimeoutMs = 15000;
        private const string SessionCookieName = "teacher_session";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly StorageService _storage;
        private readonly ChatbotEngine _chatbot;
        private readonly string _publicDir;
        private readonly string _publicDirWithSep;
        private readonly string _teacherPasscode;
        private readonly int _requestedPort;
        private readonly bool _loopbackOnly;

        private readonly object _sessionLock = new object();
        private readonly Dictionary<string, DateTime> _sessions = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        private readonly object _lifecycleLock = new object();
        private TcpListener _listener;
        private Thread _acceptThread;
        private volatile bool _running;
        private int _listeningPort;
        private bool _disposed;

        public HttpServer(
            StorageService storage,
            ChatbotEngine chatbot,
            string publicDir,
            string teacherPasscode,
            int port,
            bool loopbackOnly)
        {
            if (storage == null) throw new ArgumentNullException("storage");
            if (chatbot == null) throw new ArgumentNullException("chatbot");

            _storage = storage;
            _chatbot = chatbot;
            _publicDir = ResolvePublicDir(publicDir);
            _publicDirWithSep = _publicDir.EndsWith(Path.DirectorySeparatorChar.ToString())
                ? _publicDir
                : _publicDir + Path.DirectorySeparatorChar;

            string passcode = teacherPasscode;
            if (string.IsNullOrWhiteSpace(passcode))
            {
                string envPass = Environment.GetEnvironmentVariable("TEACHER_PASSCODE");
                passcode = string.IsNullOrWhiteSpace(envPass) ? "giaovien10" : envPass.Trim();
            }
            _teacherPasscode = passcode;
            _requestedPort = port < 0 ? 8080 : port;
            _loopbackOnly = loopbackOnly;
        }

        public int ListeningPort
        {
            get { return _listeningPort; }
        }

        public string PublicDir
        {
            get { return _publicDir; }
        }

        public static string ResolvePublicDir(string explicitPublicDir)
        {
            List<string> candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(explicitPublicDir))
            {
                candidates.Add(explicitPublicDir.Trim());
            }

            string envPublic = Environment.GetEnvironmentVariable("PUBLIC_DIR");
            if (!string.IsNullOrWhiteSpace(envPublic))
            {
                candidates.Add(envPublic.Trim());
            }

            string cwd = Directory.GetCurrentDirectory();
            AddParentPublicCandidates(candidates, cwd);

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(baseDir))
            {
                AddParentPublicCandidates(candidates, baseDir);
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                try
                {
                    string full = Path.GetFullPath(candidates[i]);
                    if (Directory.Exists(full) && File.Exists(Path.Combine(full, "index.html")))
                    {
                        return full;
                    }
                }
                catch
                {
                    // Ignore invalid candidate paths
                }
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                try
                {
                    string full = Path.GetFullPath(candidates[i]);
                    if (Directory.Exists(full))
                    {
                        return full;
                    }
                }
                catch
                {
                    // Ignore invalid candidate paths
                }
            }

            return Path.GetFullPath(Path.Combine(cwd, "public"));
        }

        private static void AddParentPublicCandidates(List<string> candidates, string startDir)
        {
            try
            {
                string current = Path.GetFullPath(startDir);
                for (int depth = 0; depth < 4 && !string.IsNullOrEmpty(current); depth++)
                {
                    candidates.Add(Path.Combine(current, "public"));
                    DirectoryInfo parent = Directory.GetParent(current);
                    if (parent == null) break;
                    current = parent.FullName;
                }
            }
            catch
            {
                // Ignore path errors
            }
        }

        public void Start()
        {
            lock (_lifecycleLock)
            {
                if (_running) return;
                if (_disposed) throw new ObjectDisposedException("HttpServer");

                IPAddress ip = _loopbackOnly ? IPAddress.Loopback : IPAddress.Any;
                _listener = new TcpListener(ip, _requestedPort);
                _listener.Start();
                _listeningPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _running = true;

                _acceptThread = new Thread(AcceptLoop);
                _acceptThread.IsBackground = true;
                _acceptThread.Name = "HttpServerAcceptLoop";
                _acceptThread.Start();
            }
        }

        public void Stop()
        {
            Thread threadToJoin = null;
            lock (_lifecycleLock)
            {
                if (!_running && _listener == null) return;
                _running = false;
                if (_listener != null)
                {
                    try
                    {
                        _listener.Stop();
                    }
                    catch
                    {
                        // Ignore listener stop errors
                    }
                    _listener = null;
                }
                threadToJoin = _acceptThread;
                _acceptThread = null;
            }

            if (threadToJoin != null && threadToJoin.IsAlive && Thread.CurrentThread != threadToJoin)
            {
                try
                {
                    threadToJoin.Join(1500);
                }
                catch
                {
                    // Ignore join errors
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                TcpListener listener = _listener;
                if (listener == null) break;

                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClientWorkItem, client);
                }
                catch (SocketException)
                {
                    if (!_running) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (InvalidOperationException)
                {
                    if (!_running) break;
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleClientWorkItem(object state)
        {
            TcpClient client = state as TcpClient;
            if (client == null) return;

            try
            {
                using (client)
                {
                    client.ReceiveTimeout = SocketTimeoutMs;
                    client.SendTimeout = SocketTimeoutMs;

                    using (NetworkStream stream = client.GetStream())
                    {
                        ProcessSingleRequest(stream);
                    }
                }
            }
            catch
            {
                // Cleanly ignore aborted probes or client disconnect errors
            }
        }

        private void ProcessSingleRequest(NetworkStream stream)
        {
            HttpParsedRequest req;
            string parseError;
            int parseStatus;
            bool emptyConnection;

            if (!TryReadHttpRequest(stream, out req, out parseStatus, out parseError, out emptyConnection))
            {
                if (emptyConnection)
                {
                    return;
                }
                SendJsonError(stream, parseStatus, parseError, false);
                return;
            }

            bool isApi = req.Path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(req.Path, "/api", StringComparison.OrdinalIgnoreCase);

            try
            {
                DispatchRequest(stream, req, isApi);
            }
            catch (SerializationException)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", isApi);
            }
            catch (XmlException)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", isApi);
            }
            catch (ArgumentException ex)
            {
                SendJsonError(stream, 400, ex.Message, isApi);
            }
            catch (Exception)
            {
                SendJsonError(stream, 500, "Đã xảy ra lỗi xử lý máy chủ.", isApi);
            }
        }

        private static bool TryReadHttpRequest(
            NetworkStream stream,
            out HttpParsedRequest req,
            out int errorStatus,
            out string errorMessage,
            out bool emptyConnection)
        {
            req = null;
            errorStatus = 400;
            errorMessage = "Yêu cầu HTTP không hợp lệ.";
            emptyConnection = false;

            byte[] buffer = new byte[4096];
            using (MemoryStream headerMem = new MemoryStream())
            {
                int headerEndIndex = -1;
                byte[] totalBuf = null;
                int totalLen = 0;

                while (headerEndIndex < 0)
                {
                    int bytesRead;
                    try
                    {
                        bytesRead = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch
                    {
                        if (headerMem.Length == 0)
                        {
                            emptyConnection = true;
                        }
                        return false;
                    }

                    if (bytesRead <= 0)
                    {
                        if (headerMem.Length == 0)
                        {
                            emptyConnection = true;
                        }
                        return false;
                    }

                    headerMem.Write(buffer, 0, bytesRead);
                    if (headerMem.Length > MaxHeaderBytes)
                    {
                        errorStatus = 400;
                        errorMessage = "Phần tiêu đề HTTP vượt quá kích thước cho phép.";
                        return false;
                    }

                    totalBuf = headerMem.ToArray();
                    totalLen = totalBuf.Length;
                    headerEndIndex = FindHeaderTerminator(totalBuf, totalLen);
                }

                string headerText = Encoding.ASCII.GetString(totalBuf, 0, headerEndIndex);
                string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
                {
                    emptyConnection = true;
                    return false;
                }

                string[] reqParts = lines[0].Trim().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (reqParts.Length < 2)
                {
                    return false;
                }

                req = new HttpParsedRequest();
                req.Method = reqParts[0].Trim().ToUpperInvariant();
                string rawTarget = reqParts[1].Trim();

                if (rawTarget.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    rawTarget.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    Uri parsedUri;
                    if (Uri.TryCreate(rawTarget, UriKind.Absolute, out parsedUri))
                    {
                        rawTarget = parsedUri.PathAndQuery;
                    }
                }

                int qIdx = rawTarget.IndexOf('?');
                if (qIdx >= 0)
                {
                    req.Path = rawTarget.Substring(0, qIdx);
                    string rawQuery = rawTarget.Substring(qIdx + 1);
                    ParseQueryString(rawQuery, req.Query);
                }
                else
                {
                    req.Path = rawTarget;
                }

                if (string.IsNullOrEmpty(req.Path))
                {
                    req.Path = "/";
                }

                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrEmpty(line)) continue;
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;

                    string hName = line.Substring(0, colon).Trim();
                    string hVal = line.Substring(colon + 1).Trim();
                    if (string.IsNullOrEmpty(hName)) continue;

                    string existingVal;
                    if (req.Headers.TryGetValue(hName, out existingVal))
                    {
                        string sep = string.Equals(hName, "Cookie", StringComparison.OrdinalIgnoreCase) ? "; " : ", ";
                        req.Headers[hName] = existingVal + sep + hVal;
                    }
                    else
                    {
                        req.Headers[hName] = hVal;
                    }
                }

                string expectHeader;
                if (req.Headers.TryGetValue("Expect", out expectHeader) &&
                    expectHeader.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    byte[] cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                    stream.Write(cont, 0, cont.Length);
                    stream.Flush();
                }

                int bodyStart = headerEndIndex + 4;
                int initialBodyLen = totalLen - bodyStart;

                string transferEncoding;
                if (req.Headers.TryGetValue("Transfer-Encoding", out transferEncoding) &&
                    transferEncoding.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    byte[] chunkedBody;
                    if (!TryReadChunkedBody(stream, totalBuf, bodyStart, initialBodyLen, out chunkedBody, out errorStatus, out errorMessage))
                    {
                        return false;
                    }
                    req.Body = chunkedBody;
                    return true;
                }

                string contentLengthStr;
                if (req.Headers.TryGetValue("Content-Length", out contentLengthStr))
                {
                    long contentLength;
                    if (!long.TryParse(contentLengthStr.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out contentLength) || contentLength < 0)
                    {
                        errorStatus = 400;
                        errorMessage = "Giá trị Content-Length không hợp lệ.";
                        return false;
                    }

                    if (contentLength > MaxBodyBytes)
                    {
                        errorStatus = 413;
                        errorMessage = "Dữ liệu gửi lên vượt quá giới hạn 2 MB.";
                        return false;
                    }

                    int lenInt = (int)contentLength;
                    byte[] body = new byte[lenInt];
                    int copied = Math.Min(initialBodyLen, lenInt);
                    if (copied > 0)
                    {
                        Buffer.BlockCopy(totalBuf, bodyStart, body, 0, copied);
                    }

                    int totalBodyRead = copied;
                    while (totalBodyRead < lenInt)
                    {
                        int n = stream.Read(body, totalBodyRead, lenInt - totalBodyRead);
                        if (n <= 0)
                        {
                            errorStatus = 400;
                            errorMessage = "Nội dung yêu cầu bị cắt ngắn trước khi đủ Content-Length.";
                            return false;
                        }
                        totalBodyRead += n;
                    }

                    req.Body = body;
                }
                else
                {
                    req.Body = new byte[0];
                }

                return true;
            }
        }

        private static int FindHeaderTerminator(byte[] data, int len)
        {
            for (int i = 0; i <= len - 4; i++)
            {
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool TryReadChunkedBody(
            NetworkStream stream,
            byte[] initialBuf,
            int initialOffset,
            int initialLen,
            out byte[] body,
            out int errorStatus,
            out string errorMessage)
        {
            body = null;
            errorStatus = 400;
            errorMessage = "Dữ liệu chunked không hợp lệ.";

            using (MemoryStream rawIn = new MemoryStream())
            using (MemoryStream outMem = new MemoryStream())
            {
                if (initialLen > 0)
                {
                    rawIn.Write(initialBuf, initialOffset, initialLen);
                }

                byte[] temp = new byte[4096];
                long readOffset = 0;

                while (true)
                {
                    string sizeLine;
                    if (!TryReadLineFromBufferOrStream(rawIn, ref readOffset, stream, temp, out sizeLine))
                    {
                        return false;
                    }

                    int semi = sizeLine.IndexOf(';');
                    if (semi >= 0) sizeLine = sizeLine.Substring(0, semi);

                    int chunkSize;
                    if (!int.TryParse(sizeLine.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out chunkSize) || chunkSize < 0)
                    {
                        return false;
                    }

                    if (chunkSize == 0)
                    {
                        break;
                    }

                    if (outMem.Length + chunkSize > MaxBodyBytes)
                    {
                        errorStatus = 413;
                        errorMessage = "Dữ liệu gửi lên vượt quá giới hạn 2 MB.";
                        return false;
                    }

                    while (rawIn.Length - readOffset < chunkSize + 2)
                    {
                        int n = stream.Read(temp, 0, temp.Length);
                        if (n <= 0) return false;
                        long prevPos = rawIn.Position;
                        rawIn.Position = rawIn.Length;
                        rawIn.Write(temp, 0, n);
                        rawIn.Position = prevPos;
                    }

                    byte[] all = rawIn.GetBuffer();
                    outMem.Write(all, (int)readOffset, chunkSize);
                    readOffset += chunkSize + 2; // Skip chunk data + \r\n
                }

                body = outMem.ToArray();
                return true;
            }
        }

        private static bool TryReadLineFromBufferOrStream(
            MemoryStream rawIn,
            ref long readOffset,
            NetworkStream stream,
            byte[] temp,
            out string line)
        {
            line = null;
            while (true)
            {
                byte[] buf = rawIn.GetBuffer();
                int len = (int)rawIn.Length;
                for (int i = (int)readOffset; i <= len - 2; i++)
                {
                    if (buf[i] == 13 && buf[i + 1] == 10)
                    {
                        line = Encoding.ASCII.GetString(buf, (int)readOffset, i - (int)readOffset);
                        readOffset = i + 2;
                        return true;
                    }
                }

                int n = stream.Read(temp, 0, temp.Length);
                if (n <= 0) return false;
                rawIn.Position = rawIn.Length;
                rawIn.Write(temp, 0, n);
            }
        }

        private static void ParseQueryString(string rawQuery, Dictionary<string, string> queryDict)
        {
            if (string.IsNullOrEmpty(rawQuery)) return;
            string[] pairs = rawQuery.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                string pair = pairs[i];
                if (string.IsNullOrEmpty(pair)) continue;

                int eq = pair.IndexOf('=');
                string rawKey = eq >= 0 ? pair.Substring(0, eq) : pair;
                string rawVal = eq >= 0 ? pair.Substring(eq + 1) : "";

                string key = DecodeQueryComponent(rawKey);
                string val = DecodeQueryComponent(rawVal);

                if (!string.IsNullOrEmpty(key))
                {
                    queryDict[key] = val;
                }
            }
        }

        private static string DecodeQueryComponent(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return Uri.UnescapeDataString(s.Replace('+', ' '));
        }

        private void DispatchRequest(NetworkStream stream, HttpParsedRequest req, bool isApi)
        {
            string method = req.Method;
            string path = req.Path;

            if (method == "GET" && string.Equals(path, "/favicon.ico", StringComparison.OrdinalIgnoreCase))
            {
                SendEmptyResponse(stream, 204, "No Content", null, false);
                return;
            }

            // Public API routes
            if (method == "GET" && string.Equals(path, "/api/health", StringComparison.OrdinalIgnoreCase))
            {
                HandleHealth(stream);
                return;
            }

            if (method == "GET" && string.Equals(path, "/api/lessons", StringComparison.OrdinalIgnoreCase))
            {
                HandleGetLessons(stream);
                return;
            }

            if (method == "GET" && path.StartsWith("/api/lessons/", StringComparison.OrdinalIgnoreCase))
            {
                string idSeg = path.Substring("/api/lessons/".Length);
                if (!string.IsNullOrEmpty(idSeg) && idSeg.IndexOf('/') < 0)
                {
                    HandleGetLessonById(stream, Uri.UnescapeDataString(idSeg));
                    return;
                }
            }

            if (method == "POST" && string.Equals(path, "/api/chat", StringComparison.OrdinalIgnoreCase))
            {
                HandlePostChat(stream, req);
                return;
            }

            // Teacher Auth routes (unauthenticated allowed)
            if (method == "POST" && string.Equals(path, "/api/teacher/login", StringComparison.OrdinalIgnoreCase))
            {
                HandleTeacherLogin(stream, req);
                return;
            }

            if (method == "POST" && string.Equals(path, "/api/teacher/logout", StringComparison.OrdinalIgnoreCase))
            {
                HandleTeacherLogout(stream, req);
                return;
            }

            // Protected Teacher API routes
            if (path.StartsWith("/api/teacher/", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/api/teacher", StringComparison.OrdinalIgnoreCase))
            {
                if (!IsTeacherAuthenticated(req))
                {
                    SendJsonError(stream, 401, "Chưa đăng nhập khu vực giáo viên.", true);
                    return;
                }

                if (method == "GET" && string.Equals(path, "/api/teacher/session", StringComparison.OrdinalIgnoreCase))
                {
                    SessionResponse sess = new SessionResponse();
                    sess.authenticated = true;
                    SendJson(stream, 200, sess, true, null);
                    return;
                }

                if (method == "GET" && string.Equals(path, "/api/teacher/lessons", StringComparison.OrdinalIgnoreCase))
                {
                    HandleGetLessons(stream);
                    return;
                }

                if (method == "POST" && string.Equals(path, "/api/teacher/lessons", StringComparison.OrdinalIgnoreCase))
                {
                    HandleCreateLesson(stream, req);
                    return;
                }

                if (path.StartsWith("/api/teacher/lessons/", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = path.Substring("/api/teacher/lessons/".Length);
                    if (method == "POST" && rest.EndsWith("/activate", StringComparison.OrdinalIgnoreCase))
                    {
                        string idPart = rest.Substring(0, rest.Length - "/activate".Length);
                        if (!string.IsNullOrEmpty(idPart) && idPart.IndexOf('/') < 0)
                        {
                            HandleActivateLesson(stream, Uri.UnescapeDataString(idPart));
                            return;
                        }
                    }
                    else if (!string.IsNullOrEmpty(rest) && rest.IndexOf('/') < 0)
                    {
                        string lessonId = Uri.UnescapeDataString(rest);
                        if (method == "PUT")
                        {
                            HandleUpdateLesson(stream, req, lessonId);
                            return;
                        }
                        if (method == "DELETE")
                        {
                            HandleDeleteLesson(stream, lessonId);
                            return;
                        }
                    }
                }

                if (method == "GET" && string.Equals(path, "/api/teacher/questions", StringComparison.OrdinalIgnoreCase))
                {
                    HandleGetQuestions(stream, req);
                    return;
                }

                if (method == "DELETE" && path.StartsWith("/api/teacher/questions/", StringComparison.OrdinalIgnoreCase))
                {
                    string idSeg = path.Substring("/api/teacher/questions/".Length);
                    if (!string.IsNullOrEmpty(idSeg) && idSeg.IndexOf('/') < 0)
                    {
                        HandleDeleteQuestion(stream, Uri.UnescapeDataString(idSeg));
                        return;
                    }
                }

                if (string.Equals(path, "/api/teacher/settings", StringComparison.OrdinalIgnoreCase))
                {
                    if (method == "GET")
                    {
                        SendJson(stream, 200, _storage.GetPublicSettings(), true, null);
                        return;
                    }
                    if (method == "PUT")
                    {
                        HandleUpdateSettings(stream, req);
                        return;
                    }
                }

                if (method == "POST" && string.Equals(path, "/api/teacher/test-email", StringComparison.OrdinalIgnoreCase))
                {
                    HandleTestEmail(stream);
                    return;
                }

                SendJsonError(stream, 404, "Không tìm thấy đường dẫn API giáo viên.", true);
                return;
            }

            if (isApi)
            {
                SendJsonError(stream, 404, "Không tìm thấy đường dẫn API.", true);
                return;
            }

            // Static pages & assets
            if (method == "GET" || method == "HEAD")
            {
                ServeStaticFile(stream, path, method == "HEAD");
                return;
            }

            SendJsonError(stream, 405, "Phương thức HTTP không được hỗ trợ.", false);
        }

        private void HandleHealth(NetworkStream stream)
        {
            List<Lesson> lessons = _storage.GetLessons();
            Lesson active = _storage.GetActiveLesson();

            HealthResponse resp = new HealthResponse();
            resp.status = "ok";
            resp.activeLessonId = active != null ? active.id : "";
            resp.lessonCount = lessons.Count;
            resp.timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleGetLessons(NetworkStream stream)
        {
            List<Lesson> lessons = _storage.GetLessons();
            Lesson active = _storage.GetActiveLesson();

            LessonsResponse resp = new LessonsResponse();
            resp.activeLessonId = active != null ? active.id : "";
            resp.lessons = lessons;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleGetLessonById(NetworkStream stream, string id)
        {
            Lesson lesson = _storage.GetLessonById(id);
            if (lesson == null)
            {
                SendJsonError(stream, 404, "Không tìm thấy bài học.", true);
                return;
            }
            LessonResponse resp = new LessonResponse();
            resp.lesson = lesson;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandlePostChat(NetworkStream stream, HttpParsedRequest req)
        {
            if (req.Body == null || req.Body.Length == 0)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            ChatRequest chatReq = JsonHelper.DeserializeFromBytes<ChatRequest>(req.Body);
            if (chatReq == null)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }
            chatReq.EnsureDefaults();

            string studentName = chatReq.studentName.Trim();
            string studentClass = chatReq.studentClass.Trim();
            string question = chatReq.question.Trim();
            string requestedLessonId = chatReq.lessonId.Trim();

            if (string.IsNullOrEmpty(studentName))
            {
                SendJsonError(stream, 400, "Vui lòng nhập Họ và tên học sinh.", true);
                return;
            }
            if (studentName.Length > 80)
            {
                SendJsonError(stream, 400, "Họ và tên tối đa 80 kí tự.", true);
                return;
            }
            if (string.IsNullOrEmpty(studentClass))
            {
                SendJsonError(stream, 400, "Vui lòng nhập Lớp của học sinh.", true);
                return;
            }
            if (studentClass.Length > 30)
            {
                SendJsonError(stream, 400, "Tên lớp tối đa 30 kí tự.", true);
                return;
            }
            if (string.IsNullOrEmpty(question))
            {
                SendJsonError(stream, 400, "Vui lòng nhập nội dung câu hỏi.", true);
                return;
            }
            if (question.Length > 1000)
            {
                SendJsonError(stream, 400, "Câu hỏi quá dài (tối đa 1000 kí tự).", true);
                return;
            }

            Lesson targetLesson = null;
            if (!string.IsNullOrEmpty(requestedLessonId))
            {
                targetLesson = _storage.GetLessonById(requestedLessonId);
            }
            if (targetLesson == null)
            {
                targetLesson = _storage.GetActiveLesson();
            }

            AppSettings effectiveSettings = _storage.GetEffectiveSettings();
            ChatAnswerResult answerResult = _chatbot.Answer(question, targetLesson, effectiveSettings);

            // Mandatory Persistence Ordering:
            // 1. Save StudentQuestionLog with emailStatus = "pending" BEFORE sending email.
            StudentQuestionLog log = new StudentQuestionLog();
            log.id = Guid.NewGuid().ToString("N");
            log.studentName = studentName;
            log.studentClass = studentClass;
            log.lessonId = targetLesson != null ? targetLesson.id : "";
            log.lessonTitle = targetLesson != null ? targetLesson.title : "";
            log.question = question;
            log.answer = answerResult.Answer ?? "";
            log.sourceType = answerResult.SourceType ?? "";
            log.matchedRefs = answerResult.MatchedRefs ?? new List<string>();
            log.emailStatus = "pending";
            log.emailRecipient = effectiveSettings.teacherEmail;
            log.emailError = "";
            log.createdAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

            StudentQuestionLog savedLog = _storage.AddQuestionLog(log);

            // 2. Dispatch email notification (never throws).
            EmailDispatchResult emailResult = EmailService.SendQuestionNotification(effectiveSettings, savedLog);

            // 3. Update persisted log with final email delivery status.
            savedLog.emailStatus = emailResult.EmailStatus;
            savedLog.emailRecipient = emailResult.Recipient;
            savedLog.emailError = emailResult.Error;
            _storage.UpdateQuestionLog(savedLog);

            ChatResponse resp = new ChatResponse();
            resp.questionId = savedLog.id;
            resp.lessonId = savedLog.lessonId;
            resp.lessonTitle = savedLog.lessonTitle;
            resp.answer = savedLog.answer;
            resp.sourceType = savedLog.sourceType;
            resp.matchedRefs = savedLog.matchedRefs;
            resp.emailStatus = savedLog.emailStatus;
            resp.createdAt = savedLog.createdAt;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleTeacherLogin(NetworkStream stream, HttpParsedRequest req)
        {
            if (req.Body == null || req.Body.Length == 0)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            LoginRequest loginReq = JsonHelper.DeserializeFromBytes<LoginRequest>(req.Body);
            if (loginReq == null)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }
            loginReq.EnsureDefaults();

            if (!string.Equals(loginReq.passcode, _teacherPasscode, StringComparison.Ordinal))
            {
                SendJsonError(stream, 401, "Mã truy cập giáo viên không chính xác.", true);
                return;
            }

            string token = GenerateSessionToken();
            DateTime now = DateTime.UtcNow;
            DateTime expiresAt = now.AddHours(24);

            lock (_sessionLock)
            {
                PruneExpiredSessionsLocked(now);
                _sessions[token] = expiresAt;
            }

            LoginResponse resp = new LoginResponse();
            resp.ok = true;
            resp.token = token;

            List<string> extraHeaders = new List<string>();
            extraHeaders.Add(string.Format("Set-Cookie: {0}={1}; Path=/; HttpOnly; SameSite=Lax", SessionCookieName, token));
            SendJson(stream, 200, resp, true, extraHeaders);
        }

        private void HandleTeacherLogout(NetworkStream stream, HttpParsedRequest req)
        {
            string bearerToken = ExtractBearerToken(req);
            string cookieToken = ExtractCookieToken(req);

            lock (_sessionLock)
            {
                if (!string.IsNullOrEmpty(bearerToken))
                {
                    _sessions.Remove(bearerToken);
                }
                if (!string.IsNullOrEmpty(cookieToken))
                {
                    _sessions.Remove(cookieToken);
                }
            }

            OkResponse resp = new OkResponse();
            resp.ok = true;

            List<string> extraHeaders = new List<string>();
            extraHeaders.Add(string.Format("Set-Cookie: {0}=; Path=/; Max-Age=0; HttpOnly; SameSite=Lax", SessionCookieName));
            SendJson(stream, 200, resp, true, extraHeaders);
        }

        private void HandleCreateLesson(NetworkStream stream, HttpParsedRequest req)
        {
            if (req.Body == null || req.Body.Length == 0)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            Lesson input = JsonHelper.DeserializeFromBytes<Lesson>(req.Body);
            if (input == null)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            Lesson created = _storage.CreateLesson(input);
            LessonResponse resp = new LessonResponse();
            resp.lesson = created;
            SendJson(stream, 201, resp, true, null);
        }

        private void HandleUpdateLesson(NetworkStream stream, HttpParsedRequest req, string id)
        {
            if (req.Body == null || req.Body.Length == 0)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            Lesson input = JsonHelper.DeserializeFromBytes<Lesson>(req.Body);
            if (input == null)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            Lesson updated = _storage.UpdateLesson(id, input);
            if (updated == null)
            {
                SendJsonError(stream, 404, "Không tìm thấy bài học.", true);
                return;
            }

            LessonResponse resp = new LessonResponse();
            resp.lesson = updated;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleActivateLesson(NetworkStream stream, string id)
        {
            Lesson activated = _storage.ActivateLesson(id);
            if (activated == null)
            {
                SendJsonError(stream, 404, "Không tìm thấy bài học.", true);
                return;
            }

            ActivateLessonResponse resp = new ActivateLessonResponse();
            resp.activeLessonId = activated.id;
            resp.lesson = activated;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleDeleteLesson(NetworkStream stream, string id)
        {
            string err;
            if (!_storage.DeleteLesson(id, out err))
            {
                int status = (!string.IsNullOrEmpty(err) && err.IndexOf("cuối cùng", StringComparison.OrdinalIgnoreCase) >= 0) ? 400 : 404;
                SendJsonError(stream, status, err, true);
                return;
            }

            Lesson active = _storage.GetActiveLesson();
            OkResponse resp = new OkResponse();
            resp.ok = true;
            resp.activeLessonId = active != null ? active.id : "";
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleGetQuestions(NetworkStream stream, HttpParsedRequest req)
        {
            string lessonId;
            req.Query.TryGetValue("lessonId", out lessonId);
            string search;
            req.Query.TryGetValue("search", out search);

            List<StudentQuestionLog> questions = _storage.GetQuestions(lessonId, search);
            QuestionsResponse resp = new QuestionsResponse();
            resp.total = questions.Count;
            resp.questions = questions;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleDeleteQuestion(NetworkStream stream, string id)
        {
            if (!_storage.DeleteQuestionLog(id))
            {
                SendJsonError(stream, 404, "Không tìm thấy câu hỏi.", true);
                return;
            }

            OkResponse resp = new OkResponse();
            resp.ok = true;
            SendJson(stream, 200, resp, true, null);
        }

        private void HandleUpdateSettings(NetworkStream stream, HttpParsedRequest req)
        {
            if (req.Body == null || req.Body.Length == 0)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            UpdateSettingsRequest settingsReq = JsonHelper.DeserializeFromBytes<UpdateSettingsRequest>(req.Body);
            if (settingsReq == null)
            {
                SendJsonError(stream, 400, "Dữ liệu JSON không hợp lệ.", true);
                return;
            }

            PublicSettingsDto dto = _storage.UpdateSettings(settingsReq);
            SendJson(stream, 200, dto, true, null);
        }

        private void HandleTestEmail(NetworkStream stream)
        {
            AppSettings effective = _storage.GetEffectiveSettings();
            EmailDispatchResult dispatch = EmailService.SendTestEmail(effective);

            TestEmailResponse resp = new TestEmailResponse();
            resp.emailStatus = dispatch.EmailStatus;
            resp.recipient = dispatch.Recipient;
            resp.error = dispatch.Error;
            SendJson(stream, 200, resp, true, null);
        }

        private bool IsTeacherAuthenticated(HttpParsedRequest req)
        {
            string bearerToken = ExtractBearerToken(req);
            if (!string.IsNullOrEmpty(bearerToken) && ValidateSessionToken(bearerToken))
            {
                return true;
            }

            string cookieToken = ExtractCookieToken(req);
            if (!string.IsNullOrEmpty(cookieToken) && ValidateSessionToken(cookieToken))
            {
                return true;
            }

            return false;
        }

        private bool ValidateSessionToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return false;
            DateTime now = DateTime.UtcNow;

            lock (_sessionLock)
            {
                DateTime expiresAt;
                if (!_sessions.TryGetValue(token, out expiresAt))
                {
                    return false;
                }
                if (expiresAt <= now)
                {
                    _sessions.Remove(token);
                    return false;
                }
                return true;
            }
        }

        private void PruneExpiredSessionsLocked(DateTime now)
        {
            List<string> expired = null;
            foreach (KeyValuePair<string, DateTime> kv in _sessions)
            {
                if (kv.Value <= now)
                {
                    if (expired == null) expired = new List<string>();
                    expired.Add(kv.Key);
                }
            }
            if (expired != null)
            {
                for (int i = 0; i < expired.Count; i++)
                {
                    _sessions.Remove(expired[i]);
                }
            }
        }

        private static string GenerateSessionToken()
        {
            byte[] bytes = new byte[32];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }
            StringBuilder sb = new StringBuilder(64);
            for (int i = 0; i < bytes.Length; i++)
            {
                sb.Append(bytes[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static string ExtractBearerToken(HttpParsedRequest req)
        {
            string auth;
            if (!req.Headers.TryGetValue("Authorization", out auth) || string.IsNullOrWhiteSpace(auth))
            {
                return "";
            }
            string trimmed = auth.Trim();
            if (trimmed.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return trimmed.Substring("Bearer ".Length).Trim();
            }
            return "";
        }

        private static string ExtractCookieToken(HttpParsedRequest req)
        {
            string cookieHeader;
            if (!req.Headers.TryGetValue("Cookie", out cookieHeader) || string.IsNullOrWhiteSpace(cookieHeader))
            {
                return "";
            }

            string[] parts = cookieHeader.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (string.IsNullOrEmpty(part)) continue;
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;

                string name = part.Substring(0, eq).Trim();
                string val = part.Substring(eq + 1).Trim();
                if (string.Equals(name, SessionCookieName, StringComparison.Ordinal))
                {
                    return val;
                }
            }
            return "";
        }

        private void ServeStaticFile(NetworkStream stream, string requestPath, bool headOnly)
        {
            string relPath;
            if (string.Equals(requestPath, "/", StringComparison.Ordinal))
            {
                relPath = "index.html";
            }
            else if (string.Equals(requestPath, "/teacher", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(requestPath, "/teacher/", StringComparison.OrdinalIgnoreCase))
            {
                relPath = "teacher.html";
            }
            else
            {
                relPath = requestPath.TrimStart('/');
            }

            string decodedRel;
            try
            {
                decodedRel = Uri.UnescapeDataString(relPath);
            }
            catch
            {
                SendJsonError(stream, 400, "Đường dẫn không hợp lệ.", false);
                return;
            }

            if (string.IsNullOrWhiteSpace(decodedRel) ||
                decodedRel.IndexOf('\0') >= 0 ||
                decodedRel.IndexOf("..", StringComparison.Ordinal) >= 0 ||
                decodedRel.IndexOf('\\') >= 0 ||
                decodedRel.IndexOf(':') >= 0)
            {
                SendJsonError(stream, 403, "Truy cập bị từ chối.", false);
                return;
            }

            string osRel = decodedRel.Replace('/', Path.DirectorySeparatorChar);
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(Path.Combine(_publicDir, osRel));
            }
            catch
            {
                SendJsonError(stream, 400, "Đường dẫn không hợp lệ.", false);
                return;
            }

            if (!fullPath.StartsWith(_publicDirWithSep, StringComparison.OrdinalIgnoreCase))
            {
                SendJsonError(stream, 403, "Truy cập bị từ chối.", false);
                return;
            }

            if (!File.Exists(fullPath))
            {
                SendJsonError(stream, 404, "Không tìm thấy tài nguyên.", false);
                return;
            }

            byte[] fileBytes = File.ReadAllBytes(fullPath);
            string contentType = GetMimeType(fullPath);
            SendRawResponse(stream, 200, GetReasonPhrase(200), contentType, headOnly ? new byte[0] : fileBytes, fileBytes.Length, false, null, headOnly);
        }

        private static string GetMimeType(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            switch (ext)
            {
                case ".html":
                case ".htm":
                    return "text/html; charset=utf-8";
                case ".css":
                    return "text/css; charset=utf-8";
                case ".js":
                    return "application/javascript; charset=utf-8";
                case ".json":
                    return "application/json; charset=utf-8";
                case ".svg":
                    return "image/svg+xml";
                case ".png":
                    return "image/png";
                case ".jpg":
                case ".jpeg":
                    return "image/jpeg";
                case ".ico":
                    return "image/x-icon";
                case ".txt":
                    return "text/plain; charset=utf-8";
                default:
                    return "application/octet-stream";
            }
        }

        private static void SendJson<T>(NetworkStream stream, int statusCode, T payload, bool noStore, List<string> extraHeaders)
        {
            byte[] bytes = JsonHelper.SerializeToBytes(payload);
            SendRawResponse(stream, statusCode, GetReasonPhrase(statusCode), "application/json; charset=utf-8", bytes, bytes.Length, noStore, extraHeaders, false);
        }

        private static void SendJsonError(NetworkStream stream, int statusCode, string message, bool noStore)
        {
            ErrorResponse err = new ErrorResponse(string.IsNullOrEmpty(message) ? GetReasonPhrase(statusCode) : message);
            SendJson(stream, statusCode, err, noStore, null);
        }

        private static void SendEmptyResponse(NetworkStream stream, int statusCode, string reason, List<string> extraHeaders, bool noStore)
        {
            SendRawResponse(stream, statusCode, reason, null, new byte[0], 0, noStore, extraHeaders, false);
        }

        private static void SendRawResponse(
            NetworkStream stream,
            int statusCode,
            string reason,
            string contentType,
            byte[] bodyBytes,
            int contentLengthHeader,
            bool noStore,
            List<string> extraHeaders,
            bool suppressBody)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat("HTTP/1.1 {0} {1}\r\n", statusCode, reason);
            sb.Append("Connection: close\r\n");
            sb.AppendFormat("Content-Length: {0}\r\n", contentLengthHeader);
            if (!string.IsNullOrEmpty(contentType))
            {
                sb.AppendFormat("Content-Type: {0}\r\n", contentType);
            }
            if (noStore)
            {
                sb.Append("Cache-Control: no-store\r\n");
            }
            sb.Append("X-Content-Type-Options: nosniff\r\n");
            if (extraHeaders != null)
            {
                for (int i = 0; i < extraHeaders.Count; i++)
                {
                    if (!string.IsNullOrEmpty(extraHeaders[i]))
                    {
                        sb.Append(extraHeaders[i]).Append("\r\n");
                    }
                }
            }
            sb.Append("\r\n");

            byte[] headerBytes = Utf8NoBom.GetBytes(sb.ToString());
            stream.Write(headerBytes, 0, headerBytes.Length);
            if (!suppressBody && bodyBytes != null && bodyBytes.Length > 0)
            {
                stream.Write(bodyBytes, 0, bodyBytes.Length);
            }
            stream.Flush();
        }

        private static string GetReasonPhrase(int statusCode)
        {
            switch (statusCode)
            {
                case 200: return "OK";
                case 201: return "Created";
                case 204: return "No Content";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 413: return "Payload Too Large";
                case 500: return "Internal Server Error";
                default: return "OK";
            }
        }

        private class HttpParsedRequest
        {
            public string Method;
            public string Path;
            public Dictionary<string, string> Query;
            public Dictionary<string, string> Headers;
            public byte[] Body;

            public HttpParsedRequest()
            {
                Method = "GET";
                Path = "/";
                Query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                Body = new byte[0];
            }
        }
    }
}
