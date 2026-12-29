using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace BadmintonChatbot
{
    [DataContract]
    public class LessonSection
    {
        [DataMember(Name = "id")]
        public string id;

        [DataMember(Name = "code")]
        public string code;

        [DataMember(Name = "title")]
        public string title;

        [DataMember(Name = "content")]
        public string content;

        [DataMember(Name = "keyPoints")]
        public List<string> keyPoints;

        public LessonSection()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (id == null) id = "";
            if (code == null) code = "";
            if (title == null) title = "";
            if (content == null) content = "";
            if (keyPoints == null) keyPoints = new List<string>();
            for (int i = 0; i < keyPoints.Count; i++)
            {
                if (keyPoints[i] == null) keyPoints[i] = "";
            }
        }
    }

    [DataContract]
    public class LessonComparisonRow
    {
        [DataMember(Name = "criterion")]
        public string criterion;

        [DataMember(Name = "leftLabel")]
        public string leftLabel;

        [DataMember(Name = "leftValue")]
        public string leftValue;

        [DataMember(Name = "rightLabel")]
        public string rightLabel;

        [DataMember(Name = "rightValue")]
        public string rightValue;

        public LessonComparisonRow()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (criterion == null) criterion = "";
            if (leftLabel == null) leftLabel = "";
            if (leftValue == null) leftValue = "";
            if (rightLabel == null) rightLabel = "";
            if (rightValue == null) rightValue = "";
        }
    }

    [DataContract]
    public class LessonErrorRow
    {
        [DataMember(Name = "error")]
        public string error;

        [DataMember(Name = "cause")]
        public string cause;

        [DataMember(Name = "fix")]
        public string fix;

        public LessonErrorRow()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (error == null) error = "";
            if (cause == null) cause = "";
            if (fix == null) fix = "";
        }
    }

    [DataContract]
    public class LessonFaq
    {
        [DataMember(Name = "id")]
        public string id;

        [DataMember(Name = "category")]
        public string category;

        [DataMember(Name = "question")]
        public string question;

        [DataMember(Name = "answer")]
        public string answer;

        [DataMember(Name = "keywords")]
        public List<string> keywords;

        public LessonFaq()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (id == null) id = "";
            if (category == null) category = "";
            if (question == null) question = "";
            if (answer == null) answer = "";
            if (keywords == null) keywords = new List<string>();
            for (int i = 0; i < keywords.Count; i++)
            {
                if (keywords[i] == null) keywords[i] = "";
            }
        }
    }

    [DataContract]
    public class Lesson
    {
        [DataMember(Name = "id")]
        public string id;

        [DataMember(Name = "title")]
        public string title;

        [DataMember(Name = "subject")]
        public string subject;

        [DataMember(Name = "summary")]
        public string summary;

        [DataMember(Name = "isActive")]
        public bool isActive;

        [DataMember(Name = "isDefault")]
        public bool isDefault;

        [DataMember(Name = "sections")]
        public List<LessonSection> sections;

        [DataMember(Name = "comparisons")]
        public List<LessonComparisonRow> comparisons;

        [DataMember(Name = "commonErrors")]
        public List<LessonErrorRow> commonErrors;

        [DataMember(Name = "faqs")]
        public List<LessonFaq> faqs;

        [DataMember(Name = "createdAt")]
        public string createdAt;

        [DataMember(Name = "updatedAt")]
        public string updatedAt;

        public Lesson()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (id == null) id = "";
            if (title == null) title = "";
            if (subject == null) subject = "";
            if (summary == null) summary = "";
            if (sections == null) sections = new List<LessonSection>();
            if (comparisons == null) comparisons = new List<LessonComparisonRow>();
            if (commonErrors == null) commonErrors = new List<LessonErrorRow>();
            if (faqs == null) faqs = new List<LessonFaq>();
            if (createdAt == null) createdAt = "";
            if (updatedAt == null) updatedAt = "";

            for (int i = 0; i < sections.Count; i++)
            {
                if (sections[i] == null) sections[i] = new LessonSection();
                sections[i].EnsureDefaults();
            }
            for (int i = 0; i < comparisons.Count; i++)
            {
                if (comparisons[i] == null) comparisons[i] = new LessonComparisonRow();
                comparisons[i].EnsureDefaults();
            }
            for (int i = 0; i < commonErrors.Count; i++)
            {
                if (commonErrors[i] == null) commonErrors[i] = new LessonErrorRow();
                commonErrors[i].EnsureDefaults();
            }
            for (int i = 0; i < faqs.Count; i++)
            {
                if (faqs[i] == null) faqs[i] = new LessonFaq();
                faqs[i].EnsureDefaults();
            }
        }
    }

    [DataContract]
    public class StudentQuestionLog
    {
        [DataMember(Name = "id")]
        public string id;

        [DataMember(Name = "studentName")]
        public string studentName;

        [DataMember(Name = "studentClass")]
        public string studentClass;

        [DataMember(Name = "lessonId")]
        public string lessonId;

        [DataMember(Name = "lessonTitle")]
        public string lessonTitle;

        [DataMember(Name = "question")]
        public string question;

        [DataMember(Name = "answer")]
        public string answer;

        [DataMember(Name = "sourceType")]
        public string sourceType;

        [DataMember(Name = "matchedRefs")]
        public List<string> matchedRefs;

        [DataMember(Name = "emailStatus")]
        public string emailStatus;

        [DataMember(Name = "emailRecipient")]
        public string emailRecipient;

        [DataMember(Name = "emailError")]
        public string emailError;

        [DataMember(Name = "createdAt")]
        public string createdAt;

        public StudentQuestionLog()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (id == null) id = "";
            if (studentName == null) studentName = "";
            if (studentClass == null) studentClass = "";
            if (lessonId == null) lessonId = "";
            if (lessonTitle == null) lessonTitle = "";
            if (question == null) question = "";
            if (answer == null) answer = "";
            if (sourceType == null) sourceType = "";
            if (matchedRefs == null) matchedRefs = new List<string>();
            if (emailStatus == null) emailStatus = "";
            if (emailRecipient == null) emailRecipient = "";
            if (emailError == null) emailError = "";
            if (createdAt == null) createdAt = "";
        }
    }

    [DataContract]
    public class AppSettings
    {
        public const string DefaultTeacherEmail = "hn4956804@gmail.com";
        public const string DefaultLlmBaseUrl = "https://api.openai.com/v1/chat/completions";
        public const string DefaultLlmModel = "gpt-4o-mini";

        [DataMember(Name = "teacherEmail")]
        public string teacherEmail;

        [DataMember(Name = "smtpHost")]
        public string smtpHost;

        [DataMember(Name = "smtpPort")]
        public int smtpPort;

        [DataMember(Name = "smtpUser")]
        public string smtpUser;

        [DataMember(Name = "smtpPass")]
        public string smtpPass;

        [DataMember(Name = "smtpSsl")]
        public bool smtpSsl;

        [DataMember(Name = "smtpFrom")]
        public string smtpFrom;

        [DataMember(Name = "llmEnabled")]
        public bool llmEnabled;

        [DataMember(Name = "llmBaseUrl")]
        public string llmBaseUrl;

        [DataMember(Name = "llmModel")]
        public string llmModel;

        [DataMember(Name = "llmApiKey")]
        public string llmApiKey;

        public AppSettings()
        {
            smtpSsl = true;
            smtpPort = 587;
            EnsureDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext ctx)
        {
            smtpSsl = true;
            smtpPort = 587;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (string.IsNullOrWhiteSpace(teacherEmail)) teacherEmail = DefaultTeacherEmail;
            if (smtpHost == null) smtpHost = "";
            if (smtpPort <= 0 || smtpPort > 65535) smtpPort = 587;
            if (smtpUser == null) smtpUser = "";
            if (smtpPass == null) smtpPass = "";
            if (smtpFrom == null) smtpFrom = "";
            if (string.IsNullOrWhiteSpace(llmBaseUrl)) llmBaseUrl = DefaultLlmBaseUrl;
            if (string.IsNullOrWhiteSpace(llmModel)) llmModel = DefaultLlmModel;
            if (llmApiKey == null) llmApiKey = "";
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.teacherEmail = teacherEmail;
            copy.smtpHost = smtpHost;
            copy.smtpPort = smtpPort;
            copy.smtpUser = smtpUser;
            copy.smtpPass = smtpPass;
            copy.smtpSsl = smtpSsl;
            copy.smtpFrom = smtpFrom;
            copy.llmEnabled = llmEnabled;
            copy.llmBaseUrl = llmBaseUrl;
            copy.llmModel = llmModel;
            copy.llmApiKey = llmApiKey;
            copy.EnsureDefaults();
            return copy;
        }
    }

    [DataContract]
    public class LessonStoreFile
    {
        [DataMember(Name = "lessons")]
        public List<Lesson> lessons;

        public LessonStoreFile()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (lessons == null) lessons = new List<Lesson>();
            for (int i = 0; i < lessons.Count; i++)
            {
                if (lessons[i] == null) lessons[i] = new Lesson();
                lessons[i].EnsureDefaults();
            }
        }
    }

    [DataContract]
    public class QuestionStoreFile
    {
        [DataMember(Name = "questions")]
        public List<StudentQuestionLog> questions;

        public QuestionStoreFile()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (questions == null) questions = new List<StudentQuestionLog>();
            for (int i = 0; i < questions.Count; i++)
            {
                if (questions[i] == null) questions[i] = new StudentQuestionLog();
                questions[i].EnsureDefaults();
            }
        }
    }

    [DataContract]
    public class ErrorResponse
    {
        [DataMember(Name = "error")]
        public string error;

        public ErrorResponse()
        {
            EnsureDefaults();
        }

        public ErrorResponse(string message)
        {
            error = message;
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (error == null) error = "";
        }
    }

    [DataContract]
    public class HealthResponse
    {
        [DataMember(Name = "status")]
        public string status;

        [DataMember(Name = "activeLessonId")]
        public string activeLessonId;

        [DataMember(Name = "lessonCount")]
        public int lessonCount;

        [DataMember(Name = "timestamp")]
        public string timestamp;

        public HealthResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (status == null) status = "";
            if (activeLessonId == null) activeLessonId = "";
            if (timestamp == null) timestamp = "";
        }
    }

    [DataContract]
    public class LessonsResponse
    {
        [DataMember(Name = "activeLessonId")]
        public string activeLessonId;

        [DataMember(Name = "lessons")]
        public List<Lesson> lessons;

        public LessonsResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (activeLessonId == null) activeLessonId = "";
            if (lessons == null) lessons = new List<Lesson>();
        }
    }

    [DataContract]
    public class LessonResponse
    {
        [DataMember(Name = "lesson")]
        public Lesson lesson;

        public LessonResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (lesson != null) lesson.EnsureDefaults();
        }
    }

    [DataContract]
    public class ChatRequest
    {
        [DataMember(Name = "studentName")]
        public string studentName;

        [DataMember(Name = "studentClass")]
        public string studentClass;

        [DataMember(Name = "question")]
        public string question;

        [DataMember(Name = "lessonId")]
        public string lessonId;

        public ChatRequest()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (studentName == null) studentName = "";
            if (studentClass == null) studentClass = "";
            if (question == null) question = "";
            if (lessonId == null) lessonId = "";
        }
    }

    [DataContract]
    public class ChatResponse
    {
        [DataMember(Name = "questionId")]
        public string questionId;

        [DataMember(Name = "lessonId")]
        public string lessonId;

        [DataMember(Name = "lessonTitle")]
        public string lessonTitle;

        [DataMember(Name = "answer")]
        public string answer;

        [DataMember(Name = "sourceType")]
        public string sourceType;

        [DataMember(Name = "matchedRefs")]
        public List<string> matchedRefs;

        [DataMember(Name = "emailStatus")]
        public string emailStatus;

        [DataMember(Name = "createdAt")]
        public string createdAt;

        public ChatResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (questionId == null) questionId = "";
            if (lessonId == null) lessonId = "";
            if (lessonTitle == null) lessonTitle = "";
            if (answer == null) answer = "";
            if (sourceType == null) sourceType = "";
            if (matchedRefs == null) matchedRefs = new List<string>();
            if (emailStatus == null) emailStatus = "";
            if (createdAt == null) createdAt = "";
        }
    }

    [DataContract]
    public class LoginRequest
    {
        [DataMember(Name = "passcode")]
        public string passcode;

        public LoginRequest()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (passcode == null) passcode = "";
        }
    }

    [DataContract]
    public class LoginResponse
    {
        [DataMember(Name = "ok")]
        public bool ok;

        [DataMember(Name = "token")]
        public string token;

        public LoginResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (token == null) token = "";
        }
    }

    [DataContract]
    public class SessionResponse
    {
        [DataMember(Name = "authenticated")]
        public bool authenticated;

        public SessionResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
        }
    }

    [DataContract]
    public class QuestionsResponse
    {
        [DataMember(Name = "total")]
        public int total;

        [DataMember(Name = "questions")]
        public List<StudentQuestionLog> questions;

        public QuestionsResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (questions == null) questions = new List<StudentQuestionLog>();
        }
    }

    [DataContract]
    public class PublicSettingsDto
    {
        [DataMember(Name = "teacherEmail")]
        public string teacherEmail;

        [DataMember(Name = "smtpHost")]
        public string smtpHost;

        [DataMember(Name = "smtpPort")]
        public int smtpPort;

        [DataMember(Name = "smtpUser")]
        public string smtpUser;

        [DataMember(Name = "hasSmtpPass")]
        public bool hasSmtpPass;

        [DataMember(Name = "smtpSsl")]
        public bool smtpSsl;

        [DataMember(Name = "smtpFrom")]
        public string smtpFrom;

        [DataMember(Name = "llmEnabled")]
        public bool llmEnabled;

        [DataMember(Name = "llmBaseUrl")]
        public string llmBaseUrl;

        [DataMember(Name = "llmModel")]
        public string llmModel;

        [DataMember(Name = "hasLlmApiKey")]
        public bool hasLlmApiKey;

        public PublicSettingsDto()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (teacherEmail == null) teacherEmail = "";
            if (smtpHost == null) smtpHost = "";
            if (smtpPort <= 0 || smtpPort > 65535) smtpPort = 587;
            if (smtpUser == null) smtpUser = "";
            if (smtpFrom == null) smtpFrom = "";
            if (llmBaseUrl == null) llmBaseUrl = "";
            if (llmModel == null) llmModel = "";
        }
    }

    [DataContract]
    public class UpdateSettingsRequest
    {
        [DataMember(Name = "teacherEmail")]
        public string teacherEmail;

        [DataMember(Name = "smtpHost")]
        public string smtpHost;

        [DataMember(Name = "smtpPort")]
        public int smtpPort;

        [DataMember(Name = "smtpUser")]
        public string smtpUser;

        [DataMember(Name = "smtpPass")]
        public string smtpPass;

        [DataMember(Name = "clearSmtpPass")]
        public bool clearSmtpPass;

        [DataMember(Name = "smtpSsl")]
        public bool smtpSsl;

        [DataMember(Name = "smtpFrom")]
        public string smtpFrom;

        [DataMember(Name = "llmEnabled")]
        public bool llmEnabled;

        [DataMember(Name = "llmBaseUrl")]
        public string llmBaseUrl;

        [DataMember(Name = "llmModel")]
        public string llmModel;

        [DataMember(Name = "llmApiKey")]
        public string llmApiKey;

        [DataMember(Name = "clearLlmApiKey")]
        public bool clearLlmApiKey;

        public UpdateSettingsRequest()
        {
            smtpSsl = true;
            smtpPort = 587;
            EnsureDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext ctx)
        {
            smtpSsl = true;
            smtpPort = 587;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (teacherEmail == null) teacherEmail = "";
            if (smtpHost == null) smtpHost = "";
            if (smtpUser == null) smtpUser = "";
            if (smtpPass == null) smtpPass = "";
            if (smtpFrom == null) smtpFrom = "";
            if (llmBaseUrl == null) llmBaseUrl = "";
            if (llmModel == null) llmModel = "";
            if (llmApiKey == null) llmApiKey = "";
        }
    }

    [DataContract]
    public class TestEmailResponse
    {
        [DataMember(Name = "emailStatus")]
        public string emailStatus;

        [DataMember(Name = "recipient")]
        public string recipient;

        [DataMember(Name = "error")]
        public string error;

        public TestEmailResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (emailStatus == null) emailStatus = "";
            if (recipient == null) recipient = "";
            if (error == null) error = "";
        }
    }

    [DataContract]
    public class ActivateLessonResponse
    {
        [DataMember(Name = "activeLessonId")]
        public string activeLessonId;

        [DataMember(Name = "lesson")]
        public Lesson lesson;

        public ActivateLessonResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (activeLessonId == null) activeLessonId = "";
            if (lesson != null) lesson.EnsureDefaults();
        }
    }

    [DataContract]
    public class OkResponse
    {
        [DataMember(Name = "ok")]
        public bool ok;

        [DataMember(Name = "activeLessonId", EmitDefaultValue = false)]
        public string activeLessonId;

        public OkResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (activeLessonId == null) activeLessonId = "";
        }
    }

    [DataContract]
    public class LlmMessage
    {
        [DataMember(Name = "role")]
        public string role;

        [DataMember(Name = "content")]
        public string content;

        public LlmMessage()
        {
            EnsureDefaults();
        }

        public LlmMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (role == null) role = "";
            if (content == null) content = "";
        }
    }

    [DataContract]
    public class LlmChatRequest
    {
        [DataMember(Name = "model")]
        public string model;

        [DataMember(Name = "messages")]
        public List<LlmMessage> messages;

        [DataMember(Name = "temperature")]
        public double temperature;

        [DataMember(Name = "max_tokens")]
        public int max_tokens;

        public LlmChatRequest()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (model == null) model = "";
            if (messages == null) messages = new List<LlmMessage>();
            for (int i = 0; i < messages.Count; i++)
            {
                if (messages[i] == null) messages[i] = new LlmMessage();
                messages[i].EnsureDefaults();
            }
        }
    }

    [DataContract]
    public class LlmChoice
    {
        [DataMember(Name = "index")]
        public int index;

        [DataMember(Name = "message")]
        public LlmMessage message;

        public LlmChoice()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (message != null) message.EnsureDefaults();
        }
    }

    [DataContract]
    public class LlmChatResponse
    {
        [DataMember(Name = "choices")]
        public List<LlmChoice> choices;

        public LlmChatResponse()
        {
            EnsureDefaults();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext ctx)
        {
            EnsureDefaults();
        }

        public void EnsureDefaults()
        {
            if (choices == null) choices = new List<LlmChoice>();
            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i] == null) choices[i] = new LlmChoice();
                choices[i].EnsureDefaults();
            }
        }
    }

    public class ChatAnswerResult
    {
        public string Answer { get; set; }
        public string SourceType { get; set; }
        public List<string> MatchedRefs { get; set; }

        public ChatAnswerResult()
        {
            Answer = "";
            SourceType = "";
            MatchedRefs = new List<string>();
        }
    }

    public class EmailDispatchResult
    {
        public string EmailStatus { get; set; }
        public string Recipient { get; set; }
        public string Error { get; set; }

        public EmailDispatchResult()
        {
            EmailStatus = "";
            Recipient = "";
            Error = "";
        }
    }
}
