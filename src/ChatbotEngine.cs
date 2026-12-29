using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;

namespace BadmintonChatbot
{
    public class ChatbotEngine
    {
        private class CandidateItem
        {
            public string Kind; // "faq", "section", "comparison", "error", "summary"
            public string RefLabel;
            public string Title;
            public string Body;
            public string SourceType;
            public double Score;
            public int MatchedTokenCount;
            public string CombinedUnaccented;
            public SearchTokensResult PrimaryTokens;
            public SearchTokensResult SecondaryTokens;
            public SearchTokensResult DetailTokens;
            public List<string> KeywordPhrasesUnaccented;
        }

        private class GeneralTopic
        {
            public string RefLabel;
            public string Title;
            public string Answer;
            public List<string> Keywords;
            public List<string> Phrases;
        }

        private static readonly List<GeneralTopic> GeneralTopics = BuildGeneralTopics();

        public ChatbotEngine()
        {
        }

        public ChatAnswerResult Answer(string question, Lesson lesson, AppSettings effectiveSettings)
        {
            if (lesson == null)
            {
                lesson = DefaultSeed.CreateDefaultLesson();
            }
            lesson.EnsureDefaults();

            string trimmedQuestion = (question ?? "").Trim();
            if (string.IsNullOrEmpty(trimmedQuestion))
            {
                ChatAnswerResult emptyResult = new ChatAnswerResult();
                emptyResult.SourceType = "out_of_scope";
                emptyResult.Answer = BuildOutOfScopeAnswer(lesson);
                return emptyResult;
            }

            SearchTokensResult queryTokens = VietnameseText.Tokenize(trimmedQuestion);
            List<CandidateItem> candidates = BuildLessonCandidates(lesson);

            for (int i = 0; i < candidates.Count; i++)
            {
                ScoreLessonCandidate(queryTokens, candidates[i], lesson);
            }

            candidates.Sort(delegate(CandidateItem a, CandidateItem b)
            {
                return b.Score.CompareTo(a.Score);
            });

            CandidateItem best = candidates.Count > 0 ? candidates[0] : null;

            // Check general badminton topics ONLY when lesson match is weak or clearly outside lesson
            GeneralTopic bestGeneral = null;
            double bestGeneralScore = ScoreGeneralTopics(queryTokens, out bestGeneral);

            // Active/selected lesson ALWAYS outranks general_badminton when it has a solid match
            bool strongLessonMatch = best != null && best.Score >= 0.34 && best.MatchedTokenCount >= 1;
            bool moderateLessonMatch = best != null && best.Score >= 0.25 && best.MatchedTokenCount >= 2;

            // Guard against peripheral/incidental match when query clearly asks a general badminton topic
            // that is NOT the focus of the matched lesson item (while still letting custom lessons on that topic win!)
            if (best != null && bestGeneral != null && bestGeneralScore >= 0.55)
            {
                string lessonTitleUnacc = VietnameseText.RemoveDiacritics(VietnameseText.ToLowerVietnamese(lesson.title));
                string lessonSummaryUnacc = VietnameseText.RemoveDiacritics(VietnameseText.ToLowerVietnamese(lesson.summary));
                string bestTitleUnacc = VietnameseText.RemoveDiacritics(VietnameseText.ToLowerVietnamese(best.Title));
                string bestContentUnacc = VietnameseText.RemoveDiacritics(VietnameseText.ToLowerVietnamese(best.Title + " " + best.Body));

                int matchedDistinctPhraseCount = 0;
                int genuinelyCoveredPhraseCount = 0;
                bool titleOrSummaryCoversPhrase = false;

                for (int p = 0; p < bestGeneral.Phrases.Count; p++)
                {
                    string phrase = bestGeneral.Phrases[p];
                    if (queryTokens.NormalizedUnaccented.Contains(phrase))
                    {
                        matchedDistinctPhraseCount++;
                        bool inTitleOrSummary = lessonTitleUnacc.Contains(phrase) ||
                                                lessonSummaryUnacc.Contains(phrase) ||
                                                (bestTitleUnacc.Contains(phrase) && !IsIncidentalComparisonMention(bestTitleUnacc, phrase));
                        if (inTitleOrSummary)
                        {
                            titleOrSummaryCoversPhrase = true;
                        }
                        if (inTitleOrSummary || (bestContentUnacc.Contains(phrase) && !IsIncidentalComparisonMention(bestContentUnacc, phrase)))
                        {
                            genuinelyCoveredPhraseCount++;
                        }
                    }
                }

                bool queryHasServeContext =
                    queryTokens.NormalizedUnaccented.Contains("giao cau") ||
                    queryTokens.NormalizedUnaccented.Contains("cam vot") ||
                    queryTokens.NormalizedUnaccented.Contains("can vot") ||
                    queryTokens.NormalizedUnaccented.Contains("sat cuoi") ||
                    queryTokens.NormalizedUnaccented.Contains("that lung") ||
                    queryTokens.NormalizedUnaccented.Contains("1.15");

                bool allPhrasesCovered = matchedDistinctPhraseCount > 0 && genuinelyCoveredPhraseCount == matchedDistinctPhraseCount;

                if (matchedDistinctPhraseCount > 0 && !allPhrasesCovered && !titleOrSummaryCoversPhrase && !queryHasServeContext)
                {
                    strongLessonMatch = false;
                    moderateLessonMatch = false;
                }
            }

            ChatAnswerResult deterministic = new ChatAnswerResult();

            if (strongLessonMatch || moderateLessonMatch)
            {
                deterministic.SourceType = best.SourceType;
                deterministic.Answer = FormatLessonCandidateAnswer(best, lesson);
                deterministic.MatchedRefs = CollectTopRefs(candidates, 3, 0.22);
            }
            else if (bestGeneral != null && bestGeneralScore >= 0.30)
            {
                deterministic.SourceType = "general_badminton";
                deterministic.Answer = "Kiến thức cầu lông phổ thông (ngoài tài liệu bài học hiện tại):\n" + bestGeneral.Answer;
                deterministic.MatchedRefs.Add(bestGeneral.RefLabel);
            }
            else if (best != null && best.Score >= 0.18 && best.MatchedTokenCount >= 1 && IsLikelyRelatedToLesson(queryTokens, lesson))
            {
                deterministic.SourceType = best.SourceType;
                deterministic.Answer = FormatLessonCandidateAnswer(best, lesson);
                deterministic.MatchedRefs = CollectTopRefs(candidates, 3, 0.15);
            }
            else
            {
                deterministic.SourceType = "out_of_scope";
                deterministic.Answer = BuildOutOfScopeAnswer(lesson);
            }

            if (effectiveSettings != null && effectiveSettings.llmEnabled && !string.IsNullOrWhiteSpace(effectiveSettings.llmApiKey))
            {
                string llmReply = TryCallLlm(trimmedQuestion, lesson, candidates, effectiveSettings);
                if (!string.IsNullOrWhiteSpace(llmReply))
                {
                    ChatAnswerResult llmResult = new ChatAnswerResult();
                    llmResult.Answer = llmReply.Trim();
                    llmResult.SourceType = "llm_grounded";
                    llmResult.MatchedRefs = deterministic.MatchedRefs.Count > 0
                        ? deterministic.MatchedRefs
                        : CollectTopRefs(candidates, 3, 0.15);
                    return llmResult;
                }
            }

            return deterministic;
        }

        private static bool IsIncidentalComparisonMention(string text, string phrase)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(phrase)) return false;
            string[] prefixes = new string[] { "giong khi ", "giong nhu ", "khac voi ", "so voi " };
            int idx = 0;
            bool foundAny = false;
            while (idx < text.Length)
            {
                int pos = text.IndexOf(phrase, idx, StringComparison.Ordinal);
                if (pos < 0) break;
                foundAny = true;
                bool hasIncidentalPrefix = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    string p = prefixes[i];
                    if (pos >= p.Length && string.Compare(text, pos - p.Length, p, 0, p.Length, StringComparison.Ordinal) == 0)
                    {
                        hasIncidentalPrefix = true;
                        break;
                    }
                }
                if (!hasIncidentalPrefix)
                {
                    return false;
                }
                idx = pos + phrase.Length;
            }
            return foundAny;
        }

        private static List<CandidateItem> BuildLessonCandidates(Lesson lesson)
        {
            List<CandidateItem> list = new List<CandidateItem>();

            for (int i = 0; i < lesson.faqs.Count; i++)
            {
                LessonFaq faq = lesson.faqs[i];
                if (string.IsNullOrWhiteSpace(faq.question) && string.IsNullOrWhiteSpace(faq.answer)) continue;

                CandidateItem item = new CandidateItem();
                item.Kind = "faq";
                item.SourceType = "lesson_faq";
                item.RefLabel = string.IsNullOrWhiteSpace(faq.category)
                    ? string.Format("Hỏi đáp ({0})", string.IsNullOrWhiteSpace(faq.id) ? "FAQ" : faq.id)
                    : string.Format("{0} — {1}", faq.category, string.IsNullOrWhiteSpace(faq.id) ? "FAQ" : faq.id);
                item.Title = faq.question;
                item.Body = faq.answer;
                item.PrimaryTokens = VietnameseText.Tokenize(faq.question);

                string kwJoined = string.Join(" ", faq.keywords.ToArray());
                item.SecondaryTokens = VietnameseText.Tokenize(kwJoined);
                item.DetailTokens = VietnameseText.Tokenize(faq.answer);

                item.KeywordPhrasesUnaccented = new List<string>();
                for (int k = 0; k < faq.keywords.Count; k++)
                {
                    string kwNorm = VietnameseText.Tokenize(faq.keywords[k]).NormalizedUnaccented;
                    if (!string.IsNullOrWhiteSpace(kwNorm))
                    {
                        item.KeywordPhrasesUnaccented.Add(kwNorm);
                    }
                }

                item.CombinedUnaccented = VietnameseText.RemoveDiacritics(
                    VietnameseText.ToLowerVietnamese(faq.question + " " + kwJoined + " " + faq.answer));
                list.Add(item);
            }

            for (int i = 0; i < lesson.sections.Count; i++)
            {
                LessonSection sec = lesson.sections[i];
                if (string.IsNullOrWhiteSpace(sec.title) && string.IsNullOrWhiteSpace(sec.content)) continue;

                CandidateItem item = new CandidateItem();
                item.Kind = "section";
                item.SourceType = "lesson_content";
                item.RefLabel = string.IsNullOrWhiteSpace(sec.code)
                    ? sec.title
                    : string.Format("Mục {0}: {1}", sec.code, sec.title);
                item.Title = sec.title;

                StringBuilder bodySb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(sec.content))
                {
                    bodySb.Append(sec.content.Trim());
                }
                if (sec.keyPoints != null && sec.keyPoints.Count > 0)
                {
                    if (bodySb.Length > 0) bodySb.Append("\n");
                    bodySb.Append("Ý trọng tâm:");
                    for (int p = 0; p < sec.keyPoints.Count; p++)
                    {
                        if (!string.IsNullOrWhiteSpace(sec.keyPoints[p]))
                        {
                            bodySb.Append("\n- ").Append(sec.keyPoints[p].Trim());
                        }
                    }
                }
                item.Body = bodySb.ToString();

                item.PrimaryTokens = VietnameseText.Tokenize(sec.code + " " + sec.title);
                string kpJoined = sec.keyPoints != null ? string.Join(" ", sec.keyPoints.ToArray()) : "";
                item.SecondaryTokens = VietnameseText.Tokenize(kpJoined);
                item.DetailTokens = VietnameseText.Tokenize(sec.content);
                item.KeywordPhrasesUnaccented = new List<string>();
                item.CombinedUnaccented = VietnameseText.RemoveDiacritics(
                    VietnameseText.ToLowerVietnamese(sec.code + " " + sec.title + " " + kpJoined + " " + sec.content));
                list.Add(item);
            }

            if (lesson.comparisons != null && lesson.comparisons.Count > 0)
            {
                for (int i = 0; i < lesson.comparisons.Count; i++)
                {
                    LessonComparisonRow row = lesson.comparisons[i];
                    CandidateItem item = new CandidateItem();
                    item.Kind = "comparison";
                    item.SourceType = "lesson_content";
                    item.RefLabel = string.Format("Bảng so sánh: {0}", row.criterion);
                    item.Title = string.Format("So sánh {0} giữa {1} và {2}", row.criterion, row.leftLabel, row.rightLabel);
                    item.Body = string.Format("- {0}: {1}\n- {2}: {3}", row.leftLabel, row.leftValue, row.rightLabel, row.rightValue);
                    item.PrimaryTokens = VietnameseText.Tokenize("so sanh " + row.criterion + " " + row.leftLabel + " " + row.rightLabel);
                    item.SecondaryTokens = VietnameseText.Tokenize(row.leftValue + " " + row.rightValue);
                    item.DetailTokens = item.SecondaryTokens;
                    item.KeywordPhrasesUnaccented = new List<string>();
                    item.CombinedUnaccented = VietnameseText.RemoveDiacritics(
                        VietnameseText.ToLowerVietnamese(item.Title + " " + row.leftValue + " " + row.rightValue));
                    list.Add(item);
                }

                // Also add a combined comparison table candidate for broad "so sánh trái tay và thuận tay" queries
                StringBuilder allComp = new StringBuilder();
                for (int i = 0; i < lesson.comparisons.Count; i++)
                {
                    LessonComparisonRow row = lesson.comparisons[i];
                    allComp.AppendFormat("- {0}: {1} ({2}) | {3} ({4})\n",
                        row.criterion, row.leftLabel, row.leftValue, row.rightLabel, row.rightValue);
                }
                CandidateItem tableItem = new CandidateItem();
                tableItem.Kind = "comparison";
                tableItem.SourceType = "lesson_content";
                tableItem.RefLabel = "Bảng 1: So sánh kĩ thuật";
                tableItem.Title = "So sánh kĩ thuật giao cầu trái tay và giao cầu thuận tay";
                tableItem.Body = allComp.ToString().Trim();
                tableItem.PrimaryTokens = VietnameseText.Tokenize("so sanh khac nhau giua giao cau trai tay va thuan tay bang so sanh");
                tableItem.SecondaryTokens = VietnameseText.Tokenize(tableItem.Body);
                tableItem.DetailTokens = tableItem.SecondaryTokens;
                tableItem.KeywordPhrasesUnaccented = new List<string> { "so sanh", "khac nhau" };
                tableItem.CombinedUnaccented = VietnameseText.RemoveDiacritics(VietnameseText.ToLowerVietnamese(tableItem.Title + " " + tableItem.Body));
                list.Add(tableItem);
            }

            if (lesson.commonErrors != null && lesson.commonErrors.Count > 0)
            {
                for (int i = 0; i < lesson.commonErrors.Count; i++)
                {
                    LessonErrorRow err = lesson.commonErrors[i];
                    CandidateItem item = new CandidateItem();
                    item.Kind = "error";
                    item.SourceType = "lesson_content";
                    item.RefLabel = string.Format("Lỗi thường gặp: {0}", err.error);
                    item.Title = err.error;
                    item.Body = string.Format("Nguyên nhân: {0}\nCách khắc phục: {1}", err.cause, err.fix);
                    item.PrimaryTokens = VietnameseText.Tokenize("loi sai khac phuc " + err.error);
                    item.SecondaryTokens = VietnameseText.Tokenize(err.cause);
                    item.DetailTokens = VietnameseText.Tokenize(err.fix);
                    item.KeywordPhrasesUnaccented = new List<string>();
                    item.CombinedUnaccented = VietnameseText.RemoveDiacritics(
                        VietnameseText.ToLowerVietnamese(err.error + " " + err.cause + " " + err.fix));
                    list.Add(item);
                }
            }

            if (!string.IsNullOrWhiteSpace(lesson.summary) || !string.IsNullOrWhiteSpace(lesson.title))
            {
                CandidateItem sumItem = new CandidateItem();
                sumItem.Kind = "summary";
                sumItem.SourceType = "lesson_content";
                sumItem.RefLabel = string.Format("Tổng quan bài học: {0}", lesson.title);
                sumItem.Title = lesson.title;
                sumItem.Body = string.IsNullOrWhiteSpace(lesson.summary)
                    ? BuildSectionSummaryFallback(lesson)
                    : lesson.summary;
                sumItem.PrimaryTokens = VietnameseText.Tokenize(lesson.title + " " + lesson.subject);
                sumItem.SecondaryTokens = VietnameseText.Tokenize(lesson.summary);
                sumItem.DetailTokens = sumItem.SecondaryTokens;
                sumItem.KeywordPhrasesUnaccented = new List<string>();
                sumItem.CombinedUnaccented = VietnameseText.RemoveDiacritics(
                    VietnameseText.ToLowerVietnamese(lesson.title + " " + lesson.subject + " " + lesson.summary));
                list.Add(sumItem);
            }

            return list;
        }

        private static string BuildSectionSummaryFallback(Lesson lesson)
        {
            if (lesson.sections != null && lesson.sections.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                int count = Math.Min(3, lesson.sections.Count);
                for (int i = 0; i < count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(lesson.sections[i].content))
                    {
                        if (sb.Length > 0) sb.Append("\n");
                        sb.Append(lesson.sections[i].title).Append(": ").Append(lesson.sections[i].content);
                    }
                }
                return sb.ToString();
            }
            return lesson.title;
        }

        private static void ScoreLessonCandidate(SearchTokensResult q, CandidateItem c, Lesson lesson)
        {
            if (q.UnaccentedTokens.Count == 0)
            {
                c.Score = 0;
                return;
            }

            int matched1, matched2, matched3;
            double s1 = ComputeFieldScore(q, c.PrimaryTokens, out matched1);
            double s2 = ComputeFieldScore(q, c.SecondaryTokens, out matched2);
            double s3 = ComputeFieldScore(q, c.DetailTokens, out matched3);

            double weighted;
            if (c.Kind == "faq")
            {
                // question 3.0x, keywords 2.5x, answer 1.0x
                double denom = 3.0 + (c.SecondaryTokens.UnaccentedTokens.Count > 0 ? 2.5 : 0.0) + (c.DetailTokens.UnaccentedTokens.Count > 0 ? 1.0 : 0.0);
                weighted = (s1 * 3.0 + s2 * 2.5 + s3 * 1.0) / (denom / 2.2);
                if (s1 > 0.6) weighted += 0.15;
            }
            else if (c.Kind == "section")
            {
                // title 2.5x, keyPoints 2.0x, content 1.5x
                double hasKp = c.SecondaryTokens.UnaccentedTokens.Count > 0 ? 2.0 : 0.0;
                double denom = 2.5 + hasKp + 1.5;
                weighted = (s1 * 2.5 + s2 * 2.0 + s3 * 1.5) / (denom / 2.0);
                double bestSub = Math.Max(s1, s2);
                if (bestSub > weighted)
                {
                    weighted = weighted * 0.55 + bestSub * 0.50;
                }
            }
            else
            {
                weighted = (s1 * 2.4 + s2 * 1.6 + s3 * 1.2) / 2.6;
            }

            // Keyword phrase bonus
            int kwHits = 0;
            for (int k = 0; k < c.KeywordPhrasesUnaccented.Count; k++)
            {
                string kw = c.KeywordPhrasesUnaccented[k];
                if (kw.Length >= 3 && q.NormalizedUnaccented.Contains(kw))
                {
                    kwHits++;
                }
            }
            if (kwHits > 0)
            {
                weighted += Math.Min(0.45, kwHits * 0.22);
            }

            // Substring / exact phrase bonus
            if (q.UnaccentedTokens.Count >= 2 && c.PrimaryTokens.NormalizedUnaccented.Contains(q.NormalizedUnaccented))
            {
                weighted += 0.40;
            }
            else if (q.UnaccentedTokens.Count >= 3 && c.CombinedUnaccented.Contains(q.NormalizedUnaccented))
            {
                weighted += 0.25;
            }

            // Apply live-text intent disambiguation
            weighted += ComputeDisambiguationAdjustment(q, c);

            c.Score = weighted;
            c.MatchedTokenCount = Math.Max(matched1, Math.Max(matched2, matched3));
        }

        private static double ComputeFieldScore(SearchTokensResult q, SearchTokensResult f, out int matchedUniqueCount)
        {
            matchedUniqueCount = 0;
            if (f == null || f.UnaccentedTokens.Count == 0 || q.UnaccentedTokens.Count == 0)
            {
                return 0.0;
            }

            bool queryHasDiacritics = !string.Equals(q.NormalizedAccented, q.NormalizedUnaccented, StringComparison.Ordinal);
            double accWeight = queryHasDiacritics ? 0.60 : 0.0;
            double unaccWeight = queryHasDiacritics ? 0.40 : 1.0;

            int accHits = 0;
            if (queryHasDiacritics)
            {
                foreach (string tok in q.AccentedTokenSet)
                {
                    if (f.AccentedTokenSet.Contains(tok)) accHits++;
                }
            }

            int unaccHits = 0;
            foreach (string tok in q.UnaccentedTokenSet)
            {
                if (f.UnaccentedTokenSet.Contains(tok))
                {
                    unaccHits++;
                    matchedUniqueCount++;
                }
            }

            double accRecall = queryHasDiacritics ? (double)accHits / q.AccentedTokenSet.Count : 0.0;
            double unaccRecall = (double)unaccHits / q.UnaccentedTokenSet.Count;
            double tokenRecall = accWeight * accRecall + unaccWeight * unaccRecall;

            double accPrecision = queryHasDiacritics ? (double)accHits / Math.Max(1, f.AccentedTokenSet.Count) : 0.0;
            double unaccPrecision = (double)unaccHits / Math.Max(1, f.UnaccentedTokenSet.Count);
            double tokenPrecision = accWeight * accPrecision + unaccWeight * unaccPrecision;

            double bigramScore = 0.0;
            if (q.UnaccentedBigrams.Count > 0)
            {
                int accBi = 0;
                if (queryHasDiacritics)
                {
                    foreach (string bg in q.AccentedBigrams)
                    {
                        if (f.AccentedBigrams.Contains(bg)) accBi++;
                    }
                }
                int unaccBi = 0;
                foreach (string bg in q.UnaccentedBigrams)
                {
                    if (f.UnaccentedBigrams.Contains(bg)) unaccBi++;
                }
                double accBiRecall = (queryHasDiacritics && q.AccentedBigrams.Count > 0) ? (double)accBi / q.AccentedBigrams.Count : 0.0;
                double unaccBiRecall = (double)unaccBi / q.UnaccentedBigrams.Count;
                bigramScore = accWeight * accBiRecall + unaccWeight * unaccBiRecall;
            }

            return tokenRecall * 0.72 + tokenPrecision * 0.13 + bigramScore * 0.30;
        }

        private static double ComputeDisambiguationAdjustment(SearchTokensResult q, CandidateItem c)
        {
            string qu = q.NormalizedUnaccented;
            string cu = c.CombinedUnaccented;
            double adj = 0.0;

            // Disambiguation 1: Q8 (net cord / let / cham mep luoi) vs Q9 (air-shot / danh truot / danh hut)
            bool qIsNetCord = qu.Contains("cham mep") || qu.Contains("mep luoi") || qu.Contains("cham luoi") ||
                              System.Text.RegularExpressions.Regex.IsMatch(qu, @"\blet\b") ||
                              qu.Contains("roi vao dung o") || qu.Contains("vao dung o");
            bool qIsAirShot = qu.Contains("danh truot") || qu.Contains("danh hut") || qu.Contains("khong cham cau") ||
                              qu.Contains("truot hoan toan") || qu.Contains("hut cau");

            bool cIsNetCord = cu.Contains("cham mep") || cu.Contains("mep luoi") ||
                              System.Text.RegularExpressions.Regex.IsMatch(cu, @"\blet\b");
            bool cIsAirShot = cu.Contains("danh truot") || cu.Contains("danh hut") || cu.Contains("khong cham cau");

            if (qIsNetCord && !qIsAirShot)
            {
                if (cIsNetCord && !cIsAirShot) adj += 0.45;
                else if (cIsAirShot) adj -= 0.45;
            }
            else if (qIsAirShot && !qIsNetCord)
            {
                if (cIsAirShot && !cIsNetCord) adj += 0.45;
                else if (cIsNetCord) adj -= 0.45;
            }

            // Disambiguation 2: Q1 (stance rationale: why right foot forward vs forehand left foot) vs Q7 (heel raise / kieng got rule)
            bool qIsHeelRule = qu.Contains("kieng got") || qu.Contains("nhac chan") || qu.Contains("loi chan") ||
                               qu.Contains("mui ban chan") || qu.Contains("keo le");
            bool qIsStanceWhy = (qu.Contains("tai sao") || qu.Contains("vi sao")) &&
                                (qu.Contains("chan trai truoc") || qu.Contains("chan phai truoc") || qu.Contains("thuan tay"));

            bool cIsHeelRule = cu.Contains("kieng got") && (cu.Contains("nhac chan") || cu.Contains("mui ban chan") || cu.Contains("hop le"));
            bool cIsStanceWhy = (cu.Contains("chan trai truoc") && cu.Contains("chan phai truoc")) ||
                                (cu.Contains("mo khong gian") && cu.Contains("bat luoi"));

            if (qIsHeelRule && !qIsStanceWhy)
            {
                if (cIsHeelRule && !cIsStanceWhy) adj += 0.45;
                else if (cIsStanceWhy) adj -= 0.35;
            }
            else if (qIsStanceWhy && !qIsHeelRule)
            {
                if (cIsStanceWhy) adj += 0.45;
                else if (cIsHeelRule) adj -= 0.35;
            }

            // Disambiguation 2b: Standing / foot position query ("dung chan nao", "vi tri chan", "tu the chuan bi")
            bool qIsFootStance = (qu.Contains("chan nao") || qu.Contains("vi tri chan") || qu.Contains("dung chan") ||
                                  qu.Contains("tu the chuan bi") || System.Text.RegularExpressions.Regex.IsMatch(qu, @"\bttcb\b") ||
                                  qu.Contains("trong tam")) &&
                                 !qIsHeelRule && !qu.Contains("thuan tay trai") && !qu.Contains("tay trai");
            if (qIsFootStance && !qIsStanceWhy)
            {
                bool cIsStanceSection = cu.Contains("chan phai") &&
                                        (cu.Contains("dung truoc") || cu.Contains("trong luong") || cu.Contains("tu the chuan bi") || cu.Contains("1.2.2")) &&
                                        !cu.Contains("doi xung nguoc lai");
                bool cIsLeftHandedFaq = cu.Contains("thuan tay trai") && cu.Contains("doi xung");
                bool cIsFaq11 = cu.Contains("danh don") && (cu.Contains("cao sau") || cu.Contains("khong bat buoc"));
                bool queryAsksSingles = qu.Contains("danh don") || qu.Contains("bat buoc") || qu.Contains("cao sau");

                if (cIsStanceSection)
                {
                    adj += 0.80;
                }
                else if (cIsStanceWhy && !qu.Contains("tai sao") && !qu.Contains("vi sao") && !qu.Contains("thuan tay"))
                {
                    adj -= 0.45;
                }
                else if (cIsLeftHandedFaq)
                {
                    adj -= 0.40;
                }
                else if (cIsFaq11 && !queryAsksSingles)
                {
                    adj -= 0.90;
                }
            }

            // Disambiguation 3: Q2 left-handed symmetry
            if (qu.Contains("thuan tay trai") && !qu.Contains("giao cau thuan tay"))
            {
                if (cu.Contains("thuan tay trai") && (cu.Contains("doi xung") || cu.Contains("chan trai"))) adj += 0.35;
            }

            // Disambiguation 4: Q6 height rule (1.15m / waist / chest / BWF)
            if (qu.Contains("1.15") || qu.Contains("that lung") || qu.Contains("ngang nguc") || qu.Contains("xuong suon"))
            {
                if (cu.Contains("1.15") && (cu.Contains("that lung") || cu.Contains("ngang nguc"))) adj += 0.30;
            }

            // Disambiguation 5: Q10 flick serve
            if (qu.Contains("bung co tay") || qu.Contains("hat bong") || qu.Contains("flick"))
            {
                if (cu.Contains("bung co tay") || cu.Contains("hat bong") || cu.Contains("flick")) adj += 0.35;
            }

            // Disambiguation 6: Q11 singles backhand serve vs Q12 attacked at net vs Section 1.4 court dimensions
            bool qIsCourtDims = !qIsNetCord && !qIsAirShot &&
                                (qu.Contains("chieu rong") || qu.Contains("khoang cach") || qu.Contains("pham vi") ||
                                 qu.Contains("kich thuoc") || qu.Contains("o giao cau") ||
                                 qu.Contains("1.98") || qu.Contains("5.18") || qu.Contains("6.1") || qu.Contains("0.76") ||
                                 qu.Contains("bien doc") || qu.Contains("bien ngang") ||
                                 qu.Contains("duong giao cau gan") || qu.Contains("duong giao cau xa") ||
                                 ((qu.Contains("khac nhau") || qu.Contains("so sanh")) && qu.Contains("danh don") && qu.Contains("danh doi")));
            if (qIsCourtDims)
            {
                bool cCoversCourtDims = cu.Contains("1.98") || cu.Contains("5.18") || cu.Contains("6.1") ||
                                        cu.Contains("0.76") || cu.Contains("pham vi san");
                bool cIsFaq11Only = cu.Contains("danh don") && (cu.Contains("cao sau") || cu.Contains("khong bat buoc")) &&
                                    !cu.Contains("5.18") && !cu.Contains("1.98");
                if (cCoversCourtDims)
                {
                    adj += 0.35;
                }
                else if (cIsFaq11Only)
                {
                    adj -= 0.35;
                }
            }
            if (qu.Contains("danh don") && !qIsCourtDims && !qu.Contains("doi thu") && !qu.Contains("bi vo"))
            {
                if (cu.Contains("danh don") && cu.Contains("cao sau")) adj += 0.35;
            }
            if (qu.Contains("bi vo") || qu.Contains("dap ngay tren luoi") || System.Text.RegularExpressions.Regex.IsMatch(qu, @"\bchu t\b"))
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(cu, @"\bvo\b") &&
                    System.Text.RegularExpressions.Regex.IsMatch(cu, @"\bchu t\b"))
                {
                    adj += 0.35;
                }
            }

            return adj;
        }

        private static double ScoreGeneralTopics(SearchTokensResult q, out GeneralTopic bestTopic)
        {
            bestTopic = null;
            double bestScore = 0.0;

            for (int i = 0; i < GeneralTopics.Count; i++)
            {
                GeneralTopic topic = GeneralTopics[i];
                double score = 0.0;

                for (int p = 0; p < topic.Phrases.Count; p++)
                {
                    if (q.NormalizedUnaccented.Contains(topic.Phrases[p]))
                    {
                        score += 0.45;
                    }
                }

                int kwHits = 0;
                for (int k = 0; k < topic.Keywords.Count; k++)
                {
                    if (q.UnaccentedTokenSet.Contains(topic.Keywords[k]))
                    {
                        kwHits++;
                    }
                }

                if (q.UnaccentedTokenSet.Count > 0 && kwHits > 0)
                {
                    score += ((double)kwHits / q.UnaccentedTokenSet.Count) * 0.65;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTopic = topic;
                }
            }

            return bestScore;
        }

        private static bool IsLikelyRelatedToLesson(SearchTokensResult q, Lesson lesson)
        {
            string lessonText = VietnameseText.RemoveDiacritics(
                VietnameseText.ToLowerVietnamese(lesson.title + " " + lesson.subject + " " + lesson.summary));
            int hits = 0;
            foreach (string tok in q.UnaccentedTokenSet)
            {
                if (tok.Length >= 3 && lessonText.Contains(tok))
                {
                    hits++;
                }
            }
            return hits >= 1;
        }

        private static string FormatLessonCandidateAnswer(CandidateItem c, Lesson lesson)
        {
            if (c.Kind == "faq")
            {
                return string.Format("{0}\n\n(Nguồn: {1} — {2})", c.Body, lesson.title, c.RefLabel);
            }
            return string.Format("{0}:\n{1}\n\n(Nguồn: {2} — {3})", c.Title, c.Body, lesson.title, c.RefLabel);
        }

        private static List<string> CollectTopRefs(List<CandidateItem> sorted, int maxCount, double minScore)
        {
            List<string> refs = new List<string>();
            for (int i = 0; i < sorted.Count && refs.Count < maxCount; i++)
            {
                if (sorted[i].Score >= minScore && !refs.Contains(sorted[i].RefLabel))
                {
                    refs.Add(sorted[i].RefLabel);
                }
            }
            return refs;
        }

        private static string BuildOutOfScopeAnswer(Lesson lesson)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendFormat(
                "Xin lỗi em, trợ lý hiện chỉ hỗ trợ giải đáp kiến thức môn Giáo dục thể chất 10 — Cầu lông (bài học hiện hành: \"{0}\") và kiến thức cầu lông phổ thông.\n\n",
                lesson.title);
            sb.Append("Em có thể hỏi về một số nội dung trọng tâm của bài học như:\n");

            int listed = 0;
            if (lesson.sections != null)
            {
                for (int i = 0; i < lesson.sections.Count && listed < 3; i++)
                {
                    LessonSection sec = lesson.sections[i];
                    if (!string.IsNullOrWhiteSpace(sec.title))
                    {
                        sb.AppendFormat("- {0}\n", sec.title);
                        listed++;
                    }
                }
            }
            if (listed < 4 && lesson.faqs != null && lesson.faqs.Count > 0)
            {
                sb.AppendFormat("- {0}\n", lesson.faqs[0].question);
            }
            if (listed == 0)
            {
                sb.Append("- Luật giao cầu, tư thế chuẩn bị, hoặc cách tính điểm cầu lông 21 điểm.\n");
            }
            return sb.ToString().Trim();
        }

        private static string TryCallLlm(string question, Lesson lesson, List<CandidateItem> rankedCandidates, AppSettings settings)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                StringBuilder contextSb = new StringBuilder();
                contextSb.AppendFormat("Bài học hiện hành: {0}\n", lesson.title);
                if (!string.IsNullOrWhiteSpace(lesson.summary))
                {
                    contextSb.AppendFormat("Tóm tắt: {0}\n", lesson.summary);
                }
                int limit = Math.Min(3, rankedCandidates.Count);
                for (int i = 0; i < limit; i++)
                {
                    CandidateItem c = rankedCandidates[i];
                    contextSb.AppendFormat("\n[{0}] {1}\n{2}\n", c.RefLabel, c.Title, c.Body);
                }

                LlmChatRequest reqObj = new LlmChatRequest();
                reqObj.model = string.IsNullOrWhiteSpace(settings.llmModel) ? AppSettings.DefaultLlmModel : settings.llmModel;
                reqObj.temperature = 0.2;
                reqObj.max_tokens = 600;
                reqObj.messages = new List<LlmMessage>
                {
                    new LlmMessage(
                        "system",
                        "Bạn là trợ lý ảo môn Giáo dục thể chất 10 (nội dung Cầu lông). Hãy trả lời ngắn gọn, chính xác bằng tiếng Việt, ưu tiên bám sát tài liệu bài học được cung cấp và không mâu thuẫn với tài liệu đó."
                    ),
                    new LlmMessage(
                        "user",
                        string.Format("Tài liệu tham khảo:\n{0}\n\nCâu hỏi của học sinh: {1}", contextSb.ToString(), question)
                    )
                };

                byte[] payload = JsonHelper.SerializeToBytes(reqObj);
                string url = string.IsNullOrWhiteSpace(settings.llmBaseUrl) ? AppSettings.DefaultLlmBaseUrl : settings.llmBaseUrl;
                HttpWebRequest httpReq = (HttpWebRequest)WebRequest.Create(url);
                httpReq.Method = "POST";
                httpReq.ContentType = "application/json; charset=utf-8";
                httpReq.Headers["Authorization"] = "Bearer " + settings.llmApiKey;
                httpReq.Timeout = 8000;
                httpReq.ReadWriteTimeout = 8000;
                httpReq.ContentLength = payload.Length;

                using (Stream reqStream = httpReq.GetRequestStream())
                {
                    reqStream.Write(payload, 0, payload.Length);
                }

                using (HttpWebResponse resp = (HttpWebResponse)httpReq.GetResponse())
                using (Stream respStream = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    if (respStream == null) return null;
                    byte[] buffer = new byte[4096];
                    int read;
                    while ((read = respStream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        ms.Write(buffer, 0, read);
                    }
                    LlmChatResponse llmResp = JsonHelper.DeserializeFromBytes<LlmChatResponse>(ms.ToArray());
                    if (llmResp != null && llmResp.choices != null && llmResp.choices.Count > 0 && llmResp.choices[0].message != null)
                    {
                        return llmResp.choices[0].message.content;
                    }
                }
            }
            catch
            {
                // Silent fallback to deterministic local answer
            }
            return null;
        }

        private static List<GeneralTopic> BuildGeneralTopics()
        {
            List<GeneralTopic> topics = new List<GeneralTopic>();

            GeneralTopic scoring = new GeneralTopic();
            scoring.RefLabel = "Cầu lông phổ thông: Cách tính điểm 21 điểm";
            scoring.Title = "Cách tính điểm trong thi đấu cầu lông (hệ 21 điểm)";
            scoring.Answer = "Trong luật cầu lông BWF hiện hành, mỗi trận đấu gồm 3 ván (set), bên nào thắng 2 ván trước sẽ thắng trận:\n" +
                             "- Mỗi ván đấu tính đến 21 điểm theo thể thức tính điểm trực tiếp (rally point: bên thắng pha cầu được cộng 1 điểm và giành quyền giao cầu).\n" +
                             "- Nếu hòa 20–20, bên nào dẫn trước cách biệt 2 điểm sẽ thắng (ví dụ 22–20).\n" +
                             "- Nếu hòa đến 29–29, bên nào ghi điểm thứ 30 trước sẽ thắng ván đó (điểm tối đa là 30).\n" +
                             "- VĐV đứng giao cầu ở ô phải khi điểm của mình chẵn (0, 2, 4...) và ô trái khi điểm lẻ (1, 3, 5...).";
            scoring.Keywords = new List<string> { "21", "diem", "tinh", "set", "van", "luat", "30", "20", "cach" };
            scoring.Phrases = new List<string> { "21 diem", "tinh diem", "cach tinh diem", "may set", "bao nhieu diem", "30 diem" };
            topics.Add(scoring);

            GeneralTopic smash = new GeneralTopic();
            smash.RefLabel = "Cầu lông phổ thông: Kĩ thuật đập cầu (Smash)";
            smash.Title = "Kĩ thuật đập cầu (Smash)";
            smash.Answer = "Đập cầu (smash) là kĩ thuật tấn công chủ lực đưa cầu đi nhanh và cắm xuống phần sân đối phương:\n" +
                           "- Tư thế chuẩn bị: Đứng chân trước chân sau (người thuận tay phải đứng chân trái trước), xoay hông – vai về bên thuận tay, nâng tay trái giữ thăng bằng và định hướng theo cầu.\n" +
                           "- Thực hiện: Khi cầu rơi tới điểm cao nhất phía trước trán, đạp chân sau xoay hông – vai, vung cẳng tay nhanh kết hợp gập mạnh cổ tay đánh dứt khoát vào đế cầu từ trên xuống.\n" +
                           "- Cầm vợt: Cầm vợt thuận tay, thả lỏng các ngón tay trước khi chạm cầu và siết nhanh lúc phát lực để tăng tốc độ đầu vợt.";
            smash.Keywords = new List<string> { "dap", "smash", "tan", "cong", "ki", "thuat", "cam", "cau" };
            smash.Phrases = new List<string> { "dap cau", "smash", "ki thuat dap" };
            topics.Add(smash);

            GeneralTopic clear = new GeneralTopic();
            clear.RefLabel = "Cầu lông phổ thông: Kĩ thuật phông cầu (Clear)";
            clear.Title = "Kĩ thuật phông cầu cao sâu (Clear)";
            clear.Answer = "Phông cầu (đánh cầu cao sâu / clear) là kĩ thuật đưa cầu bay cao và sâu về sát đường biên ngang cuối sân đối phương để đẩy đối thủ lùi sâu hoặc lấy lại thời gian hồi phục vị trí:\n" +
                           "- Điểm tiếp xúc cầu ở tầm cao phía trên đầu và hơi chếch về trước.\n" +
                           "- Phối hợp xoay vai, duỗi thẳng khuỷu tay và vung nhanh cổ tay đánh cầu đi theo quỹ đạo vòng cung cao, rơi gần biên cuối sân.";
            clear.Keywords = new List<string> { "phong", "lop", "clear", "cao", "sau", "cuoi", "san" };
            clear.Phrases = new List<string> { "phong cau", "lop cau", "danh cao sau" };
            topics.Add(clear);

            GeneralTopic drop = new GeneralTopic();
            drop.RefLabel = "Cầu lông phổ thông: Kĩ thuật bỏ nhỏ / gài lưới";
            drop.Title = "Kĩ thuật bỏ nhỏ (Drop shot / gài lưới)";
            drop.Answer = "Bỏ nhỏ (drop shot / gài lưới) là kĩ thuật điều cầu rơi sát lưới bên phần sân đối phương nhằm kéo đối thủ lên lưới và phá nhịp di chuyển:\n" +
                          "- Thực hiện động tác chuẩn bị gần giống phông cầu hoặc đập cầu để giấu ý đồ, nhưng tại thời điểm chạm cầu chỉ dùng lực nhẹ cổ tay và các ngón tay cắt hoặc đẩy nhẹ cho cầu qua sát mép lưới.\n" +
                          "- Sau khi bỏ nhỏ, cần nhanh chóng thu vợt lên cao sẵn sàng bắt lưới nếu đối thủ trả cầu bổng hoặc bỏ nhỏ lại.";
            drop.Keywords = new List<string> { "bo", "nho", "gai", "luoi", "drop", "shot", "cat", "cau" };
            drop.Phrases = new List<string> { "bo nho", "gai luoi", "drop shot", "chat cau" };
            topics.Add(drop);

            GeneralTopic doubles = new GeneralTopic();
            doubles.RefLabel = "Cầu lông phổ thông: Đánh đơn, đánh đôi & kích thước sân";
            doubles.Title = "Kiến thức cơ bản về đánh đôi và sân cầu lông";
            doubles.Answer = "Một số quy định phổ thông về đánh đôi và sân cầu lông:\n" +
                             "- Chiều cao lưới tiêu chuẩn: 1,55 m ở hai cột lưới và 1,524 m ở chính giữa lưới.\n" +
                             "- Kích thước sân: dài 13,40 m; rộng 5,18 m khi đánh đơn và rộng 6,10 m khi đánh đôi.\n" +
                             "- Trong đánh đôi, đội hình phổ biến là trước – sau khi tấn công (một người giữ lưới, một người đập cầu phía sau) và đứng song song hai bên khi phòng thủ; chỉ giao cầu 1 lượt cho mỗi bên và đổi ô đứng của chính người giao khi ghi điểm.";
            doubles.Keywords = new List<string> { "danh", "doi", "don", "san", "luoi", "chieu", "cao", "kich", "thuoc", "doi", "hinh" };
            doubles.Phrases = new List<string> { "chieu cao luoi", "kich thuoc san", "doi hinh danh doi", "doi hinh" };
            topics.Add(doubles);

            GeneralTopic warmup = new GeneralTopic();
            warmup.RefLabel = "Cầu lông phổ thông: Khởi động & an toàn tập luyện";
            warmup.Title = "Khởi động và an toàn khi tập luyện cầu lông";
            warmup.Answer = "Trước khi tập hoặc thi đấu cầu lông cần khởi động kỹ 10–15 phút để phòng tránh chấn thương:\n" +
                            "- Khởi động chung: chạy nhẹ quanh sân, xoay kỹ các khớp cổ tay, khuỷu tay, vai, hông, gối và cổ chân.\n" +
                            "- Khởi động chuyên môn: tập bước di chuyển ngang, bước tiến lùi bắt lưới và đánh cầu nhẹ qua lại với bạn tập trước khi đập cầu hoặc giao cầu cường độ cao.\n" +
                            "- Mang giày thể thao đế bám sân, kiểm tra không gian xung quanh khi vung vợt để đảm bảo an toàn.";
            warmup.Keywords = new List<string> { "khoi", "dong", "chan", "thuong", "an", "toan", "gian", "co", "lam", "nong" };
            warmup.Phrases = new List<string> { "khoi dong", "chan thuong", "an toan", "gian co" };
            topics.Add(warmup);

            GeneralTopic forehandGrip = new GeneralTopic();
            forehandGrip.RefLabel = "Cầu lông phổ thông: Cầm vợt thuận tay & giao cầu thuận tay";
            forehandGrip.Title = "Cầm vợt thuận tay cơ bản";
            forehandGrip.Answer = "Cách cầm vợt thuận tay cơ bản (kiểu bắt tay / V-grip):\n" +
                                  "- Đặt cạnh khung vợt vuông góc với mặt sân, dùng tay thuận nắm lấy cán vợt như đang bắt tay, ngón cái và ngón trỏ tạo thành hình chữ V dọc theo cạnh vát của cán vợt.\n" +
                                  "- Ba ngón còn lại nắm tự nhiên, giữ khoảng trống nhỏ ở lòng bàn tay để cổ tay linh hoạt khi đánh thuận tay hoặc giao cầu thuận tay cao sâu.";
            forehandGrip.Keywords = new List<string> { "cam", "vot", "thuan", "tay", "co", "ban", "v-grip" };
            forehandGrip.Phrases = new List<string> { "cam vot thuan tay", "cam vot co ban", "giao cau thuan tay" };
            topics.Add(forehandGrip);

            return topics;
        }
    }
}
