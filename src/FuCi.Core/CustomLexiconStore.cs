using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FuCi.Core
{
    /// <summary>
    /// 自选词库的本地 TSV 文件读写。只写用户明确点击“完成”后的词条；
    /// 随后由词典猎手/名词猎手导入或文档中提取的原文不会被保存到磁盘。
    /// </summary>
    public static class CustomLexiconStore
    {
        public const int MaxCustomWords = 300;
        public const string FileHeader = "# 浮辞自定义词库 v1";

        public static string GetDefaultPath()
        {
            string baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(baseDirectory)) baseDirectory = Environment.CurrentDirectory;
            return Path.Combine(Path.Combine(baseDirectory, "FuCi"), "custom-lexicon.tsv");
        }

        /// <summary>
        /// 便携优先：先尝试程序旁的 FuCi-Data 目录；目录只读（例如放进 Program Files）时，
        /// 自动退到当前用户的 LocalAppData。实际写入失败仍会由 Save 抛出并由界面提示。
        /// </summary>
        public static string ChooseWritablePath(string preferredDirectory)
        {
            List<string> candidates = new List<string>();
            if (!string.IsNullOrEmpty(preferredDirectory))
            {
                candidates.Add(Path.Combine(Path.Combine(preferredDirectory, "FuCi-Data"), "custom-lexicon.tsv"));
            }

            string fallback = GetDefaultPath();
            if (!candidates.Contains(fallback)) candidates.Add(fallback);
            for (int i = 0; i < candidates.Count; i++)
            {
                string candidate = candidates[i];
                string probe = candidate + ".write-probe-" + Guid.NewGuid().ToString("N");
                try
                {
                    string directory = Path.GetDirectoryName(candidate);
                    if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
                    File.WriteAllText(probe, "probe", new UTF8Encoding(false));
                    File.Delete(probe);
                    return candidate;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (NotSupportedException) { }
            }

            return fallback;
        }

        public static IList<CustomWord> Load(string path)
        {
            List<CustomWord> words = new List<CustomWord>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return words;
            Dictionary<string, int> indexByText = new Dictionary<string, int>(StringComparer.Ordinal);
            try
            {
                using (StreamReader reader = new StreamReader(path, Encoding.UTF8, true))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string trimmed = line.Trim();
                        if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal)) continue;
                        string[] fields = line.Split('\t');
                        string text = fields[0].Trim();
                        if (!LexiconData.IsValidCustomWord(text) || LexiconData.Builtin.ContainsBuiltin(text)) continue;

                        int count = 0;
                        if (fields.Length > 1)
                        {
                            int.TryParse(fields[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out count);
                        }

                        string source = fields.Length > 2 ? fields[2].Trim() : "自定义";
                        if (string.IsNullOrEmpty(source)) source = "自定义";
                        int existingIndex;
                        if (indexByText.TryGetValue(text, out existingIndex))
                        {
                            CustomWord old = words[existingIndex];
                            if (old.Count < count)
                            {
                                words[existingIndex] = new CustomWord(text, count, old.Source == source ? source : old.Source);
                            }
                        }
                        else
                        {
                            indexByText[text] = words.Count;
                            words.Add(new CustomWord(text, count, source));
                        }
                    }
                }
            }
            catch (IOException)
            {
                return new List<CustomWord>();
            }
            catch (UnauthorizedAccessException)
            {
                return new List<CustomWord>();
            }

            return words;
        }

        public static void Save(string path, IList<CustomWord> words)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("词库路径不能为空。", "path");
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);

            List<CustomWord> cleaned = new List<CustomWord>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (words != null)
            {
                for (int i = 0; i < words.Count; i++)
                {
                    CustomWord word = words[i];
                    if (word == null) continue;
                    string text = word.Text == null ? string.Empty : word.Text.Trim();
                    if (!LexiconData.IsValidCustomWord(text)) continue;
                    if (LexiconData.Builtin.ContainsBuiltin(text)) continue;
                    if (!seen.Add(text)) continue;
                    cleaned.Add(new CustomWord(text, word.Count, word.Source));
                }
            }

            cleaned.Sort(delegate(CustomWord left, CustomWord right)
            {
                int byCount = right.Count.CompareTo(left.Count);
                if (byCount != 0) return byCount;
                return string.CompareOrdinal(left.Text, right.Text);
            });

            StringBuilder builder = new StringBuilder();
            builder.Append(FileHeader).Append("\r\n");
            for (int i = 0; i < cleaned.Count; i++)
            {
                CustomWord word = cleaned[i];
                string source = (word.Source ?? "自定义").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
                builder.Append(word.Text).Append('\t').Append(word.Count.ToString(CultureInfo.InvariantCulture))
                    .Append('\t').Append(source).Append("\r\n");
            }

            string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temporary, builder.ToString(), new UTF8Encoding(false));
                File.Copy(temporary, path, true);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    try { File.Delete(temporary); } catch (IOException) { }
                }
            }
        }
    }
}
