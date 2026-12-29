using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BadmintonChatbot
{
    public class SearchTokensResult
    {
        public string NormalizedAccented { get; set; }
        public string NormalizedUnaccented { get; set; }
        public List<string> AccentedTokens { get; set; }
        public List<string> UnaccentedTokens { get; set; }
        public HashSet<string> AccentedTokenSet { get; set; }
        public HashSet<string> UnaccentedTokenSet { get; set; }
        public HashSet<string> AccentedBigrams { get; set; }
        public HashSet<string> UnaccentedBigrams { get; set; }

        public SearchTokensResult()
        {
            NormalizedAccented = "";
            NormalizedUnaccented = "";
            AccentedTokens = new List<string>();
            UnaccentedTokens = new List<string>();
            AccentedTokenSet = new HashSet<string>(StringComparer.Ordinal);
            UnaccentedTokenSet = new HashSet<string>(StringComparer.Ordinal);
            AccentedBigrams = new HashSet<string>(StringComparer.Ordinal);
            UnaccentedBigrams = new HashSet<string>(StringComparer.Ordinal);
        }
    }

    public static class VietnameseText
    {
        private static readonly HashSet<string> StopwordsAccented = new HashSet<string>(StringComparer.Ordinal)
        {
            "là", "của", "và", "thì", "mà", "ạ", "nhé", "em", "thầy", "cô",
            "cho", "hỏi", "về", "nào", "gì", "như", "thế", "với", "các", "những",
            "một", "trong", "khi", "để", "này", "đó", "đây", "vậy", "hay", "hoặc",
            "được", "có", "bị", "ở", "từ", "lúc", "ra", "vào", "lên", "xuống"
        };

        private static readonly HashSet<string> StopwordsUnaccented = new HashSet<string>(StringComparer.Ordinal)
        {
            "la", "cua", "va", "thi", "ma", "a", "nhe", "em", "thay", "co",
            "cho", "hoi", "ve", "nao", "gi", "nhu", "the", "voi", "cac", "nhung",
            "mot", "trong", "khi", "de", "nay", "do", "day", "vay", "hay", "hoac",
            "duoc", "bi", "o", "tu", "luc", "ra", "vao", "len", "xuong"
        };

        private static readonly Regex DecimalCommaRegex = new Regex(@"(\d),(\d)", RegexOptions.Compiled);
        private static readonly Regex DecimalDotRegex = new Regex(@"(\d)\.(\d)", RegexOptions.Compiled);
        private static readonly Regex MeterCompactRegex = new Regex(@"(\d+(?:\.\d+)?)m\b", RegexOptions.Compiled);
        private static readonly Regex MeterMRegex = new Regex(@"(\d+)m(\d+)", RegexOptions.Compiled);
        private static readonly Regex MultiSpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        public static string ToLowerVietnamese(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('Đ', 'đ').ToLowerInvariant();
        }

        public static string RemoveDiacritics(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string lowered = s.Replace('Đ', 'D').Replace('đ', 'd');
            string decomposed = lowered.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposed.Length);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char ch = decomposed[i];
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat != UnicodeCategory.NonSpacingMark)
                {
                    if (ch == 'Đ') sb.Append('D');
                    else if (ch == 'đ') sb.Append('d');
                    else sb.Append(ch);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public static string NormalizeForSearch(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string text = ToLowerVietnamese(s);

            // Preserve decimal formats like 1,15 -> 1.15 and 1m15 -> 1.15 m
            text = MeterMRegex.Replace(text, "$1.$2 m");
            text = DecimalCommaRegex.Replace(text, "$1.$2");
            text = MeterCompactRegex.Replace(text, "$1 m");

            // Expand accented synonyms before punctuation stripping
            text = ApplyAccentedAliases(text);

            // Replace punctuation with spaces while keeping decimal dots between digits
            StringBuilder cleaned = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
                {
                    cleaned.Append(c);
                }
                else if (c == '.' && i > 0 && i + 1 < text.Length && char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1]))
                {
                    cleaned.Append('.');
                }
                else
                {
                    cleaned.Append(' ');
                }
            }

            string normalized = MultiSpaceRegex.Replace(cleaned.ToString(), " ").Trim();

            // Also append unaccented alias expansions when input was typed without diacritics
            string unaccented = RemoveDiacritics(normalized);
            string aliasAddons = CollectUnaccentedAliasAddons(unaccented);
            if (aliasAddons.Length > 0)
            {
                normalized = normalized + " " + aliasAddons;
            }

            // Add compact decimal number forms (e.g. 1.15 -> also 115)
            MatchCollection decimals = DecimalDotRegex.Matches(normalized);
            if (decimals.Count > 0)
            {
                StringBuilder extra = new StringBuilder(normalized);
                for (int i = 0; i < decimals.Count; i++)
                {
                    string compact = decimals[i].Value.Replace(".", "");
                    extra.Append(' ').Append(compact);
                }
                normalized = extra.ToString();
            }

            return MultiSpaceRegex.Replace(normalized, " ").Trim();
        }

        public static SearchTokensResult Tokenize(string s)
        {
            SearchTokensResult result = new SearchTokensResult();
            if (string.IsNullOrWhiteSpace(s)) return result;

            string normAccented = NormalizeForSearch(s);
            string normUnaccented = MultiSpaceRegex.Replace(RemoveDiacritics(normAccented), " ").Trim();

            result.NormalizedAccented = normAccented;
            result.NormalizedUnaccented = normUnaccented;

            List<string> rawAccented = SplitNonEmpty(normAccented);
            for (int i = 0; i < rawAccented.Count; i++)
            {
                string tok = rawAccented[i];
                if (!StopwordsAccented.Contains(tok))
                {
                    result.AccentedTokens.Add(tok);
                    result.AccentedTokenSet.Add(tok);
                }
            }
            if (result.AccentedTokens.Count == 0)
            {
                for (int i = 0; i < rawAccented.Count; i++)
                {
                    result.AccentedTokens.Add(rawAccented[i]);
                    result.AccentedTokenSet.Add(rawAccented[i]);
                }
            }

            List<string> rawUnaccented = SplitNonEmpty(normUnaccented);
            for (int i = 0; i < rawUnaccented.Count; i++)
            {
                string tok = rawUnaccented[i];
                if (!StopwordsUnaccented.Contains(tok))
                {
                    result.UnaccentedTokens.Add(tok);
                    result.UnaccentedTokenSet.Add(tok);
                }
            }
            if (result.UnaccentedTokens.Count == 0)
            {
                for (int i = 0; i < rawUnaccented.Count; i++)
                {
                    result.UnaccentedTokens.Add(rawUnaccented[i]);
                    result.UnaccentedTokenSet.Add(rawUnaccented[i]);
                }
            }

            BuildBigrams(result.AccentedTokens, result.AccentedBigrams);
            BuildBigrams(result.UnaccentedTokens, result.UnaccentedBigrams);

            return result;
        }

        public static string Slugify(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "lesson";
            string plain = RemoveDiacritics(ToLowerVietnamese(input));
            StringBuilder sb = new StringBuilder();
            bool lastDash = false;
            for (int i = 0; i < plain.Length; i++)
            {
                char c = plain[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                    lastDash = false;
                }
                else
                {
                    if (!lastDash && sb.Length > 0)
                    {
                        sb.Append('-');
                        lastDash = true;
                    }
                }
            }
            string slug = sb.ToString().Trim('-');
            if (slug.Length == 0) return "lesson";
            if (slug.Length > 64) slug = slug.Substring(0, 64).Trim('-');
            return slug.Length == 0 ? "lesson" : slug;
        }

        private static string ApplyAccentedAliases(string text)
        {
            StringBuilder sb = new StringBuilder(text);

            if (text.Contains("phát cầu") || text.Contains("serve") || Regex.IsMatch(text, @"\bser\b"))
            {
                sb.Append(" giao cầu");
            }
            if (text.Contains("nhón gót") || text.Contains("nhấc gót"))
            {
                sb.Append(" kiễng gót");
            }
            if (text.Contains("đánh hụt") || text.Contains("đánh không trúng") || text.Contains("trượt cầu"))
            {
                sb.Append(" đánh trượt");
            }
            if (text.Contains("làm giả") || text.Contains("đánh lừa") || text.Contains("khựng"))
            {
                sb.Append(" nhử cầu");
            }
            if (text.Contains("búng cổ tay") || text.Contains("hất bổng") || text.Contains("flick"))
            {
                sb.Append(" giao cầu nhanh búng cổ tay");
            }
            if (text.Contains("giao lại") || text.Contains("đánh lại"))
            {
                sb.Append(" let giao lại");
            }
            if (text.Contains("chữ t") || Regex.IsMatch(text, @"(?:^|\s)vồ(?:\s|$)") || text.Contains("bắt lưới") || text.Contains("đập ngay trên lưới"))
            {
                sb.Append(" bị vồ trên lưới");
            }
            if (text.Contains("ngang ngực") || text.Contains("xương sườn") || text.Contains("thắt lưng") || text.Contains("1.15") || text.Contains("1m15"))
            {
                sb.Append(" 1.15 m thắt lưng");
            }
            if (text.Contains("tay trái") || text.Contains("chiêu trái") || text.Contains("thuận tay trái"))
            {
                sb.Append(" thuận tay trái");
            }

            return sb.ToString();
        }

        private static string CollectUnaccentedAliasAddons(string unaccented)
        {
            StringBuilder sb = new StringBuilder();
            if (unaccented.Contains("phat cau") || unaccented.Contains("serve"))
            {
                sb.Append(" giao cau");
            }
            if (unaccented.Contains("nhon got") || unaccented.Contains("nhac got"))
            {
                sb.Append(" kieng got");
            }
            if (unaccented.Contains("danh hut") || unaccented.Contains("danh khong trung") || unaccented.Contains("truot cau"))
            {
                sb.Append(" danh truot");
            }
            if (unaccented.Contains("lam gia") || unaccented.Contains("danh lua") || unaccented.Contains("khung"))
            {
                sb.Append(" nhu cau");
            }
            if (unaccented.Contains("bung co tay") || unaccented.Contains("hat bong") || unaccented.Contains("flick"))
            {
                sb.Append(" giao cau nhanh bung co tay");
            }
            if (unaccented.Contains("giao lai") || unaccented.Contains("danh lai"))
            {
                sb.Append(" let giao lai");
            }
            if (Regex.IsMatch(unaccented, @"\bchu t\b") || Regex.IsMatch(unaccented, @"\bvo\b") || unaccented.Contains("bat luoi") || unaccented.Contains("dap ngay tren luoi"))
            {
                sb.Append(" bi vo tren luoi");
            }
            if (unaccented.Contains("ngang nguc") || unaccented.Contains("xuong suon") || unaccented.Contains("that lung") || unaccented.Contains("1.15") || unaccented.Contains("1m15"))
            {
                sb.Append(" 1.15 m that lung");
            }
            if (unaccented.Contains("tay trai") || unaccented.Contains("chieu trai") || unaccented.Contains("thuan tay trai"))
            {
                sb.Append(" thuan tay trai");
            }
            return sb.ToString().Trim();
        }

        private static List<string> SplitNonEmpty(string text)
        {
            List<string> tokens = new List<string>();
            if (string.IsNullOrEmpty(text)) return tokens;
            string[] parts = text.Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                if (p.Length > 0)
                {
                    tokens.Add(p);
                }
            }
            return tokens;
        }

        private static void BuildBigrams(List<string> tokens, HashSet<string> target)
        {
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                target.Add(tokens[i] + " " + tokens[i + 1]);
            }
        }
    }
}
