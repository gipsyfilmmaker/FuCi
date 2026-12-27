using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace FuCi.Core
{
    /// <summary>
    /// 读取「名词猎手」导出的名词清单（.txt / .csv / .xlsx），把其中的名词与复合术语接入浮辞词库。
    /// 这是两个本地工具之间不依赖 Python 的稳定接口；只收录 2–6 个汉字的词。
    /// </summary>
    public static class NounHunterListImporter
    {
        private sealed class Accumulator
        {
            public string Text;
            public string TypeName;
            public int Count;
            public int DocumentCount;
        }

        private static readonly Regex ReportEntryPattern = new Regex(
            @"^\s*\d+\.\s+(.+?)\s{2,}\[(.+?)\]\s*$", RegexOptions.Compiled);

        public static IList<ExtractedNoun> ImportFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new DocumentExtractionException("没有选择清单文件。");
            string extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".xlsx" || extension == ".xlsm")
            {
                List<string[]> rows;
                try
                {
                    rows = DocumentTextReader.ReadFirstWorksheetRows(path);
                }
                catch (DocumentExtractionException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    throw new DocumentExtractionException("无法读取这个 Excel 清单：" + exception.Message, exception);
                }

                return Finish(ImportRows(rows));
            }

            if (extension != ".txt" && extension != ".csv" && extension != ".tsv")
            {
                throw new DocumentExtractionException("请选择名词猎手导出的 .txt、.csv 或 .xlsx 清单。");
            }

            string text;
            try
            {
                text = DocumentTextReader.Read(path).Text;
            }
            catch (DocumentExtractionException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new DocumentExtractionException("无法读取这个清单：" + exception.Message, exception);
            }

            if (string.IsNullOrWhiteSpace(text)) throw new DocumentExtractionException("清单是空的。");
            if (extension == ".csv" || extension == ".tsv") return Finish(ImportDelimited(text, extension == ".tsv" ? '\t' : ','));
            if (Regex.IsMatch(text, @"\d+\s*次\s*·")) return Finish(ImportReport(text));
            return Finish(ImportPlainWords(text));
        }

        /// <summary>测试与复用入口：直接解析一段名词猎手 TXT 报告或每行一词的清单。</summary>
        public static IList<ExtractedNoun> ImportText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<ExtractedNoun>();
            if (Regex.IsMatch(text, @"\d+\s*次\s*·")) return Finish(ImportReport(text));
            return Finish(ImportPlainWords(text));
        }

        private static Dictionary<string, Accumulator> ImportReport(string text)
        {
            Dictionary<string, Accumulator> map = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            string section = string.Empty;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (trimmed.StartsWith("一、名词", StringComparison.Ordinal)) { section = "名词"; continue; }
                if (trimmed.StartsWith("二、复合术语", StringComparison.Ordinal)) { section = "复合术语"; continue; }
                if (trimmed.StartsWith("三、", StringComparison.Ordinal)) { section = string.Empty; continue; }
                if (section.Length == 0 || trimmed.Length == 0) continue;
                if (trimmed.StartsWith("例（", StringComparison.Ordinal)) continue;
                if (trimmed.StartsWith("----", StringComparison.Ordinal) || trimmed.StartsWith("====", StringComparison.Ordinal)) continue;

                Match match = ReportEntryPattern.Match(line);
                if (!match.Success) continue;
                string word = match.Groups[1].Value.Trim();
                if (!LexiconData.IsValidCustomWord(word)) continue;

                string[] meta = match.Groups[2].Value.Split(new char[] { '·' }, StringSplitOptions.None);
                int count = meta.Length > 0 ? FirstInteger(meta[0], 1) : 1;
                string typeName = section == "复合术语" ? "复合术语" : (meta.Length > 1 ? meta[1].Trim() : "名词");
                if (typeName.Length == 0) typeName = "名词";
                int documentCount = meta.Length > 0 ? FirstInteger(meta[meta.Length - 1], Math.Max(1, meta.Length > 2 ? 1 : 0)) : 1;
                if (documentCount <= 0) documentCount = 1;
                Add(map, word, count, typeName, documentCount);
            }

            return map;
        }

        private static Dictionary<string, Accumulator> ImportPlainWords(string text)
        {
            Dictionary<string, Accumulator> map = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            char[] separators = new char[] { ' ', '\t', ',', '，', '、', ';', '；' };
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    string word = parts[p].Trim();
                    if (LexiconData.IsValidCustomWord(word)) Add(map, word, 1, "名词", 1);
                }
            }

            return map;
        }

        private static Dictionary<string, Accumulator> ImportDelimited(string text, char delimiter)
        {
            List<string[]> rows = ParseDelimited(text, delimiter);
            return ImportRows(rows);
        }

        private static Dictionary<string, Accumulator> ImportRows(IList<string[]> rows)
        {
            Dictionary<string, Accumulator> map = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
            bool compoundMode = false;
            bool headerSeen = false;
            for (int r = 0; r < rows.Count; r++)
            {
                string[] row = rows[r];
                if (row == null || row.Length == 0) continue;
                string first = (row[0] ?? string.Empty).Trim();
                if (first.Length == 0) continue;

                if (first == "名词" || first == "术语" || first == "复合术语" || first == "词条")
                {
                    headerSeen = true;
                    if (first == "术语" || first == "复合术语") compoundMode = true;
                    else if (first == "名词" || first == "词条") compoundMode = false;
                    continue;
                }

                if (first.StartsWith("生成时间", StringComparison.Ordinal) || first.StartsWith("文件数", StringComparison.Ordinal)
                    || first.StartsWith("统计", StringComparison.Ordinal) || first.StartsWith("总字数", StringComparison.Ordinal))
                {
                    continue;
                }

                string word = first;
                if (!LexiconData.IsValidCustomWord(word)) continue;
                int count = 1;
                if (row.Length > 1) count = FirstInteger(row[1], 1);
                if (count <= 0) continue;

                string third = row.Length > 2 ? (row[2] ?? string.Empty).Trim() : string.Empty;
                bool thirdIsNumber = IsNumber(third);
                string typeName;
                if (compoundMode) typeName = "复合术语";
                else if (third.Length > 0 && !thirdIsNumber) typeName = third;
                else typeName = "名词";

                int documentCount = 1;
                if (row.Length > 3) documentCount = FirstInteger(row[3], 1);
                else if (thirdIsNumber) documentCount = FirstInteger(third, 1);
                if (documentCount <= 0) documentCount = 1;

                Add(map, word, count, typeName, documentCount);
                if (!headerSeen)
                {
                    // 没有表头的两列清单也照常接收，不因缺表头而丢弃数据。
                }
            }

            return map;
        }

        private static void Add(Dictionary<string, Accumulator> map, string word, int count, string typeName, int documentCount)
        {
            if (!LexiconData.IsValidCustomWord(word)) return;
            Accumulator item;
            if (!map.TryGetValue(word, out item))
            {
                item = new Accumulator();
                item.Text = word;
                item.TypeName = string.IsNullOrEmpty(typeName) ? "名词" : typeName;
                item.Count = 0;
                item.DocumentCount = 0;
                map[word] = item;
            }

            item.Count += Math.Max(1, count);
            if (documentCount > item.DocumentCount) item.DocumentCount = documentCount;
        }

        private static IList<ExtractedNoun> Finish(Dictionary<string, Accumulator> map)
        {
            List<Accumulator> ordered = new List<Accumulator>(map.Values);
            ordered.Sort(delegate(Accumulator left, Accumulator right)
            {
                int byCount = right.Count.CompareTo(left.Count);
                if (byCount != 0) return byCount;
                int byLength = right.Text.Length.CompareTo(left.Text.Length);
                if (byLength != 0) return byLength;
                return string.CompareOrdinal(left.Text, right.Text);
            });
            if (ordered.Count > 2000) ordered.RemoveRange(2000, ordered.Count - 2000);
            List<ExtractedNoun> result = new List<ExtractedNoun>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                Accumulator item = ordered[i];
                result.Add(new ExtractedNoun(item.Text, item.Count, item.TypeName, item.DocumentCount, "名词猎手"));
            }

            return result;
        }

        private static int FirstInteger(string text, int fallback)
        {
            Match match = Regex.Match(text ?? string.Empty, @"-?\d+");
            int value;
            if (match.Success && int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }

            return fallback;
        }

        private static bool IsNumber(string text)
        {
            int value;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static List<string[]> ParseDelimited(string text, char delimiter)
        {
            List<string[]> rows = new List<string[]>();
            List<string> current = new List<string>();
            System.Text.StringBuilder field = new System.Text.StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(c);
                    }
                }
                else if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == delimiter)
                {
                    current.Add(field.ToString());
                    field.Length = 0;
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    current.Add(field.ToString());
                    field.Length = 0;
                    rows.Add(current.ToArray());
                    current.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }

            if (field.Length > 0 || current.Count > 0)
            {
                current.Add(field.ToString());
                rows.Add(current.ToArray());
            }

            return rows;
        }
    }
}
