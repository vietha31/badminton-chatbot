using System;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace BadmintonChatbot
{
    public static class EmailService
    {
        public static EmailDispatchResult SendQuestionNotification(AppSettings settings, StudentQuestionLog log)
        {
            if (settings == null)
            {
                settings = new AppSettings();
            }
            if (log == null)
            {
                log = new StudentQuestionLog();
            }

            string recipient = ResolveRecipient(settings);
            if (string.IsNullOrWhiteSpace(settings.smtpHost))
            {
                EmailDispatchResult notConfigured = new EmailDispatchResult();
                notConfigured.EmailStatus = "not_configured";
                notConfigured.Recipient = recipient;
                notConfigured.Error = "Chưa cấu hình máy chủ SMTP.";
                return notConfigured;
            }

            string safeName = SanitizeHeaderValue(log.studentName);
            string safeClass = SanitizeHeaderValue(log.studentClass);
            if (string.IsNullOrEmpty(safeName)) safeName = "Học sinh";
            if (string.IsNullOrEmpty(safeClass)) safeClass = "10";

            string subject = string.Format("[GDTC 10 - Cầu lông] Câu hỏi mới từ {0} ({1})", safeName, safeClass);

            StringBuilder body = new StringBuilder();
            body.AppendLine("HỆ THỐNG TRỢ LÝ ẢO GIÁO DỤC THỂ CHẤT 10 — CẦU LÔNG");
            body.AppendLine("Có câu hỏi mới từ học sinh:");
            body.AppendLine("------------------------------------------------------------");
            body.AppendFormat("Họ và tên: {0}\r\n", log.studentName ?? "");
            body.AppendFormat("Lớp: {0}\r\n", log.studentClass ?? "");
            body.AppendFormat("Thời gian: {0}\r\n", string.IsNullOrWhiteSpace(log.createdAt) ? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") : log.createdAt);
            body.AppendFormat("Bài học: {0}\r\n", string.IsNullOrWhiteSpace(log.lessonTitle) ? (log.lessonId ?? "") : log.lessonTitle);
            body.AppendLine("------------------------------------------------------------");
            body.AppendLine("Câu hỏi của học sinh:");
            body.AppendLine(log.question ?? "");
            body.AppendLine();
            body.AppendLine("Phản hồi của trợ lý:");
            body.AppendLine(log.answer ?? "");
            if (!string.IsNullOrWhiteSpace(log.sourceType))
            {
                body.AppendLine();
                body.AppendFormat("Phân loại nguồn: {0}\r\n", log.sourceType);
            }

            return DispatchSmtp(settings, recipient, subject, body.ToString());
        }

        public static EmailDispatchResult SendTestEmail(AppSettings settings)
        {
            if (settings == null)
            {
                settings = new AppSettings();
            }

            string recipient = ResolveRecipient(settings);
            if (string.IsNullOrWhiteSpace(settings.smtpHost))
            {
                EmailDispatchResult notConfigured = new EmailDispatchResult();
                notConfigured.EmailStatus = "not_configured";
                notConfigured.Recipient = recipient;
                notConfigured.Error = "Chưa cấu hình máy chủ SMTP.";
                return notConfigured;
            }

            string subject = "[GDTC 10 - Cầu lông] Email kiểm tra cấu hình SMTP";
            StringBuilder body = new StringBuilder();
            body.AppendLine("Đây là email kiểm tra từ ứng dụng Trợ lý ảo Giáo dục thể chất 10 — Cầu lông.");
            body.AppendFormat("Địa chỉ nhận cấu hình: {0}\r\n", recipient);
            body.AppendFormat("Máy chủ SMTP: {0}:{1} (SSL/STARTTLS: {2})\r\n",
                settings.smtpHost.Trim(),
                ResolvePort(settings),
                settings.smtpSsl ? "Bật" : "Tắt");
            body.AppendFormat("Thời gian kiểm tra (UTC): {0}\r\n", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));

            return DispatchSmtp(settings, recipient, subject, body.ToString());
        }

        private static EmailDispatchResult DispatchSmtp(AppSettings settings, string recipient, string subject, string body)
        {
            EmailDispatchResult result = new EmailDispatchResult();
            result.Recipient = recipient;

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                string host = settings.smtpHost.Trim();
                int port = ResolvePort(settings);
                string fromAddress = ResolveFromAddress(settings);

                using (SmtpClient client = new SmtpClient(host, port))
                {
                    client.Timeout = 10000;
                    client.EnableSsl = settings.smtpSsl;
                    client.DeliveryMethod = SmtpDeliveryMethod.Network;
                    client.UseDefaultCredentials = false;

                    if (!string.IsNullOrEmpty(settings.smtpUser))
                    {
                        client.Credentials = new NetworkCredential(settings.smtpUser.Trim(), settings.smtpPass ?? "");
                    }

                    using (MailMessage message = new MailMessage())
                    {
                        message.From = new MailAddress(fromAddress, "Trợ lý ảo GDTC 10 - Cầu lông", Encoding.UTF8);
                        message.To.Add(new MailAddress(recipient));
                        message.SubjectEncoding = Encoding.UTF8;
                        message.BodyEncoding = Encoding.UTF8;
                        message.Subject = subject;
                        message.Body = body;
                        message.IsBodyHtml = false;

                        client.Send(message);
                    }
                }

                result.EmailStatus = "sent";
                result.Error = "";
                return result;
            }
            catch (Exception ex)
            {
                result.EmailStatus = "failed";
                if (ex.InnerException != null && !string.IsNullOrWhiteSpace(ex.InnerException.Message))
                {
                    result.Error = string.Format("{0} ({1})", ex.Message, ex.InnerException.Message);
                }
                else
                {
                    result.Error = ex.Message;
                }
                return result;
            }
        }

        private static string ResolveRecipient(AppSettings settings)
        {
            if (settings != null && !string.IsNullOrWhiteSpace(settings.teacherEmail))
            {
                return settings.teacherEmail.Trim();
            }
            return AppSettings.DefaultTeacherEmail;
        }

        private static int ResolvePort(AppSettings settings)
        {
            if (settings != null && settings.smtpPort >= 1 && settings.smtpPort <= 65535)
            {
                return settings.smtpPort;
            }
            return 587;
        }

        private static string ResolveFromAddress(AppSettings settings)
        {
            if (settings != null && !string.IsNullOrWhiteSpace(settings.smtpFrom))
            {
                return settings.smtpFrom.Trim();
            }
            if (settings != null && !string.IsNullOrWhiteSpace(settings.smtpUser))
            {
                return settings.smtpUser.Trim();
            }
            return "badminton-chatbot@localhost";
        }

        private static string SanitizeHeaderValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }
            return value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }
    }
}
