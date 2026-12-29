$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $scriptDir
$srcDir = Join-Path $projectRoot "src"
$publicDir = Join-Path $projectRoot "public"
$repoDataDir = Join-Path $projectRoot "data"

$script:TotalTests = 0
$script:PassedTests = 0
$script:FailedTests = 0
$script:Failures = New-Object System.Collections.Generic.List[string]

function Assert-True {
    param(
        [bool]$Condition,
        [string]$Name,
        [string]$Detail = ""
    )
    $script:TotalTests++
    if ($Condition) {
        $script:PassedTests++
        Write-Host ("  [PASS] {0}" -f $Name) -ForegroundColor Green
    } else {
        $script:FailedTests++
        $msg = if ([string]::IsNullOrWhiteSpace($Detail)) { $Name } else { "{0} -- {1}" -f $Name, $Detail }
        $script:Failures.Add($msg)
        Write-Host ("  [FAIL] {0}" -f $msg) -ForegroundColor Red
    }
}

function Assert-Equal {
    param(
        $Actual,
        $Expected,
        [string]$Name
    )
    $ok = ($Actual -eq $Expected)
    Assert-True -Condition $ok -Name $Name -Detail ("Expected '{0}', got '{1}'" -f $Expected, $Actual)
}

function Assert-Contains {
    param(
        [string]$Haystack,
        [string]$Needle,
        [string]$Name
    )
    if ($null -eq $Haystack) { $Haystack = "" }
    $ok = $Haystack.IndexOf($Needle, [System.StringComparison]::OrdinalIgnoreCase) -ge 0
    Assert-True -Condition $ok -Name $Name -Detail ("Missing '{0}' in: {1}" -f $Needle, ($Haystack.Substring(0, [Math]::Min(180, $Haystack.Length))))
}

function Assert-ContainsAny {
    param(
        [string]$Haystack,
        [string[]]$Needles,
        [string]$Name
    )
    if ($null -eq $Haystack) { $Haystack = "" }
    $matched = $false
    foreach ($n in $Needles) {
        if ($Haystack.IndexOf($n, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
            $matched = $true
            break
        }
    }
    Assert-True -Condition $matched -Name $Name -Detail ("Expected one of [{0}] in: {1}" -f ($Needles -join ", "), ($Haystack.Substring(0, [Math]::Min(180, $Haystack.Length))))
}

function Invoke-Http {
    param(
        [string]$Method,
        [string]$Url,
        $Body = $null,
        [string]$ContentType = "application/json; charset=utf-8",
        [hashtable]$Headers = $null
    )
    $req = [System.Net.HttpWebRequest]::Create($Url)
    $req.Method = $Method
    $req.Timeout = 15000
    $req.ReadWriteTimeout = 15000
    $req.AllowAutoRedirect = $false
    if ($null -ne $Headers) {
        foreach ($k in $Headers.Keys) {
            $req.Headers[$k] = [string]$Headers[$k]
        }
    }
    if ($PSBoundParameters.ContainsKey("Body") -and $null -ne $Body) {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes([string]$Body)
        $req.ContentType = $ContentType
        $req.ContentLength = $bytes.Length
        $reqStream = $req.GetRequestStream()
        try {
            $reqStream.Write($bytes, 0, $bytes.Length)
        } finally {
            $reqStream.Dispose()
        }
    }

    $resp = $null
    $statusCode = 0
    $respBody = ""
    $respHeaders = @{}
    $setCookies = New-Object System.Collections.Generic.List[string]

    try {
        $resp = [System.Net.HttpWebResponse]$req.GetResponse()
        $statusCode = [int]$resp.StatusCode
    } catch [System.Net.WebException] {
        if ($null -ne $_.Exception.Response) {
            $resp = [System.Net.HttpWebResponse]$_.Exception.Response
            $statusCode = [int]$resp.StatusCode
        } else {
            throw
        }
    }

    try {
        foreach ($hName in $resp.Headers.AllKeys) {
            $respHeaders[$hName] = $resp.Headers[$hName]
            if ($hName -ieq "Set-Cookie") {
                foreach ($v in $resp.Headers.GetValues($hName)) {
                    $setCookies.Add($v)
                }
            }
        }
        $stream = $resp.GetResponseStream()
        if ($null -ne $stream) {
            $reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)
            try {
                $respBody = $reader.ReadToEnd()
            } finally {
                $reader.Dispose()
            }
        }
    } finally {
        if ($null -ne $resp) { $resp.Dispose() }
    }

    $json = $null
    $ct = if ($respHeaders.ContainsKey("Content-Type")) { $respHeaders["Content-Type"] } else { "" }
    if ($ct -match "application/json" -and -not [string]::IsNullOrWhiteSpace($respBody)) {
        try {
            $json = $respBody | ConvertFrom-Json
        } catch {
            $json = $null
        }
    }

    return [PSCustomObject]@{
        StatusCode  = $statusCode
        Body        = $respBody
        Json        = $json
        Headers     = $respHeaders
        SetCookies  = $setCookies.ToArray()
        ContentType = $ct
    }
}

function Invoke-RawHttpGet {
    param(
        [string]$HostName,
        [int]$Port,
        [string]$RawPath
    )
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $client.Connect($HostName, $Port)
        $client.ReceiveTimeout = 5000
        $client.SendTimeout = 5000
        $stream = $client.GetStream()
        $reqText = "GET {0} HTTP/1.1`r`nHost: {1}:{2}`r`nConnection: close`r`n`r`n" -f $RawPath, $HostName, $Port
        $bytes = [System.Text.Encoding]::ASCII.GetBytes($reqText)
        $stream.Write($bytes, 0, $bytes.Length)
        $stream.Flush()
        $reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::UTF8)
        $rawResp = $reader.ReadToEnd()
        $statusLine = ($rawResp -split "`r`n")[0]
        $code = 0
        if ($statusLine -match "^HTTP/\d\.\d\s+(\d{3})") {
            $code = [int]$Matches[1]
        }
        return [PSCustomObject]@{
            StatusCode = $code
            Raw        = $rawResp
        }
    } finally {
        $client.Close()
    }
}

function Get-EphemeralClosedPort {
    $l = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
    $l.Start()
    $p = ([System.Net.IPEndPoint]$l.LocalEndpoint).Port
    $l.Stop()
    return $p
}

Write-Host "=== Milestone M5: Comprehensive Black-Box Acceptance Test Suite ===" -ForegroundColor Cyan

# ------------------------------------------------------------------------------
# 1. Compilation (src/*.cs with /codepage:65001 /warnaserror)
# ------------------------------------------------------------------------------
Write-Host "`n[1/11] Compiling src/*.cs in memory (/codepage:65001 /warnaserror)..." -ForegroundColor Yellow
$csFiles = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
Assert-True -Condition ($csFiles.Count -ge 7) -Name "Found C# source files in src/" -Detail ("Count={0}" -f $csFiles.Count)

if (-not ([System.Management.Automation.PSTypeName]"BadmintonChatbot.HttpServer").Type) {
    $cp = New-Object System.CodeDom.Compiler.CompilerParameters
    $cp.GenerateInMemory = $true
    $cp.CompilerOptions = "/codepage:65001 /warnaserror"
    [void]$cp.ReferencedAssemblies.Add("System.dll")
    [void]$cp.ReferencedAssemblies.Add("System.Core.dll")
    [void]$cp.ReferencedAssemblies.Add("System.Runtime.Serialization.dll")
    [void]$cp.ReferencedAssemblies.Add("System.Xml.dll")

    $compileOk = $false
    $compileErr = ""
    try {
        Add-Type -Path $csFiles -CompilerParameters $cp -ErrorAction Stop
        $compileOk = $true
    } catch {
        $compileErr = $_.Exception.Message
    }
    Assert-True -Condition $compileOk -Name "C# 5 compilation succeeds with 0 errors and 0 warnings" -Detail $compileErr
    if (-not $compileOk) {
        throw "Compilation failed: $compileErr"
    }
} else {
    Assert-True -Condition $true -Name "BadmintonChatbot types loaded in session"
}

# Compile in-process MockSmtpServer (with RFC 2047 + Base64/Quoted-Printable UTF-8 decoder)
if (-not ([System.Management.Automation.PSTypeName]"TestHarness.MockSmtpServer").Type) {
    $mockSmtpCode = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace TestHarness
{
    public class CapturedEmail
    {
        public string MailFrom = "";
        public List<string> RcptTo = new List<string>();
        public string RawData = "";
        public string DecodedSubject = "";
        public string DecodedBody = "";
    }

    public class MockSmtpServer : IDisposable
    {
        private TcpListener _listener;
        private Thread _thread;
        private volatile bool _running;
        private readonly object _lock = new object();
        private readonly List<CapturedEmail> _emails = new List<CapturedEmail>();

        public int Port { get; private set; }

        public void Start()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _running = true;
            _thread = new Thread(AcceptLoop);
            _thread.IsBackground = true;
            _thread.Start();
        }

        public int EmailCount
        {
            get { lock (_lock) { return _emails.Count; } }
        }

        public CapturedEmail[] GetEmails()
        {
            lock (_lock) { return _emails.ToArray(); }
        }

        public void ClearEmails()
        {
            lock (_lock) { _emails.Clear(); }
        }

        private void AcceptLoop()
        {
            while (_running)
            {
                try
                {
                    TcpClient client = _listener.AcceptTcpClient();
                    Thread worker = new Thread(HandleClient);
                    worker.IsBackground = true;
                    worker.Start(client);
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleClient(object obj)
        {
            TcpClient client = (TcpClient)obj;
            try
            {
                client.ReceiveTimeout = 10000;
                client.SendTimeout = 10000;
                using (NetworkStream stream = client.GetStream())
                using (StreamReader reader = new StreamReader(stream, Encoding.ASCII))
                using (StreamWriter writer = new StreamWriter(stream, Encoding.ASCII))
                {
                    writer.NewLine = "\r\n";
                    writer.AutoFlush = true;
                    writer.WriteLine("220 localhost MockSMTP ready");

                    CapturedEmail current = new CapturedEmail();
                    bool inData = false;
                    StringBuilder dataBuf = new StringBuilder();

                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (inData)
                        {
                            if (line == ".")
                            {
                                inData = false;
                                current.RawData = dataBuf.ToString();
                                ParseMime(current);
                                lock (_lock)
                                {
                                    _emails.Add(current);
                                }
                                current = new CapturedEmail();
                                dataBuf.Length = 0;
                                writer.WriteLine("250 2.0.0 OK");
                            }
                            else
                            {
                                if (line.StartsWith("..")) line = line.Substring(1);
                                dataBuf.Append(line).Append("\r\n");
                            }
                            continue;
                        }

                        string upper = line.ToUpperInvariant();
                        if (upper.StartsWith("EHLO"))
                        {
                            writer.WriteLine("250-localhost");
                            writer.WriteLine("250 SIZE 10485760");
                        }
                        else if (upper.StartsWith("HELO"))
                        {
                            writer.WriteLine("250 localhost");
                        }
                        else if (upper.StartsWith("MAIL FROM:"))
                        {
                            current.MailFrom = line.Substring(10).Trim();
                            writer.WriteLine("250 2.1.0 OK");
                        }
                        else if (upper.StartsWith("RCPT TO:"))
                        {
                            current.RcptTo.Add(line.Substring(8).Trim());
                            writer.WriteLine("250 2.1.5 OK");
                        }
                        else if (upper == "DATA")
                        {
                            inData = true;
                            dataBuf.Length = 0;
                            writer.WriteLine("354 Start mail input; end with <CRLF>.<CRLF>");
                        }
                        else if (upper == "RSET")
                        {
                            current = new CapturedEmail();
                            writer.WriteLine("250 2.0.0 Reset");
                        }
                        else if (upper == "NOOP")
                        {
                            writer.WriteLine("250 2.0.0 OK");
                        }
                        else if (upper == "QUIT")
                        {
                            writer.WriteLine("221 2.0.0 Bye");
                            break;
                        }
                        else
                        {
                            writer.WriteLine("250 OK");
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        private static void ParseMime(CapturedEmail email)
        {
            string raw = email.RawData ?? "";
            int splitIdx = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            string headerBlock = splitIdx >= 0 ? raw.Substring(0, splitIdx) : raw;
            string bodyBlock = splitIdx >= 0 ? raw.Substring(splitIdx + 4) : "";

            string unfoldedHeaders = Regex.Replace(headerBlock, "\r\n[ \t]+", " ");
            string[] headerLines = unfoldedHeaders.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            string transferEncoding = "";
            string rawSubject = "";

            foreach (string h in headerLines)
            {
                int colon = h.IndexOf(':');
                if (colon <= 0) continue;
                string name = h.Substring(0, colon).Trim();
                string val = h.Substring(colon + 1).Trim();
                if (name.Equals("Subject", StringComparison.OrdinalIgnoreCase))
                {
                    rawSubject = val;
                }
                else if (name.Equals("Content-Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    transferEncoding = val.ToLowerInvariant();
                }
            }

            email.DecodedSubject = DecodeRfc2047(rawSubject);

            if (transferEncoding.Contains("base64"))
            {
                string cleanB64 = Regex.Replace(bodyBlock, "\\s+", "");
                byte[] bytes = Convert.FromBase64String(cleanB64);
                email.DecodedBody = Encoding.UTF8.GetString(bytes);
            }
            else if (transferEncoding.Contains("quoted-printable"))
            {
                email.DecodedBody = DecodeQuotedPrintable(bodyBlock);
            }
            else
            {
                email.DecodedBody = bodyBlock;
            }
        }

        private static string DecodeRfc2047(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            string collapsed = Regex.Replace(input, "\\?=\\s+=\\?", "?==?");
            return Regex.Replace(collapsed, "=\\?([^?]+)\\?([BbQq])\\?([^?]+)\\?=", delegate(Match m)
            {
                string charset = m.Groups[1].Value;
                string enc = m.Groups[2].Value.ToUpperInvariant();
                string payload = m.Groups[3].Value;
                Encoding textEnc = Encoding.UTF8;
                try { textEnc = Encoding.GetEncoding(charset); } catch { textEnc = Encoding.UTF8; }

                if (enc == "B")
                {
                    byte[] bytes = Convert.FromBase64String(payload);
                    return textEnc.GetString(bytes);
                }
                else
                {
                    string qp = payload.Replace('_', ' ');
                    return DecodeQuotedPrintable(qp, textEnc);
                }
            });
        }

        private static string DecodeQuotedPrintable(string input)
        {
            return DecodeQuotedPrintable(input, Encoding.UTF8);
        }

        private static string DecodeQuotedPrintable(string input, Encoding enc)
        {
            if (string.IsNullOrEmpty(input)) return "";
            string unwrapped = input.Replace("=\r\n", "").Replace("=\n", "");
            MemoryStream ms = new MemoryStream();
            for (int i = 0; i < unwrapped.Length; i++)
            {
                char c = unwrapped[i];
                if (c == '=' && i + 2 < unwrapped.Length)
                {
                    string hex = unwrapped.Substring(i + 1, 2);
                    byte b;
                    if (byte.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out b))
                    {
                        ms.WriteByte(b);
                        i += 2;
                        continue;
                    }
                }
                byte[] charBytes = enc.GetBytes(new char[] { c });
                ms.Write(charBytes, 0, charBytes.Length);
            }
            return enc.GetString(ms.ToArray());
        }

        public void Dispose()
        {
            _running = false;
            try { if (_listener != null) _listener.Stop(); } catch { }
        }
    }
}
'@
    $cpMock = New-Object System.CodeDom.Compiler.CompilerParameters
    $cpMock.GenerateInMemory = $true
    $cpMock.CompilerOptions = "/codepage:65001 /warnaserror"
    [void]$cpMock.ReferencedAssemblies.Add("System.dll")
    [void]$cpMock.ReferencedAssemblies.Add("System.Core.dll")
    Add-Type -TypeDefinition $mockSmtpCode -CompilerParameters $cpMock
}

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("badminton_chatbot_test_" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
$tempDataDir = Join-Path $tempRoot "data"

$server1 = $null
$server2 = $null
$mockSmtp = $null

try {
    # Ensure clean env overrides don't interfere with defaults
    $prevEnv = @{
        TEACHER_EMAIL = $env:TEACHER_EMAIL
        SMTP_HOST     = $env:SMTP_HOST
        SMTP_PORT     = $env:SMTP_PORT
        SMTP_USER     = $env:SMTP_USER
        SMTP_PASS     = $env:SMTP_PASS
        SMTP_SSL      = $env:SMTP_SSL
        SMTP_FROM     = $env:SMTP_FROM
        LLM_API_KEY   = $env:LLM_API_KEY
    }
    foreach ($k in $prevEnv.Keys) { Remove-Item -Path ("Env:" + $k) -ErrorAction SilentlyContinue }

    $storage1 = New-Object BadmintonChatbot.StorageService($tempDataDir)
    $chatbot1 = New-Object BadmintonChatbot.ChatbotEngine
    $server1 = New-Object BadmintonChatbot.HttpServer($storage1, $chatbot1, $publicDir, "giaovien10", 0, $true)
    $server1.Start()
    $baseUrl = "http://127.0.0.1:{0}" -f $server1.ListeningPort
    Write-Host ("  Started HttpServer #1 at {0} with temp dataDir {1}" -f $baseUrl, $tempDataDir) -ForegroundColor Gray

    # --------------------------------------------------------------------------
    # 2. HTTP Pages & Static Assets & Responsive Markup
    # --------------------------------------------------------------------------
    Write-Host "`n[2/11] Testing HTTP pages, static assets, responsive markup & path traversal..." -ForegroundColor Yellow

    $rIndex = Invoke-Http -Method "GET" -Url "$baseUrl/"
    Assert-Equal -Actual $rIndex.StatusCode -Expected 200 -Name "GET / returns 200"
    Assert-Contains -Haystack $rIndex.ContentType -Needle "utf-8" -Name "GET / Content-Type includes utf-8"
    Assert-Contains -Haystack $rIndex.Body -Needle '<meta name="viewport"' -Name "index.html has viewport meta tag"
    Assert-Contains -Haystack $rIndex.Body -Needle 'id="student-name"' -Name "index.html has #student-name"
    Assert-Contains -Haystack $rIndex.Body -Needle 'id="student-class"' -Name "index.html has #student-class"
    Assert-Contains -Haystack $rIndex.Body -Needle 'id="gate-error"' -Name "index.html has #gate-error"
    Assert-Contains -Haystack $rIndex.Body -Needle 'id="review-panel"' -Name "index.html has #review-panel"
    Assert-Contains -Haystack $rIndex.Body -Needle "Cầu lông" -Name "index.html contains UTF-8 Vietnamese content"

    $rTeacher = Invoke-Http -Method "GET" -Url "$baseUrl/teacher"
    Assert-Equal -Actual $rTeacher.StatusCode -Expected 200 -Name "GET /teacher returns 200"
    Assert-Contains -Haystack $rTeacher.Body -Needle '<meta name="viewport"' -Name "teacher.html has viewport meta tag"
    Assert-Contains -Haystack $rTeacher.Body -Needle 'id="tab-btn-questions"' -Name "teacher.html has Questions tab"
    Assert-Contains -Haystack $rTeacher.Body -Needle 'id="tab-btn-lessons"' -Name "teacher.html has Lessons tab"
    Assert-Contains -Haystack $rTeacher.Body -Needle 'id="tab-btn-settings"' -Name "teacher.html has Settings tab"

    $rCss = Invoke-Http -Method "GET" -Url "$baseUrl/styles.css"
    Assert-Equal -Actual $rCss.StatusCode -Expected 200 -Name "GET /styles.css returns 200"
    Assert-Contains -Haystack $rCss.Body -Needle "overflow-x: hidden" -Name "styles.css prevents horizontal overflow"
    Assert-Contains -Haystack $rCss.Body -Needle "@media (min-width: 640px)" -Name "styles.css has mobile-first 640px breakpoint"
    Assert-Contains -Haystack $rCss.Body -Needle "@media (min-width: 960px)" -Name "styles.css has 960px desktop breakpoint"

    $rAppJs = Invoke-Http -Method "GET" -Url "$baseUrl/app.js"
    Assert-Equal -Actual $rAppJs.StatusCode -Expected 200 -Name "GET /app.js returns 200"
    Assert-Contains -Haystack $rAppJs.Body -Needle "student-name" -Name "app.js references student-name gate"
    Assert-Contains -Haystack $rAppJs.Body -Needle "student-class" -Name "app.js references student-class gate"
    Assert-Contains -Haystack $rAppJs.Body -Needle "gate-error" -Name "app.js references gate-error"
    Assert-Contains -Haystack $rAppJs.Body -Needle "review-panel" -Name "app.js references review-panel"

    $rTeacherJs = Invoke-Http -Method "GET" -Url "$baseUrl/teacher.js"
    Assert-Equal -Actual $rTeacherJs.StatusCode -Expected 200 -Name "GET /teacher.js returns 200"
    Assert-Contains -Haystack $rTeacherJs.Body -Needle "tab-btn-questions" -Name "teacher.js manages teacher tabs"
    Assert-Contains -Haystack $rTeacherJs.Body -Needle "tab-btn-lessons" -Name "teacher.js manages lessons tab"
    Assert-Contains -Haystack $rTeacherJs.Body -Needle "tab-btn-settings" -Name "teacher.js manages settings tab"

    $rHealth = Invoke-Http -Method "GET" -Url "$baseUrl/api/health"
    Assert-Equal -Actual $rHealth.StatusCode -Expected 200 -Name "GET /api/health returns 200"
    Assert-Equal -Actual $rHealth.Json.status -Expected "ok" -Name "GET /api/health status == ok"
    Assert-Equal -Actual $rHealth.Json.activeLessonId -Expected "badminton-10-backhand-serve" -Name "Default active lesson is badminton-10-backhand-serve"

    $rLessons = Invoke-Http -Method "GET" -Url "$baseUrl/api/lessons"
    Assert-Equal -Actual $rLessons.StatusCode -Expected 200 -Name "GET /api/lessons returns 200"
    Assert-True -Condition ($rLessons.Json.lessons.Count -ge 1) -Name "GET /api/lessons returns default lesson"

    $rFavicon = Invoke-Http -Method "GET" -Url "$baseUrl/favicon.ico"
    Assert-Equal -Actual $rFavicon.StatusCode -Expected 204 -Name "GET /favicon.ico returns 204"

    $rTraversal = Invoke-RawHttpGet -HostName "127.0.0.1" -Port $server1.ListeningPort -RawPath "/../src/Models.cs"
    Assert-True -Condition ($rTraversal.StatusCode -eq 403 -or $rTraversal.StatusCode -eq 404) -Name "Path traversal GET /../src/Models.cs returns 403 or 404" -Detail ("Got {0}" -f $rTraversal.StatusCode)

    # --------------------------------------------------------------------------
    # 3. Student Gate Validation (HTTP)
    # --------------------------------------------------------------------------
    Write-Host "`n[3/11] Testing Student Gate validation & malformed JSON handling..." -ForegroundColor Yellow

    $gateCases = @(
        @{ Name = "Missing studentName"; Payload = '{"studentName":"","studentClass":"10A1","question":"Hỏi về giao cầu"}' },
        @{ Name = "Whitespace studentClass"; Payload = '{"studentName":"Nguyễn An","studentClass":"   ","question":"Hỏi về giao cầu"}' },
        @{ Name = "Blank question"; Payload = '{"studentName":"Nguyễn An","studentClass":"10A1","question":""}' }
    )
    foreach ($gc in $gateCases) {
        $res = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body $gc.Payload
        Assert-Equal -Actual $res.StatusCode -Expected 400 -Name ("POST /api/chat rejects: {0}" -f $gc.Name)
    }

    $rBadJson = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body "{broken json"
    Assert-Equal -Actual $rBadJson.StatusCode -Expected 400 -Name "Malformed JSON returns 400 (not 500)"

    # --------------------------------------------------------------------------
    # 4. All 12 Sample Questions (Exact + Paraphrased + Diacritic-Stripped)
    # --------------------------------------------------------------------------
    Write-Host "`n[4/11] Testing all 12 sample questions (exact + paraphrased + unaccented)..." -ForegroundColor Yellow

    $faqTests = @(
        @{
            Id = "Q1"
            Exact = "Tại sao giao cầu thuận tay đứng chân trái trước, còn giao cầu trái tay lại đứng chân phải trước?"
            Paraphrase = "Vì sao người thuận tay phải khi giao trái tay phải đặt chân phải lên trước thay vì chân trái?"
            Unaccented = "Tai sao giao cau thuan tay dung chan trai truoc con giao cau trai tay dung chan phai truoc"
            Expected = @("chân phải", "bắt lưới")
        },
        @{
            Id = "Q2"
            Exact = "Em thuận tay trái thì phải đứng chân nào và cầm vợt ra sao?"
            Paraphrase = "Nếu em cầm vợt bằng tay trái thì tư thế chân và cách cầm vợt giao cầu trái tay như thế nào?"
            Unaccented = "Em thuan tay trai thi dung chan nao va cam vot ra sao"
            Expected = @("đối xứng", "chân trái")
        },
        @{
            Id = "Q3"
            Exact = "Có phải thả cho cầu rơi tự do một đoạn rồi mới đánh không, hay vừa mở tay là đánh luôn?"
            Paraphrase = "Khi giao cầu trái tay có tung hay thả cầu rơi xuống một đoạn rồi mới đánh hay mở tay là đẩy ngay?"
            Unaccented = "Co phai tha cho cau roi tu do roi moi danh khong hay vua mo tay la danh luon"
            Expected = @("mở nhẹ", "thả cầu")
        },
        @{
            Id = "Q4"
            Exact = "Cầm sát cuối cán vợt giống khi đập cầu có được không?"
            Paraphrase = "Em cầm vợt sát tận cuối cán khi giao cầu trái tay như lúc đập cầu có ổn không?"
            Unaccented = "Cam sat cuoi can vot giong khi dap cau co duoc khong"
            Expected = @("cao hơn", "cổ cán vợt")
        },
        @{
            Id = "Q5"
            Exact = "Em hay đánh trúng vào ngón tay cầm cầu hoặc cầu bay lệch sang một bên, vì sao?"
            Paraphrase = "Tại sao lúc giao trái tay em hay đánh vào tay cầm cầu hoặc cầu đi lệch hướng?"
            Unaccented = "Em hay danh trung ngon tay cam cau hoac cau bay lech sang mot ben vi sao"
            Expected = @("1–2 cánh lông", "đẩy thẳng")
        },
        @{
            Id = "Q6"
            Exact = "Sách giáo khoa ghi không cao quá thắt lưng, nhưng trên truyền hình VĐV giao gần ngang ngực, vậy theo quy định nào?"
            Paraphrase = "Luật giao cầu tính mốc 1,15 m hay ngang thắt lưng vì em thấy VĐV trên tivi giao gần ngang ngực?"
            Unaccented = "Sach giao khoa ghi khong cao qua that lung nhung VDV giao gan ngang nguc thi theo quy dinh nao"
            Expected = @("1,15 m", "thắt lưng")
        },
        @{
            Id = "Q7"
            Exact = "Chân sau kiễng gót như sách giáo khoa hướng dẫn có bị tính là lỗi nhấc chân không?"
            Paraphrase = "Khi giao cầu trái tay em kiễng gót chân sau lên thì có bị trọng tài bắt lỗi nhấc chân không?"
            Unaccented = "Chan sau kieng got nhu sach giao khoa huong dan co bi tinh loi nhac chan khong"
            Expected = @("kiễng gót", "mũi bàn chân")
        },
        @{
            Id = "Q8"
            Exact = "Giao cầu chạm mép trên lưới rồi vẫn rơi vào đúng ô giao cầu đối phương thì có phải giao lại (Let) không?"
            Paraphrase = "Nếu quả giao cầu khẽ chạm mép lưới rồi vẫn sang rơi đúng ô đối diện thì có tính let để giao lại không?"
            Unaccented = "Giao cau cham mep tren luoi roi van roi vao dung o giao cau co phai giao lai let khong"
            Expected = @("Không giao lại", "tiếp tục")
        },
        @{
            Id = "Q9"
            Exact = "Nếu đang giao mà lỡ đánh trượt hoàn toàn không chạm cầu thì có được giao lại không?"
            Paraphrase = "Khi vung vợt giao cầu mà em đánh hụt không trúng quả cầu thì có được thực hiện lại không?"
            Unaccented = "Neu dang giao ma lo danh truot hoan toan khong cham cau co duoc giao lai khong"
            Expected = @("đánh hụt", "mất điểm")
        },
        @{
            Id = "Q10"
            Exact = "Đang giữ tư thế giao cầu trái tay nhưng bất ngờ búng cổ tay hất bổng cầu ra cuối sân có phạm luật không?"
            Paraphrase = "Từ tư thế giao thấp trái tay em bất ngờ flick búng cổ tay đẩy cầu bổng sâu cuối sân có hợp lệ không?"
            Unaccented = "Dang giu tu the giao cau trai tay nhung bat ngo bung co tay hat bong ra cuoi san co pham luat khong"
            Expected = @("Hợp lệ", "flick", "búng cổ tay")
        },
        @{
            Id = "Q11"
            Exact = "Đánh đơn có được dùng giao cầu trái tay không, hay bắt buộc phải giao thuận tay cao sâu?"
            Paraphrase = "Trong thi đấu đánh đơn em sử dụng giao cầu thấp trái tay thay cho giao thuận tay cao sâu có được phép không?"
            Unaccented = "Danh don co duoc dung giao cau trai tay khong hay bat buoc giao thuan tay cao sau"
            Expected = @("đánh đơn", "không bắt buộc")
        },
        @{
            Id = "Q12"
            Exact = "Vì sao em giao cầu trái tay rất hay bị đối thủ lao lên vồ hoặc đập ngay trên lưới?"
            Paraphrase = "Tại sao quả giao trái tay của em thường bị đối phương bắt lưới vồ đập ngay?"
            Unaccented = "Vi sao em giao cau trai tay hay bi doi thu lao len vo hoac dap ngay tren luoi"
            Expected = @("chữ T", "sát mép lưới")
        }
    )

    foreach ($ft in $faqTests) {
        $variants = @(
            @{ Kind = "Exact"; Q = $ft.Exact },
            @{ Kind = "Paraphrase"; Q = $ft.Paraphrase },
            @{ Kind = "Unaccented"; Q = $ft.Unaccented }
        )
        foreach ($v in $variants) {
            $bodyObj = @{
                studentName  = "Nguyễn Minh Anh"
                studentClass = "10A1"
                question     = $v.Q
            } | ConvertTo-Json -Compress
            $resp = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body $bodyObj
            Assert-Equal -Actual $resp.StatusCode -Expected 200 -Name ("{0} ({1}) HTTP 200" -f $ft.Id, $v.Kind)
            $src = if ($null -ne $resp.Json) { $resp.Json.sourceType } else { "" }
            Assert-True -Condition ($src -eq "lesson_faq" -or $src -eq "lesson_content") -Name ("{0} ({1}) grounded in lesson ({2})" -f $ft.Id, $v.Kind, $src)
            $ans = if ($null -ne $resp.Json) { $resp.Json.answer } else { "" }
            Assert-ContainsAny -Haystack $ans -Needles $ft.Expected -Name ("{0} ({1}) contains key facts" -f $ft.Id, $v.Kind)
        }
    }

    # --------------------------------------------------------------------------
    # 5. General Badminton Fallback (general_badminton)
    # --------------------------------------------------------------------------
    Write-Host "`n[5/11] Testing general badminton fallback..." -ForegroundColor Yellow

    $genQuestions = @(
        @{ Q = "Cách tính điểm 21 điểm trong cầu lông như thế nào?"; Expected = @("21", "điểm") },
        @{ Q = "Kĩ thuật đập cầu (smash) thực hiện ra sao?"; Expected = @("đập cầu", "smash") }
    )
    foreach ($gq in $genQuestions) {
        $payload = (@{ studentName = "Trần Gia Bảo"; studentClass = "10A2"; question = $gq.Q } | ConvertTo-Json -Compress)
        $rGen = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body $payload
        Assert-Equal -Actual $rGen.StatusCode -Expected 200 -Name ("General question HTTP 200: {0}" -f $gq.Q)
        Assert-Equal -Actual $rGen.Json.sourceType -Expected "general_badminton" -Name ("sourceType == general_badminton: {0}" -f $gq.Q)
        Assert-ContainsAny -Haystack $rGen.Json.answer -Needles $gq.Expected -Name ("Answer relevant for: {0}" -f $gq.Q)
    }

    # --------------------------------------------------------------------------
    # 6. Teacher Authentication & Isolation
    # --------------------------------------------------------------------------
    Write-Host "`n[6/11] Testing teacher authentication, isolation, and settings masking..." -ForegroundColor Yellow

    $unauthRoutes = @(
        @{ Method = "GET"; Path = "/api/teacher/questions"; Body = $null },
        @{ Method = "POST"; Path = "/api/teacher/lessons"; Body = '{"title":"Test"}' },
        @{ Method = "GET"; Path = "/api/teacher/settings"; Body = $null },
        @{ Method = "PUT"; Path = "/api/teacher/settings"; Body = '{"teacherEmail":"hn4956804@gmail.com"}' }
    )
    foreach ($ur in $unauthRoutes) {
        $rUnauth = Invoke-Http -Method $ur.Method -Url ($baseUrl + $ur.Path) -Body $ur.Body
        Assert-Equal -Actual $rUnauth.StatusCode -Expected 401 -Name ("Unauthenticated {0} {1} returns 401" -f $ur.Method, $ur.Path)
    }

    $rBadLogin = Invoke-Http -Method "POST" -Url "$baseUrl/api/teacher/login" -Body '{"passcode":"wrongpass"}'
    Assert-Equal -Actual $rBadLogin.StatusCode -Expected 401 -Name "Bad passcode returns 401"

    $rLogin = Invoke-Http -Method "POST" -Url "$baseUrl/api/teacher/login" -Body '{"passcode":"giaovien10"}'
    Assert-Equal -Actual $rLogin.StatusCode -Expected 200 -Name "Valid passcode giaovien10 returns 200"
    $token = $rLogin.Json.token
    Assert-True -Condition (-not [string]::IsNullOrWhiteSpace($token)) -Name "Login returns non-empty token"
    $hasSessionCookie = ($rLogin.SetCookies -join "; ") -match "teacher_session="
    Assert-True -Condition $hasSessionCookie -Name "Login sets teacher_session cookie"

    $authHeaders = @{ Authorization = "Bearer $token" }

    $rSettings = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/settings" -Headers $authHeaders
    Assert-Equal -Actual $rSettings.StatusCode -Expected 200 -Name "GET /api/teacher/settings returns 200"
    Assert-Equal -Actual $rSettings.Json.teacherEmail -Expected "hn4956804@gmail.com" -Name "Default teacherEmail is hn4956804@gmail.com"
    Assert-True -Condition ($null -eq $rSettings.Json.PSObject.Properties["smtpPass"]) -Name "GET /api/teacher/settings masks smtpPass"
    Assert-True -Condition ($null -eq $rSettings.Json.PSObject.Properties["llmApiKey"]) -Name "GET /api/teacher/settings masks llmApiKey"
    Assert-True -Condition ($null -ne $rSettings.Json.PSObject.Properties["hasSmtpPass"]) -Name "GET /api/teacher/settings exposes hasSmtpPass"
    Assert-True -Condition ($null -ne $rSettings.Json.PSObject.Properties["hasLlmApiKey"]) -Name "GET /api/teacher/settings exposes hasLlmApiKey"

    # --------------------------------------------------------------------------
    # 7. Persistence Across Server Restart
    # --------------------------------------------------------------------------
    Write-Host "`n[7/11] Testing persistence across server restart on same dataDir..." -ForegroundColor Yellow

    $rQuestions1 = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions" -Headers $authHeaders
    Assert-Equal -Actual $rQuestions1.StatusCode -Expected 200 -Name "GET /api/teacher/questions returns 200"
    $countBeforeRestart = $rQuestions1.Json.questions.Count
    Assert-True -Condition ($countBeforeRestart -ge 38) -Name ("Logged questions >= 38 (got {0})" -f $countBeforeRestart)
    $firstQ = $rQuestions1.Json.questions[0]
    Assert-True -Condition (-not [string]::IsNullOrWhiteSpace($firstQ.studentName) -and -not [string]::IsNullOrWhiteSpace($firstQ.studentClass) -and -not [string]::IsNullOrWhiteSpace($firstQ.createdAt) -and -not [string]::IsNullOrWhiteSpace($firstQ.question) -and -not [string]::IsNullOrWhiteSpace($firstQ.emailStatus)) -Name "Logged question includes studentName, studentClass, createdAt, question, emailStatus"

    # Stop server1 and start brand new StorageService + HttpServer #2 on same tempDataDir
    $server1.Stop()
    $server1.Dispose()
    $server1 = $null

    $storage2 = New-Object BadmintonChatbot.StorageService($tempDataDir)
    $chatbot2 = New-Object BadmintonChatbot.ChatbotEngine
    $server2 = New-Object BadmintonChatbot.HttpServer($storage2, $chatbot2, $publicDir, "giaovien10", 0, $true)
    $server2.Start()
    $baseUrl = "http://127.0.0.1:{0}" -f $server2.ListeningPort
    Write-Host ("  Restarted HttpServer #2 at {0} on same dataDir" -f $baseUrl) -ForegroundColor Gray

    $rLogin2 = Invoke-Http -Method "POST" -Url "$baseUrl/api/teacher/login" -Body '{"passcode":"giaovien10"}'
    Assert-Equal -Actual $rLogin2.StatusCode -Expected 200 -Name "Teacher login succeeds after restart"
    $authHeaders = @{ Authorization = "Bearer $($rLogin2.Json.token)" }

    $rQuestions2 = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions" -Headers $authHeaders
    Assert-Equal -Actual $rQuestions2.StatusCode -Expected 200 -Name "GET /api/teacher/questions succeeds after restart"
    Assert-Equal -Actual $rQuestions2.Json.questions.Count -Expected $countBeforeRestart -Name "Question log count preserved across restart"

    # --------------------------------------------------------------------------
    # 8. Dynamic Lesson Create / Update / Activate
    # --------------------------------------------------------------------------
    Write-Host "`n[8/11] Testing dynamic lesson create, activate, update & chat grounding..." -ForegroundColor Yellow

    $newLessonPayload = @{
        title = "Kĩ thuật đập cầu (Smash) lớp 10"
        subject = "Giáo dục thể chất 10 — Cầu lông nâng cao"
        summary = "Bài học hướng dẫn kĩ thuật đập cầu thuận tay tạo tốc độ cầu đi nhanh và cắm xuống sân đối phương."
        isActive = $true
        sections = @(
            @{
                code = "1.1"
                title = "Tư thế và điểm tiếp xúc khi đập cầu"
                content = "Khi đập cầu thuận tay, người chơi xoay vai nghiêng thân, vươn tay đánh cầu ở điểm cao nhất phía trước trán và gập mạnh cổ tay hướng cầu cắm xuống sân."
                keyPoints = @(
                    "Điểm tiếp xúc cầu ở phía trước trán, tầm tay vươn cao nhất.",
                    "Gập mạnh cổ tay kết hợp xoay cẳng tay khi tiếp xúc đế cầu."
                )
            }
        )
        faqs = @(
            @{
                category = "Kĩ thuật đập cầu"
                question = "Khi đập cầu nên tiếp xúc cầu ở vị trí nào?"
                answer = "Trong bài học đập cầu lớp 10, điểm tiếp xúc cầu lý tưởng nằm ở phía trước trán trên cao nhất để tạo góc cắm dốc xuống sân đối phương."
                keywords = @("đập cầu", "smash", "điểm tiếp xúc", "trước trán")
            }
        )
    } | ConvertTo-Json -Depth 6

    $rCreateLesson = Invoke-Http -Method "POST" -Url "$baseUrl/api/teacher/lessons" -Body $newLessonPayload -Headers $authHeaders
    Assert-Equal -Actual $rCreateLesson.StatusCode -Expected 201 -Name "POST /api/teacher/lessons creates new lesson (201)"
    $newLessonId = $rCreateLesson.Json.lesson.id
    Assert-True -Condition (-not [string]::IsNullOrWhiteSpace($newLessonId)) -Name "Created lesson has slug id"

    $rLessonsAfterCreate = Invoke-Http -Method "GET" -Url "$baseUrl/api/lessons"
    Assert-Equal -Actual $rLessonsAfterCreate.Json.activeLessonId -Expected $newLessonId -Name "GET /api/lessons reflects new activeLessonId"

    $rChatSmash = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Lê Hoàng","studentClass":"10A3","question":"Khi đập cầu smash nên tiếp xúc cầu ở vị trí nào?"}'
    Assert-Equal -Actual $rChatSmash.StatusCode -Expected 200 -Name "POST /api/chat on new smash lesson returns 200"
    Assert-True -Condition ($rChatSmash.Json.sourceType -eq "lesson_faq" -or $rChatSmash.Json.sourceType -eq "lesson_content") -Name ("Active smash lesson outranks general_badminton (got {0})" -f $rChatSmash.Json.sourceType)
    Assert-Contains -Haystack $rChatSmash.Json.answer -Needle "trước trán" -Name "Chat answer reflects newly created lesson content"

    # Update the created lesson and verify edited details propagate immediately
    $updatedPayload = @{
        title = "Kĩ thuật đập cầu (Smash) lớp 10 — Bản cập nhật"
        subject = "Giáo dục thể chất 10 — Cầu lông nâng cao"
        summary = "Cập nhật: nhấn mạnh góc gập cổ tay 15 độ và bước bật nhảy thu trọng tâm."
        sections = @(
            @{
                code = "1.1"
                title = "Tư thế và điểm tiếp xúc khi đập cầu"
                content = "Điểm tiếp xúc cầu ở phía trước trán tầm cao nhất, kết hợp góc gập cổ tay 15 độ và động tác bật nhảy thu về phòng thủ nhanh."
                keyPoints = @(
                    "Góc gập cổ tay 15 độ giúp cầu cắm dốc hơn.",
                    "Thu vợt về ngang ngực ngay sau khi chạm đất."
                )
            }
        )
        faqs = @(
            @{
                category = "Kĩ thuật đập cầu"
                question = "Khi đập cầu nên tiếp xúc cầu ở vị trí nào?"
                answer = "Theo bản cập nhật bài đập cầu lớp 10: tiếp xúc cầu phía trước trán tầm cao nhất và giữ góc gập cổ tay 15 độ."
                keywords = @("đập cầu", "smash", "15 độ", "điểm tiếp xúc")
            }
        )
    } | ConvertTo-Json -Depth 6

    $rUpdateLesson = Invoke-Http -Method "PUT" -Url "$baseUrl/api/teacher/lessons/$newLessonId" -Body $updatedPayload -Headers $authHeaders
    Assert-Equal -Actual $rUpdateLesson.StatusCode -Expected 200 -Name "PUT /api/teacher/lessons/{id} updates lesson (200)"
    Assert-Equal -Actual $rUpdateLesson.Json.lesson.isActive -Expected $true -Name "Updating active lesson preserves isActive = true"

    $rLessonsAfterUpdate = Invoke-Http -Method "GET" -Url "$baseUrl/api/lessons/$newLessonId"
    Assert-Equal -Actual $rLessonsAfterUpdate.StatusCode -Expected 200 -Name "GET /api/lessons/{id} returns updated lesson for Review tab"
    Assert-Contains -Haystack $rLessonsAfterUpdate.Json.lesson.summary -Needle "15 độ" -Name "Review lesson payload reflects updated summary"

    $rChatUpdated = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Lê Hoàng","studentClass":"10A3","question":"Khi đập cầu nên tiếp xúc cầu ở vị trí nào?"}'
    Assert-Contains -Haystack $rChatUpdated.Json.answer -Needle "15 độ" -Name "Chat immediately reflects updated lesson detail (15 độ)"

    # Switch back to default lesson
    $rActivateDefault = Invoke-Http -Method "POST" -Url "$baseUrl/api/teacher/lessons/badminton-10-backhand-serve/activate" -Body "{}" -Headers $authHeaders
    Assert-Equal -Actual $rActivateDefault.StatusCode -Expected 200 -Name "Switch active lesson back to default returns 200"
    Assert-Equal -Actual $rActivateDefault.Json.activeLessonId -Expected "badminton-10-backhand-serve" -Name "Default lesson is active again"

    # --------------------------------------------------------------------------
    # 9. Email Delivery & Resilience (unconfigured / mock SMTP / unreachable)
    # --------------------------------------------------------------------------
    Write-Host "`n[9/11] Testing Email delivery (not_configured, mock SMTP sent, unreachable failed)..." -ForegroundColor Yellow

    # 9a. Unconfigured SMTP
    $rChatNoSmtp = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Phạm Thảo","studentClass":"10A4","question":"Giao cầu trái tay đứng cách vạch bao nhiêu mét?"}'
    Assert-Equal -Actual $rChatNoSmtp.StatusCode -Expected 200 -Name "Unconfigured SMTP: POST /api/chat returns 200"
    Assert-Equal -Actual $rChatNoSmtp.Json.emailStatus -Expected "not_configured" -Name "Unconfigured SMTP: emailStatus == not_configured"

    # 9b. Local Mock SMTP Server (smtpSsl = false)
    $mockSmtp = New-Object TestHarness.MockSmtpServer
    $mockSmtp.Start()
    $mockPort = $mockSmtp.Port

    $smtpSettingsBody = (@{
        teacherEmail = "hn4956804@gmail.com"
        smtpHost     = "127.0.0.1"
        smtpPort     = $mockPort
        smtpUser     = ""
        smtpPass     = ""
        smtpSsl      = $false
        smtpFrom     = "chatbot@school.local"
    } | ConvertTo-Json -Compress)
    $rPutSmtp = Invoke-Http -Method "PUT" -Url "$baseUrl/api/teacher/settings" -Body $smtpSettingsBody -Headers $authHeaders
    Assert-Equal -Actual $rPutSmtp.StatusCode -Expected 200 -Name "Configure mock SMTP settings returns 200"

    $rChatMockSmtp = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Đỗ Quỳnh Nhi","studentClass":"10A5","question":"Tại sao cần cầm vợt cao hơn gần cổ cán vợt?"}'
    Assert-Equal -Actual $rChatMockSmtp.StatusCode -Expected 200 -Name "Mock SMTP: POST /api/chat returns 200"
    Assert-Equal -Actual $rChatMockSmtp.Json.emailStatus -Expected "sent" -Name "Mock SMTP: emailStatus == sent"

    $emails = $mockSmtp.GetEmails()
    Assert-Equal -Actual $emails.Length -Expected 1 -Name "Mock SMTP captured 1 student notification email"
    if ($emails.Length -ge 1) {
        $captured = $emails[0]
        $rcpts = $captured.RcptTo -join ", "
        Assert-Contains -Haystack $rcpts -Needle "hn4956804@gmail.com" -Name "Mock SMTP captured RCPT TO:<hn4956804@gmail.com>"
        Assert-Contains -Haystack $captured.DecodedSubject -Needle "Đỗ Quỳnh Nhi" -Name "Decoded email Subject contains student name"
        Assert-Contains -Haystack $captured.DecodedBody -Needle "Đỗ Quỳnh Nhi" -Name "Decoded UTF-8 email Body contains student name"
        Assert-Contains -Haystack $captured.DecodedBody -Needle "10A5" -Name "Decoded UTF-8 email Body contains student class"
        Assert-Contains -Haystack $captured.DecodedBody -Needle "cổ cán vợt" -Name "Decoded UTF-8 email Body contains student question"
    }

    $rTestEmail = Invoke-Http -Method "POST" -Url "$baseUrl/api/teacher/test-email" -Body "{}" -Headers $authHeaders
    Assert-Equal -Actual $rTestEmail.StatusCode -Expected 200 -Name "POST /api/teacher/test-email returns 200"
    Assert-Equal -Actual $rTestEmail.Json.emailStatus -Expected "sent" -Name "Test email status == sent"
    Assert-Equal -Actual $mockSmtp.EmailCount -Expected 2 -Name "Mock SMTP captured test email as well"

    # 9c. Unreachable SMTP (closed ephemeral port)
    $closedPort = Get-EphemeralClosedPort
    $badSmtpBody = (@{
        teacherEmail = "hn4956804@gmail.com"
        smtpHost     = "127.0.0.1"
        smtpPort     = $closedPort
        smtpUser     = ""
        smtpPass     = ""
        smtpSsl      = $false
        smtpFrom     = "chatbot@school.local"
    } | ConvertTo-Json -Compress)
    $rPutBadSmtp = Invoke-Http -Method "PUT" -Url "$baseUrl/api/teacher/settings" -Body $badSmtpBody -Headers $authHeaders
    Assert-Equal -Actual $rPutBadSmtp.StatusCode -Expected 200 -Name "Update settings to unreachable SMTP port returns 200"

    $rChatFailSmtp = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Vũ Đức Mạnh","studentClass":"10A6","question":"Chân sau kiễng gót có phạm lỗi không?"}'
    Assert-Equal -Actual $rChatFailSmtp.StatusCode -Expected 200 -Name "Unreachable SMTP: POST /api/chat STILL returns 200"
    Assert-Equal -Actual $rChatFailSmtp.Json.emailStatus -Expected "failed" -Name "Unreachable SMTP: emailStatus == failed"

    $rLogCheck = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions?search=V%C5%A9+%C4%90%E1%BB%A9c+M%E1%BA%A1nh" -Headers $authHeaders
    Assert-Equal -Actual $rLogCheck.StatusCode -Expected 200 -Name "Teacher log query after SMTP failure returns 200"
    Assert-True -Condition ($rLogCheck.Json.questions.Count -ge 1) -Name "Question persisted in teacher log despite SMTP failure"

    # Reset SMTP back to empty so concurrent test is fast
    $resetSmtpBody = (@{
        teacherEmail = "hn4956804@gmail.com"
        smtpHost     = ""
        smtpPort     = 587
        smtpSsl      = $true
    } | ConvertTo-Json -Compress)
    [void](Invoke-Http -Method "PUT" -Url "$baseUrl/api/teacher/settings" -Body $resetSmtpBody -Headers $authHeaders)

    # --------------------------------------------------------------------------
    # 10. Concurrent Student Requests (6 parallel threads, no Start-Job)
    # --------------------------------------------------------------------------
    Write-Host "`n[10/11] Testing 6 concurrent POST /api/chat requests in parallel threads..." -ForegroundColor Yellow

    if (-not ([System.Management.Automation.PSTypeName]"TestHarness.ConcurrentChatRunner").Type) {
        $runnerCode = @'
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace TestHarness
{
    public class ConcurrentResult
    {
        public int Index;
        public int StatusCode;
        public string Body;
        public string Error;
    }

    public static class ConcurrentChatRunner
    {
        public static ConcurrentResult[] RunBatch(string url, string[] payloads)
        {
            ConcurrentResult[] results = new ConcurrentResult[payloads.Length];
            Thread[] threads = new Thread[payloads.Length];
            for (int i = 0; i < payloads.Length; i++)
            {
                finalIndex(i, url, payloads, results, threads);
            }
            for (int i = 0; i < threads.Length; i++)
            {
                threads[i].Join(20000);
            }
            return results;
        }

        private static void finalIndex(int idx, string url, string[] payloads, ConcurrentResult[] results, Thread[] threads)
        {
            Thread t = new Thread(delegate()
            {
                ConcurrentResult cr = new ConcurrentResult();
                cr.Index = idx;
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "POST";
                    req.Timeout = 15000;
                    req.ContentType = "application/json; charset=utf-8";
                    byte[] bytes = Encoding.UTF8.GetBytes(payloads[idx]);
                    req.ContentLength = bytes.Length;
                    using (Stream s = req.GetRequestStream())
                    {
                        s.Write(bytes, 0, bytes.Length);
                    }
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        cr.StatusCode = (int)resp.StatusCode;
                        cr.Body = sr.ReadToEnd();
                    }
                }
                catch (WebException wex)
                {
                    cr.Error = wex.Message;
                    if (wex.Response != null)
                    {
                        cr.StatusCode = (int)((HttpWebResponse)wex.Response).StatusCode;
                    }
                }
                catch (Exception ex)
                {
                    cr.Error = ex.Message;
                }
                results[idx] = cr;
            });
            t.IsBackground = true;
            threads[idx] = t;
            t.Start();
        }
    }
}
'@
        $cpRunner = New-Object System.CodeDom.Compiler.CompilerParameters
        $cpRunner.GenerateInMemory = $true
        $cpRunner.CompilerOptions = "/codepage:65001 /warnaserror"
        [void]$cpRunner.ReferencedAssemblies.Add("System.dll")
        Add-Type -TypeDefinition $runnerCode -CompilerParameters $cpRunner
    }

    $rBeforeConc = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions" -Headers $authHeaders
    $countBeforeConc = $rBeforeConc.Json.questions.Count

    $concurrentTag = "ConcBatch_" + [Guid]::NewGuid().ToString("N").Substring(0, 8)
    $payloads = @()
    for ($i = 1; $i -le 6; $i++) {
        $payloads += (@{
            studentName  = "HS Song Song $i"
            studentClass = "10A9"
            question     = "$concurrentTag Câu hỏi số $i về chiều cao 1,15 m khi giao cầu trái tay"
        } | ConvertTo-Json -Compress)
    }

    $concResults = [TestHarness.ConcurrentChatRunner]::RunBatch("$baseUrl/api/chat", $payloads)
    foreach ($cr in $concResults) {
        Assert-Equal -Actual $cr.StatusCode -Expected 200 -Name ("Concurrent request #{0} returned 200" -f ($cr.Index + 1))
    }

    $rAfterConc = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions" -Headers $authHeaders
    Assert-Equal -Actual $rAfterConc.StatusCode -Expected 200 -Name "GET /api/teacher/questions valid JSON after concurrent requests"
    Assert-Equal -Actual $rAfterConc.Json.questions.Count -Expected ($countBeforeConc + 6) -Name "All 6 concurrent requests persisted cleanly without corruption"

    $rConcSearch = Invoke-Http -Method "GET" -Url ("$baseUrl/api/teacher/questions?search=" + [Uri]::EscapeDataString($concurrentTag)) -Headers $authHeaders
    Assert-Equal -Actual $rConcSearch.Json.questions.Count -Expected 6 -Name "Search finds all 6 concurrent questions intact"

    # --------------------------------------------------------------------------
    # 11. Gate 2 Bug Regressions (Teacher Filter/Delete & QA Routing)
    # --------------------------------------------------------------------------
    Write-Host "`n[11/11] Testing Gate 2 bug regressions (teacher filter/delete & QA routing)..." -ForegroundColor Yellow

    # 11a. teacher.js populateLessonFilter sets empty value on "Tất cả bài học" option
    $rTeacherJsReg = Invoke-Http -Method "GET" -Url "$baseUrl/teacher.js"
    $popMatch = [regex]::Match($rTeacherJsReg.Body, 'function\s+populateLessonFilter\s*\(\)\s*\{[\s\S]*?\n  \}')
    Assert-True -Condition $popMatch.Success -Name "teacher.js defines populateLessonFilter()"
    if ($popMatch.Success) {
        $popBody = $popMatch.Value
        Assert-True -Condition ($popBody -match 'Tất cả bài học' -and $popBody -match '\.value\s*=\s*""') -Name 'populateLessonFilter() explicitly sets value = "" on "Tất cả bài học" option'
    }

    # 11b. Empty ?lessonId= returns all questions; ?lessonId=<id> filters; DELETE question & lesson
    $rAllQuestions = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions" -Headers $authHeaders
    $rEmptyLessonFilter = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions?lessonId=" -Headers $authHeaders
    Assert-Equal -Actual $rEmptyLessonFilter.StatusCode -Expected 200 -Name "GET /api/teacher/questions?lessonId= returns 200"
    Assert-Equal -Actual $rEmptyLessonFilter.Json.questions.Count -Expected $rAllQuestions.Json.questions.Count -Name "GET /api/teacher/questions?lessonId= returns all logged questions"

    $rFilteredByNewLesson = Invoke-Http -Method "GET" -Url ("$baseUrl/api/teacher/questions?lessonId=" + [Uri]::EscapeDataString($newLessonId)) -Headers $authHeaders
    Assert-Equal -Actual $rFilteredByNewLesson.StatusCode -Expected 200 -Name "GET /api/teacher/questions?lessonId=<id> returns 200"
    Assert-True -Condition ($rFilteredByNewLesson.Json.questions.Count -ge 2 -and $rFilteredByNewLesson.Json.questions.Count -lt $rAllQuestions.Json.questions.Count) -Name "Filtered ?lessonId=<id> returns subset for that lesson"
    $allMatchFilter = $true
    foreach ($fq in $rFilteredByNewLesson.Json.questions) {
        if ($fq.lessonId -ne $newLessonId) { $allMatchFilter = $false; break }
    }
    Assert-True -Condition $allMatchFilter -Name "Every question returned by ?lessonId=<id> belongs to that lessonId"

    # DELETE /api/teacher/questions/{id}
    $qToDeleteId = $rAllQuestions.Json.questions[0].id
    $rDelQuestion = Invoke-Http -Method "DELETE" -Url "$baseUrl/api/teacher/questions/$qToDeleteId" -Headers $authHeaders
    Assert-Equal -Actual $rDelQuestion.StatusCode -Expected 200 -Name "DELETE /api/teacher/questions/{id} returns 200"
    $rAfterDelQ = Invoke-Http -Method "GET" -Url "$baseUrl/api/teacher/questions" -Headers $authHeaders
    Assert-Equal -Actual $rAfterDelQ.Json.questions.Count -Expected ($rAllQuestions.Json.questions.Count - 1) -Name "Question count decreased by 1 after DELETE"
    $rDelQuestionAgain = Invoke-Http -Method "DELETE" -Url "$baseUrl/api/teacher/questions/$qToDeleteId" -Headers $authHeaders
    Assert-Equal -Actual $rDelQuestionAgain.StatusCode -Expected 404 -Name "Deleting already-deleted question returns 404"

    # DELETE /api/teacher/lessons/{id} and 400 guard on last remaining lesson
    $rDelNewLesson = Invoke-Http -Method "DELETE" -Url "$baseUrl/api/teacher/lessons/$newLessonId" -Headers $authHeaders
    Assert-Equal -Actual $rDelNewLesson.StatusCode -Expected 200 -Name "DELETE /api/teacher/lessons/{id} deletes created lesson (200)"
    $rDelLastLesson = Invoke-Http -Method "DELETE" -Url "$baseUrl/api/teacher/lessons/badminton-10-backhand-serve" -Headers $authHeaders
    Assert-Equal -Actual $rDelLastLesson.StatusCode -Expected 400 -Name "DELETE last remaining lesson returns 400"

    # 11c. QA Routing Regressions
    $rRegStance = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Nguyễn Văn Hùng","studentClass":"10A1","question":"giao cau trai tay dung chan nao vay a"}'
    Assert-Equal -Actual $rRegStance.StatusCode -Expected 200 -Name "Regression stance query returns 200"
    Assert-True -Condition ($rRegStance.Json.sourceType -eq "lesson_content" -or $rRegStance.Json.sourceType -eq "lesson_faq") -Name ("Stance query grounded in lesson ({0})" -f $rRegStance.Json.sourceType)
    Assert-ContainsAny -Haystack $rRegStance.Json.answer -Needles @("chân phải", "chân trước") -Name "Stance query mentions chân phải / chân trước"
    Assert-True -Condition ($rRegStance.Json.answer.IndexOf("đánh đơn", [System.StringComparison]::OrdinalIgnoreCase) -lt 0 -and (($rRegStance.Json.matchedRefs -join ",") -notmatch "faq-11")) -Name "Stance query NOT routed to faq-11 / đánh đơn"

    foreach ($smashQ in @("cach dap cau manh", "Kĩ thuật đập cầu là gì?")) {
        $smashBody = (@{ studentName = "Nguyễn Văn Hùng"; studentClass = "10A1"; question = $smashQ } | ConvertTo-Json -Compress)
        $rRegSmash = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body $smashBody
        Assert-Equal -Actual $rRegSmash.StatusCode -Expected 200 -Name ("Regression general smash query returns 200: {0}" -f $smashQ)
        Assert-Equal -Actual $rRegSmash.Json.sourceType -Expected "general_badminton" -Name ("Smash query routed to general_badminton (not faq-4): {0}" -f $smashQ)
    }

    $rRegCourt = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Nguyễn Văn Hùng","studentClass":"10A1","question":"kich thuoc o giao cau danh don va danh doi khac nhau the nao"}'
    Assert-Equal -Actual $rRegCourt.StatusCode -Expected 200 -Name "Regression court dimensions query returns 200"
    Assert-Equal -Actual $rRegCourt.Json.sourceType -Expected "lesson_content" -Name "Court dimensions query returns lesson_content"
    Assert-Contains -Haystack $rRegCourt.Json.answer -Needle "1,98" -Name "Court dimensions answer mentions 1,98"
    Assert-Contains -Haystack $rRegCourt.Json.answer -Needle "5,18" -Name "Court dimensions answer mentions 5,18"
    Assert-Contains -Haystack $rRegCourt.Json.answer -Needle "6,1" -Name "Court dimensions answer mentions 6,1"
    Assert-Contains -Haystack $rRegCourt.Json.answer -Needle "0,76" -Name "Court dimensions answer mentions 0,76"
    $primaryCourtRef = if ($rRegCourt.Json.matchedRefs.Count -gt 0) { $rRegCourt.Json.matchedRefs[0] } else { "" }
    Assert-True -Condition ($primaryCourtRef -match "1\.4" -and $primaryCourtRef -notmatch "faq-11") -Name ("Court dimensions primary ref is Section 1.4, NOT faq-11 (got '{0}')" -f $primaryCourtRef)

    $rRegFaq4 = Invoke-Http -Method "POST" -Url "$baseUrl/api/chat" -Body '{"studentName":"Nguyễn Văn Hùng","studentClass":"10A1","question":"Cầm sát cuối cán vợt giống khi đập cầu có được không?"}'
    Assert-Equal -Actual $rRegFaq4.StatusCode -Expected 200 -Name "Regression faq-4 query returns 200"
    Assert-Equal -Actual $rRegFaq4.Json.sourceType -Expected "lesson_faq" -Name "faq-4 query still returns lesson_faq"
    Assert-True -Condition ((($rRegFaq4.Json.matchedRefs -join ",") -match "faq-4")) -Name "faq-4 query still matches faq-4"

    # Verify repo data/ folder stayed clean
    $repoJsonCount = @(Get-ChildItem -Path $repoDataDir -Filter "*.json" -ErrorAction SilentlyContinue).Count
    Assert-Equal -Actual $repoJsonCount -Expected 0 -Name "Repository data/ directory remains clean (JsonCount == 0)"

} finally {
    if ($null -ne $server1) {
        try { $server1.Stop() } catch {}
        try { $server1.Dispose() } catch {}
    }
    if ($null -ne $server2) {
        try { $server2.Stop() } catch {}
        try { $server2.Dispose() } catch {}
    }
    if ($null -ne $mockSmtp) {
        try { $mockSmtp.Dispose() } catch {}
    }
    if (Test-Path $tempRoot) {
        Remove-Item -Path $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($null -ne $prevEnv) {
        foreach ($k in $prevEnv.Keys) {
            if ($null -ne $prevEnv[$k]) {
                Set-Item -Path ("Env:" + $k) -Value $prevEnv[$k]
            } else {
                Remove-Item -Path ("Env:" + $k) -ErrorAction SilentlyContinue
            }
        }
    }
}

Write-Host "`n=== Test Summary ===" -ForegroundColor Cyan
Write-Host ("Total: {0} | Passed: {1} | Failed: {2}" -f $script:TotalTests, $script:PassedTests, $script:FailedTests)
if ($script:FailedTests -gt 0) {
    Write-Host "Failures:" -ForegroundColor Red
    foreach ($f in $script:Failures) {
        Write-Host (" - {0}" -f $f) -ForegroundColor Red
    }
    exit 1
}
Write-Host "ALL TESTS PASSED!" -ForegroundColor Green
exit 0
