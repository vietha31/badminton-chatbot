using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace BadmintonChatbot
{
    public static class JsonHelper
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string Serialize<T>(T obj)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream())
            {
                serializer.WriteObject(ms, obj);
                return Utf8NoBom.GetString(ms.ToArray());
            }
        }

        public static byte[] SerializeToBytes<T>(T obj)
        {
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream())
            {
                serializer.WriteObject(ms, obj);
                return ms.ToArray();
            }
        }

        public static T Deserialize<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return default(T);
            }
            byte[] bytes = Utf8NoBom.GetBytes(json);
            return DeserializeFromBytes<T>(bytes);
        }

        public static T DeserializeFromBytes<T>(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return default(T);
            }
            DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                return (T)serializer.ReadObject(ms);
            }
        }
    }

    public class StorageService
    {
        private readonly object _lock = new object();
        private readonly string _dataDir;
        private readonly string _lessonsPath;
        private readonly string _questionsPath;
        private readonly string _settingsPath;

        private LessonStoreFile _lessonStore;
        private QuestionStoreFile _questionStore;
        private AppSettings _settings;

        public StorageService(string dataDir)
        {
            if (string.IsNullOrWhiteSpace(dataDir))
            {
                dataDir = Path.Combine(Directory.GetCurrentDirectory(), "data");
            }
            _dataDir = Path.GetFullPath(dataDir);
            _lessonsPath = Path.Combine(_dataDir, "lessons.json");
            _questionsPath = Path.Combine(_dataDir, "questions.json");
            _settingsPath = Path.Combine(_dataDir, "settings.json");

            lock (_lock)
            {
                Directory.CreateDirectory(_dataDir);
                LoadOrInitLessons();
                LoadOrInitQuestions();
                LoadOrInitSettings();
            }
        }

        public string DataDir
        {
            get { return _dataDir; }
        }

        public List<Lesson> GetLessons()
        {
            lock (_lock)
            {
                List<Lesson> result = new List<Lesson>(_lessonStore.lessons.Count);
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    result.Add(CloneObject(_lessonStore.lessons[i]));
                }
                return result;
            }
        }

        public Lesson GetLessonById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            lock (_lock)
            {
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    if (string.Equals(_lessonStore.lessons[i].id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        return CloneObject(_lessonStore.lessons[i]);
                    }
                }
                return null;
            }
        }

        public Lesson GetActiveLesson()
        {
            lock (_lock)
            {
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    if (_lessonStore.lessons[i].isActive)
                    {
                        return CloneObject(_lessonStore.lessons[i]);
                    }
                }
                if (_lessonStore.lessons.Count > 0)
                {
                    _lessonStore.lessons[0].isActive = true;
                    SaveLessons();
                    return CloneObject(_lessonStore.lessons[0]);
                }
                Lesson seeded = DefaultSeed.CreateDefaultLesson();
                _lessonStore.lessons.Add(seeded);
                SaveLessons();
                return CloneObject(seeded);
            }
        }

        public Lesson CreateLesson(Lesson input)
        {
            if (input == null || string.IsNullOrWhiteSpace(input.title))
            {
                throw new ArgumentException("Tiêu đề bài học không được để trống.");
            }

            lock (_lock)
            {
                Lesson lesson = CloneObject(input);
                lesson.EnsureDefaults();
                lesson.title = lesson.title.Trim();
                lesson.subject = lesson.subject.Trim();
                lesson.summary = lesson.summary.Trim();

                string baseSlug = string.IsNullOrWhiteSpace(lesson.id)
                    ? VietnameseText.Slugify(lesson.title)
                    : VietnameseText.Slugify(lesson.id);
                lesson.id = GenerateUniqueLessonId(baseSlug);

                string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                lesson.createdAt = now;
                lesson.updatedAt = now;
                lesson.isDefault = false;

                NormalizeLessonChildren(lesson);

                if (lesson.isActive)
                {
                    for (int i = 0; i < _lessonStore.lessons.Count; i++)
                    {
                        _lessonStore.lessons[i].isActive = false;
                    }
                }

                _lessonStore.lessons.Add(lesson);
                EnsureLessonInvariantsAndSave();
                return CloneObject(lesson);
            }
        }

        public Lesson UpdateLesson(string id, Lesson input)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            if (input == null || string.IsNullOrWhiteSpace(input.title))
            {
                throw new ArgumentException("Tiêu đề bài học không được để trống.");
            }

            lock (_lock)
            {
                Lesson existing = null;
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    if (string.Equals(_lessonStore.lessons[i].id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        existing = _lessonStore.lessons[i];
                        break;
                    }
                }
                if (existing == null) return null;

                Lesson updated = CloneObject(input);
                updated.EnsureDefaults();

                existing.title = updated.title.Trim();
                existing.subject = updated.subject.Trim();
                existing.summary = updated.summary.Trim();
                existing.sections = updated.sections;
                existing.comparisons = updated.comparisons;
                existing.commonErrors = updated.commonErrors;
                existing.faqs = updated.faqs;
                existing.updatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

                if (updated.isActive && !existing.isActive)
                {
                    for (int i = 0; i < _lessonStore.lessons.Count; i++)
                    {
                        _lessonStore.lessons[i].isActive = false;
                    }
                    existing.isActive = true;
                }

                NormalizeLessonChildren(existing);
                EnsureLessonInvariantsAndSave();
                return CloneObject(existing);
            }
        }

        public Lesson ActivateLesson(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            lock (_lock)
            {
                Lesson target = null;
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    if (string.Equals(_lessonStore.lessons[i].id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        target = _lessonStore.lessons[i];
                        break;
                    }
                }
                if (target == null) return null;

                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    _lessonStore.lessons[i].isActive = ReferenceEquals(_lessonStore.lessons[i], target);
                }
                SaveLessons();
                return CloneObject(target);
            }
        }

        public bool DeleteLesson(string id, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(id))
            {
                error = "Không tìm thấy bài học.";
                return false;
            }

            lock (_lock)
            {
                int index = -1;
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    if (string.Equals(_lessonStore.lessons[i].id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                {
                    error = "Không tìm thấy bài học.";
                    return false;
                }

                if (_lessonStore.lessons.Count <= 1)
                {
                    error = "Không thể xóa bài học cuối cùng.";
                    return false;
                }

                bool wasActive = _lessonStore.lessons[index].isActive;
                _lessonStore.lessons.RemoveAt(index);

                if (wasActive && _lessonStore.lessons.Count > 0)
                {
                    _lessonStore.lessons[0].isActive = true;
                }

                EnsureLessonInvariantsAndSave();
                return true;
            }
        }

        public StudentQuestionLog AddQuestionLog(StudentQuestionLog log)
        {
            if (log == null) throw new ArgumentNullException("log");
            lock (_lock)
            {
                StudentQuestionLog item = CloneObject(log);
                item.EnsureDefaults();
                if (string.IsNullOrWhiteSpace(item.id))
                {
                    item.id = Guid.NewGuid().ToString("N");
                }
                if (string.IsNullOrWhiteSpace(item.createdAt))
                {
                    item.createdAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                }
                _questionStore.questions.Insert(0, item);
                SaveQuestions();
                return CloneObject(item);
            }
        }

        public void UpdateQuestionLog(StudentQuestionLog log)
        {
            if (log == null || string.IsNullOrWhiteSpace(log.id)) return;
            lock (_lock)
            {
                for (int i = 0; i < _questionStore.questions.Count; i++)
                {
                    if (string.Equals(_questionStore.questions[i].id, log.id, StringComparison.OrdinalIgnoreCase))
                    {
                        StudentQuestionLog copy = CloneObject(log);
                        copy.EnsureDefaults();
                        _questionStore.questions[i] = copy;
                        SaveQuestions();
                        return;
                    }
                }
            }
        }

        public List<StudentQuestionLog> GetQuestions(string lessonId, string search)
        {
            lock (_lock)
            {
                string filterLesson = string.IsNullOrWhiteSpace(lessonId) ? "" : lessonId.Trim();
                string filterSearch = string.IsNullOrWhiteSpace(search) ? "" : search.Trim();
                string searchPlain = VietnameseText.RemoveDiacritics(VietnameseText.ToLowerVietnamese(filterSearch));

                List<StudentQuestionLog> filtered = new List<StudentQuestionLog>();
                for (int i = 0; i < _questionStore.questions.Count; i++)
                {
                    StudentQuestionLog q = _questionStore.questions[i];
                    if (filterLesson.Length > 0 && !string.Equals(q.lessonId, filterLesson, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (searchPlain.Length > 0)
                    {
                        string haystack = VietnameseText.RemoveDiacritics(
                            VietnameseText.ToLowerVietnamese(
                                string.Format("{0} {1} {2} {3} {4}", q.studentName, q.studentClass, q.question, q.answer, q.lessonTitle)));
                        if (!haystack.Contains(searchPlain))
                        {
                            continue;
                        }
                    }
                    filtered.Add(CloneObject(q));
                }

                filtered.Sort(delegate(StudentQuestionLog a, StudentQuestionLog b)
                {
                    return string.CompareOrdinal(b.createdAt ?? "", a.createdAt ?? "");
                });
                return filtered;
            }
        }

        public bool DeleteQuestionLog(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            lock (_lock)
            {
                for (int i = 0; i < _questionStore.questions.Count; i++)
                {
                    if (string.Equals(_questionStore.questions[i].id, id, StringComparison.OrdinalIgnoreCase))
                    {
                        _questionStore.questions.RemoveAt(i);
                        SaveQuestions();
                        return true;
                    }
                }
                return false;
            }
        }

        public AppSettings GetEffectiveSettings()
        {
            lock (_lock)
            {
                AppSettings eff = _settings.Clone();
                ApplyEnvFallbacks(eff);
                eff.EnsureDefaults();
                return eff;
            }
        }

        public PublicSettingsDto GetPublicSettings()
        {
            AppSettings eff = GetEffectiveSettings();
            return ToPublicDto(eff);
        }

        public PublicSettingsDto UpdateSettings(UpdateSettingsRequest req)
        {
            if (req == null) throw new ArgumentNullException("req");

            string email = (req.teacherEmail ?? "").Trim();
            if (string.IsNullOrEmpty(email) || !email.Contains("@") || ContainsWhitespaceOrLineBreaks(email))
            {
                throw new ArgumentException("Địa chỉ email giáo viên không hợp lệ (phải chứa '@' và không có khoảng trắng hoặc ký tự xuống dòng).");
            }
            int atIdx = email.IndexOf('@');
            if (atIdx == 0 || atIdx == email.Length - 1)
            {
                throw new ArgumentException("Địa chỉ email giáo viên không hợp lệ.");
            }

            if (req.smtpPort < 1 || req.smtpPort > 65535)
            {
                throw new ArgumentException("Cổng SMTP phải nằm trong khoảng 1 đến 65535.");
            }

            lock (_lock)
            {
                _settings.teacherEmail = email;
                _settings.smtpHost = (req.smtpHost ?? "").Trim();
                _settings.smtpPort = req.smtpPort;
                _settings.smtpUser = (req.smtpUser ?? "").Trim();
                _settings.smtpSsl = req.smtpSsl;
                _settings.smtpFrom = (req.smtpFrom ?? "").Trim();

                if (req.clearSmtpPass)
                {
                    _settings.smtpPass = "";
                }
                else if (!string.IsNullOrEmpty(req.smtpPass))
                {
                    _settings.smtpPass = req.smtpPass;
                }

                _settings.llmEnabled = req.llmEnabled;
                string baseUrl = (req.llmBaseUrl ?? "").Trim();
                _settings.llmBaseUrl = string.IsNullOrEmpty(baseUrl) ? AppSettings.DefaultLlmBaseUrl : baseUrl;
                string model = (req.llmModel ?? "").Trim();
                _settings.llmModel = string.IsNullOrEmpty(model) ? AppSettings.DefaultLlmModel : model;

                if (req.clearLlmApiKey)
                {
                    _settings.llmApiKey = "";
                }
                else if (!string.IsNullOrEmpty(req.llmApiKey))
                {
                    _settings.llmApiKey = req.llmApiKey.Trim();
                }

                _settings.EnsureDefaults();
                SaveSettings();
                return ToPublicDto(GetEffectiveSettingsInternal());
            }
        }

        private AppSettings GetEffectiveSettingsInternal()
        {
            AppSettings eff = _settings.Clone();
            ApplyEnvFallbacks(eff);
            eff.EnsureDefaults();
            return eff;
        }

        private static PublicSettingsDto ToPublicDto(AppSettings eff)
        {
            PublicSettingsDto dto = new PublicSettingsDto();
            dto.teacherEmail = eff.teacherEmail;
            dto.smtpHost = eff.smtpHost;
            dto.smtpPort = eff.smtpPort;
            dto.smtpUser = eff.smtpUser;
            dto.hasSmtpPass = !string.IsNullOrEmpty(eff.smtpPass);
            dto.smtpSsl = eff.smtpSsl;
            dto.smtpFrom = eff.smtpFrom;
            dto.llmEnabled = eff.llmEnabled;
            dto.llmBaseUrl = eff.llmBaseUrl;
            dto.llmModel = eff.llmModel;
            dto.hasLlmApiKey = !string.IsNullOrEmpty(eff.llmApiKey);
            dto.EnsureDefaults();
            return dto;
        }

        private static bool ContainsWhitespaceOrLineBreaks(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || c == '\r' || c == '\n')
                {
                    return true;
                }
            }
            return false;
        }

        private void LoadOrInitLessons()
        {
            bool loaded = false;
            if (File.Exists(_lessonsPath))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(_lessonsPath);
                    if (bytes.Length > 0)
                    {
                        _lessonStore = JsonHelper.DeserializeFromBytes<LessonStoreFile>(bytes);
                        if (_lessonStore != null)
                        {
                            _lessonStore.EnsureDefaults();
                            loaded = true;
                        }
                    }
                }
                catch
                {
                    loaded = false;
                }
            }

            if (!loaded || _lessonStore == null)
            {
                _lessonStore = new LessonStoreFile();
            }

            if (_lessonStore.lessons.Count == 0)
            {
                _lessonStore.lessons.Add(DefaultSeed.CreateDefaultLesson());
                SaveLessons();
                return;
            }

            EnsureLessonInvariantsAndSaveIfChanged();
        }

        private void LoadOrInitQuestions()
        {
            bool loaded = false;
            if (File.Exists(_questionsPath))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(_questionsPath);
                    if (bytes.Length > 0)
                    {
                        _questionStore = JsonHelper.DeserializeFromBytes<QuestionStoreFile>(bytes);
                        if (_questionStore != null)
                        {
                            _questionStore.EnsureDefaults();
                            loaded = true;
                        }
                    }
                }
                catch
                {
                    loaded = false;
                }
            }

            if (!loaded || _questionStore == null)
            {
                _questionStore = new QuestionStoreFile();
                SaveQuestions();
            }
        }

        private void LoadOrInitSettings()
        {
            bool loaded = false;
            if (File.Exists(_settingsPath))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(_settingsPath);
                    if (bytes.Length > 0)
                    {
                        _settings = JsonHelper.DeserializeFromBytes<AppSettings>(bytes);
                        if (_settings != null)
                        {
                            _settings.EnsureDefaults();
                            loaded = true;
                        }
                    }
                }
                catch
                {
                    loaded = false;
                }
            }

            if (!loaded || _settings == null)
            {
                _settings = CreateSettingsFromEnvDefaults();
                SaveSettings();
            }
        }

        private static AppSettings CreateSettingsFromEnvDefaults()
        {
            AppSettings s = new AppSettings();
            string envEmail = GetEnv("TEACHER_EMAIL");
            if (!string.IsNullOrEmpty(envEmail) && envEmail.Contains("@") && !ContainsWhitespaceOrLineBreaks(envEmail))
            {
                s.teacherEmail = envEmail;
            }
            ApplyEnvFallbacks(s);
            s.EnsureDefaults();
            return s;
        }

        private static void ApplyEnvFallbacks(AppSettings s)
        {
            if (string.IsNullOrWhiteSpace(s.teacherEmail))
            {
                string envEmail = GetEnv("TEACHER_EMAIL");
                if (!string.IsNullOrEmpty(envEmail) && envEmail.Contains("@") && !ContainsWhitespaceOrLineBreaks(envEmail))
                {
                    s.teacherEmail = envEmail;
                }
            }

            bool smtpHostWasEmpty = string.IsNullOrWhiteSpace(s.smtpHost);
            if (smtpHostWasEmpty)
            {
                string envHost = GetEnv("SMTP_HOST");
                if (!string.IsNullOrEmpty(envHost))
                {
                    s.smtpHost = envHost;
                }
            }

            if (smtpHostWasEmpty)
            {
                string envPort = GetEnv("SMTP_PORT");
                int parsedPort;
                if (!string.IsNullOrEmpty(envPort) && int.TryParse(envPort, out parsedPort) && parsedPort >= 1 && parsedPort <= 65535)
                {
                    s.smtpPort = parsedPort;
                }

                string envSsl = GetEnv("SMTP_SSL");
                if (!string.IsNullOrEmpty(envSsl))
                {
                    bool parsedSsl;
                    if (TryParseBool(envSsl, out parsedSsl))
                    {
                        s.smtpSsl = parsedSsl;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(s.smtpUser))
            {
                string envUser = GetEnv("SMTP_USER");
                if (!string.IsNullOrEmpty(envUser))
                {
                    s.smtpUser = envUser;
                }
            }

            if (string.IsNullOrEmpty(s.smtpPass))
            {
                string envPass = GetEnv("SMTP_PASS");
                if (!string.IsNullOrEmpty(envPass))
                {
                    s.smtpPass = envPass;
                }
            }

            if (string.IsNullOrWhiteSpace(s.smtpFrom))
            {
                string envFrom = GetEnv("SMTP_FROM");
                if (!string.IsNullOrEmpty(envFrom))
                {
                    s.smtpFrom = envFrom;
                }
            }

            bool llmKeyWasEmpty = string.IsNullOrEmpty(s.llmApiKey);
            if (llmKeyWasEmpty)
            {
                string envKey = GetEnv("LLM_API_KEY");
                if (!string.IsNullOrEmpty(envKey))
                {
                    s.llmApiKey = envKey;
                }
            }

            if (string.IsNullOrWhiteSpace(s.llmBaseUrl) || s.llmBaseUrl == AppSettings.DefaultLlmBaseUrl)
            {
                string envUrl = GetEnv("LLM_BASE_URL");
                if (!string.IsNullOrEmpty(envUrl))
                {
                    s.llmBaseUrl = envUrl;
                }
            }

            if (string.IsNullOrWhiteSpace(s.llmModel) || s.llmModel == AppSettings.DefaultLlmModel)
            {
                string envModel = GetEnv("LLM_MODEL");
                if (!string.IsNullOrEmpty(envModel))
                {
                    s.llmModel = envModel;
                }
            }

            if (!s.llmEnabled && !string.IsNullOrEmpty(s.llmApiKey))
            {
                string envLlmEnabled = GetEnv("LLM_ENABLED");
                bool parsedEnabled;
                if (!string.IsNullOrEmpty(envLlmEnabled) && TryParseBool(envLlmEnabled, out parsedEnabled))
                {
                    s.llmEnabled = parsedEnabled;
                }
            }
        }

        private static string GetEnv(string name)
        {
            string val = Environment.GetEnvironmentVariable(name);
            return val == null ? "" : val.Trim();
        }

        private static bool TryParseBool(string val, out bool result)
        {
            string lower = val.Trim().ToLowerInvariant();
            if (lower == "true" || lower == "1" || lower == "yes")
            {
                result = true;
                return true;
            }
            if (lower == "false" || lower == "0" || lower == "no")
            {
                result = false;
                return true;
            }
            result = false;
            return false;
        }

        private void EnsureLessonInvariantsAndSave()
        {
            ApplyLessonInvariants();
            SaveLessons();
        }

        private void EnsureLessonInvariantsAndSaveIfChanged()
        {
            if (ApplyLessonInvariants())
            {
                SaveLessons();
            }
        }

        private bool ApplyLessonInvariants()
        {
            bool changed = false;
            if (_lessonStore.lessons.Count == 0)
            {
                _lessonStore.lessons.Add(DefaultSeed.CreateDefaultLesson());
                return true;
            }

            int activeCount = 0;
            int firstActive = -1;
            for (int i = 0; i < _lessonStore.lessons.Count; i++)
            {
                if (_lessonStore.lessons[i].isActive)
                {
                    activeCount++;
                    if (firstActive < 0) firstActive = i;
                }
            }

            if (activeCount == 0)
            {
                _lessonStore.lessons[0].isActive = true;
                changed = true;
            }
            else if (activeCount > 1)
            {
                for (int i = 0; i < _lessonStore.lessons.Count; i++)
                {
                    bool keep = (i == firstActive);
                    if (_lessonStore.lessons[i].isActive != keep)
                    {
                        _lessonStore.lessons[i].isActive = keep;
                        changed = true;
                    }
                }
            }

            return changed;
        }

        private string GenerateUniqueLessonId(string baseSlug)
        {
            if (string.IsNullOrWhiteSpace(baseSlug)) baseSlug = "lesson";
            string candidate = baseSlug;
            int suffix = 2;
            while (LessonIdExists(candidate))
            {
                candidate = baseSlug + "-" + suffix.ToString();
                suffix++;
            }
            return candidate;
        }

        private bool LessonIdExists(string id)
        {
            for (int i = 0; i < _lessonStore.lessons.Count; i++)
            {
                if (string.Equals(_lessonStore.lessons[i].id, id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static void NormalizeLessonChildren(Lesson lesson)
        {
            for (int i = 0; i < lesson.sections.Count; i++)
            {
                LessonSection sec = lesson.sections[i];
                if (string.IsNullOrWhiteSpace(sec.id))
                {
                    sec.id = "sec-" + (i + 1).ToString();
                }
            }
            for (int i = 0; i < lesson.faqs.Count; i++)
            {
                LessonFaq faq = lesson.faqs[i];
                if (string.IsNullOrWhiteSpace(faq.id))
                {
                    faq.id = "faq-" + (i + 1).ToString();
                }
            }
        }

        private void SaveLessons()
        {
            AtomicWriteBytes(_lessonsPath, JsonHelper.SerializeToBytes(_lessonStore));
        }

        private void SaveQuestions()
        {
            AtomicWriteBytes(_questionsPath, JsonHelper.SerializeToBytes(_questionStore));
        }

        private void SaveSettings()
        {
            AtomicWriteBytes(_settingsPath, JsonHelper.SerializeToBytes(_settings));
        }

        private static void AtomicWriteBytes(string targetPath, byte[] bytes)
        {
            string tempPath = targetPath + ".tmp." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(tempPath, bytes);
                File.Copy(tempPath, targetPath, true);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // Ignore cleanup errors on temp file
                }
            }
        }

        private static T CloneObject<T>(T obj)
        {
            byte[] bytes = JsonHelper.SerializeToBytes(obj);
            return JsonHelper.DeserializeFromBytes<T>(bytes);
        }
    }
}
