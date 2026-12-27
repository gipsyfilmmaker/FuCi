using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace FuCi.Core
{
    public sealed class DocumentReadResult
    {
        public string FileName { get; private set; }
        public string Text { get; private set; }
        public string Warning { get; private set; }

        public DocumentReadResult(string fileName, string text, string warning)
        {
            FileName = fileName;
            Text = text;
            Warning = warning ?? string.Empty;
        }
    }

    /// <summary>
    /// 零第三方依赖的本地文档取字器。沿用名词猎手“先解析出纯文本，再抽名词”的两段式，
    /// 用 .NET 自带的 ZIP + XML 读取 Word / PPT / Excel / EPUB，文本类文件自动识别编码。
    /// 不包含 PDF 解析与 OCR；PDF 请交给名词猎手深度提取后导入它的清单。
    /// </summary>
    public static class DocumentTextReader
    {
        public const int MaxFileBytes = 40 * 1024 * 1024;
        public const int MaxTextCharacters = 1500000;

        private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private const string A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        private static readonly HashSet<string> TextExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".txt", ".md", ".markdown", ".log", ".csv", ".tsv", ".json", ".yaml", ".yml", ".ini",
            ".xml", ".srt", ".ass"
        };

        private static readonly HashSet<string> HtmlExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".html", ".htm", ".xhtml"
        };

        private static readonly HashSet<string> LegacyExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".doc", ".ppt", ".xls", ".wps", ".et", ".dps"
        };

        public static readonly string[] SupportedExtensions = new string[]
        {
            ".txt", ".md", ".markdown", ".docx", ".docm", ".pptx", ".pptm", ".xlsx", ".xlsm",
            ".html", ".htm", ".xhtml", ".epub", ".rtf", ".csv", ".tsv", ".log", ".srt", ".json", ".xml"
        };

        public static string FileDialogFilter
        {
            get
            {
                return "可读取的文档|*.txt;*.md;*.markdown;*.docx;*.docm;*.pptx;*.pptm;*.xlsx;*.xlsm;*.html;*.htm;*.xhtml;*.epub;*.rtf;*.csv;*.tsv;*.log;*.srt;*.json;*.xml"
                    + "|Word 文档|*.docx;*.docm"
                    + "|PPT 演示文稿|*.pptx;*.pptm"
                    + "|Excel 表格|*.xlsx;*.xlsm"
                    + "|网页与电子书|*.html;*.htm;*.xhtml;*.epub"
                    + "|文本与 Markdown|*.txt;*.md;*.markdown;*.csv;*.tsv;*.log;*.srt;*.json;*.xml;*.rtf"
                    + "|所有文件|*.*";
            }
        }

        public static DocumentReadResult Read(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new DocumentExtractionException("没有选择文件。");
            FileInfo info = new FileInfo(path);
            if (!info.Exists) throw new DocumentExtractionException("文件不存在：" + Path.GetFileName(path));
            if (info.Length == 0) throw new DocumentExtractionException("文件是空的。");
            if (info.Length > MaxFileBytes) throw new DocumentExtractionException("文件超过 40 MB，为保持轻快暂不读取。");

            string extension = info.Extension.ToLowerInvariant();
            string text;
            try
            {
                if (TextExtensions.Contains(extension)) text = ReadTextFile(path, extension);
                else if (HtmlExtensions.Contains(extension)) text = HtmlToText(DecodeBytes(File.ReadAllBytes(path)));
                else if (extension == ".docx" || extension == ".docm") text = ReadWord(path);
                else if (extension == ".pptx" || extension == ".pptm") text = ReadPowerPoint(path);
                else if (extension == ".xlsx" || extension == ".xlsm") text = ReadExcel(path);
                else if (extension == ".epub") text = ReadEpub(path);
                else if (extension == ".rtf") text = RtfToText(DecodeBytes(File.ReadAllBytes(path)));
                else if (extension == ".pdf")
                {
                    throw new DocumentExtractionException(
                        "内置轻量提取不直接解析 PDF。可以先用「名词猎手」提取并导出名词清单，再用“导入名词猎手清单…”导入；也可以把 PDF 另存为 Word / TXT 后上传。");
                }
                else if (LegacyExtensions.Contains(extension))
                {
                    throw new DocumentExtractionException(
                        "暂不直接支持 " + extension + " 旧格式。请先用 Word / WPS 另存为 .docx / .pptx / .xlsx 后再上传。");
                }
                else
                {
                    throw new DocumentExtractionException("暂不支持 " + (extension.Length == 0 ? "无扩展名" : extension) + " 格式。");
                }
            }
            catch (DocumentExtractionException)
            {
                throw;
            }
            catch (InvalidDataException exception)
            {
                throw new DocumentExtractionException("文件可能已损坏、被加密，或只是改了扩展名，无法解析。", exception);
            }
            catch (XmlException exception)
            {
                throw new DocumentExtractionException("文档内部的 XML 数据损坏，无法解析。", exception);
            }
            catch (Exception exception)
            {
                throw new DocumentExtractionException("读取失败：" + exception.Message, exception);
            }

            string warning = string.Empty;
            if (text.Length > MaxTextCharacters)
            {
                text = text.Substring(0, MaxTextCharacters);
                warning = "内容较长，只读取了前 150 万个字符。";
            }

            return new DocumentReadResult(info.Name, text ?? string.Empty, warning);
        }

        private static string ReadTextFile(string path, string extension)
        {
            string text = DecodeBytes(File.ReadAllBytes(path));
            if (extension == ".md" || extension == ".markdown")
            {
                // 和名词猎手一样忽略 Markdown 代码，避免把代码标识符和英文当名词。
                text = Regex.Replace(text, "```[\\s\\S]*?```", " ");
                text = Regex.Replace(text, "`[^`\\r\\n]*`", " ");
            }

            return text;
        }

        private static string DecodeBytes(byte[] data)
        {
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(data, 3, data.Length - 3);
            }

            if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(data, 2, data.Length - 2);
            }

            if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(data, 2, data.Length - 2);
            }

            try
            {
                return new UTF8Encoding(false, true).GetString(data);
            }
            catch (DecoderFallbackException)
            {
                // 再尝试中文环境里常见的 GB18030、Big5，最后才退回 Latin-1。
            }

            string[] candidates = new string[] { "GB18030", "Big5" };
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    return Encoding.GetEncoding(candidates[i]).GetString(data);
                }
                catch (ArgumentException)
                {
                    // 当前运行时没有该代码页时跳过。
                }
            }

            return Encoding.GetEncoding(28591).GetString(data);
        }

        private static string HtmlToText(string markup)
        {
            if (markup == null) return string.Empty;
            string text = Regex.Replace(markup, @"(?is)<(script|style|noscript)\b[^>]*>.*?</\1\s*>", " ");
            text = Regex.Replace(text, @"(?is)<br\s*/?>", "\n");
            text = Regex.Replace(text, @"(?is)</(p|div|li|tr|h[1-6]|section|article|blockquote|pre|td|th|title|dd|dt)>", "\n");
            text = Regex.Replace(text, @"(?s)<[^>]+>", " ");
            text = WebUtility.HtmlDecode(text);
            text = text.Replace('\u00A0', ' ');
            text = Regex.Replace(text, @"[ \t\f\v]+", " ");
            text = Regex.Replace(text, @"\s*\n\s*", "\n");
            return text.Trim();
        }

        private static XmlDocument LoadXml(Stream stream)
        {
            XmlReaderSettings settings = new XmlReaderSettings();
            settings.DtdProcessing = DtdProcessing.Prohibit;
            settings.XmlResolver = null;
            settings.IgnoreComments = true;
            settings.IgnoreProcessingInstructions = true;
            XmlDocument document = new XmlDocument();
            document.XmlResolver = null;
            using (XmlReader reader = XmlReader.Create(stream, settings))
            {
                document.Load(reader);
            }

            return document;
        }

        private static ZipArchive OpenZip(string path, string label)
        {
            FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                return new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8);
            }
            catch
            {
                stream.Dispose();
                throw new DocumentExtractionException("不是有效的 " + label + " 文件（可能已损坏或被加密）。");
            }
        }

        private static ZipArchiveEntry FindEntry(ZipArchive archive, string fullName)
        {
            ZipArchiveEntry exact = archive.GetEntry(fullName);
            if (exact != null) return exact;
            for (int i = 0; i < archive.Entries.Count; i++)
            {
                if (string.Equals(archive.Entries[i].FullName, fullName, StringComparison.OrdinalIgnoreCase))
                {
                    return archive.Entries[i];
                }
            }

            return null;
        }

        private static void AppendParagraphs(ZipArchiveEntry entry, string namespaceUri, string paragraphLocalName,
            string textLocalName, List<string> lines)
        {
            if (entry == null) return;
            using (Stream stream = entry.Open())
            {
                XmlDocument document = LoadXml(stream);
                XmlNodeList paragraphs = document.GetElementsByTagName(paragraphLocalName, namespaceUri);
                for (int i = 0; i < paragraphs.Count; i++)
                {
                    XmlNode paragraph = paragraphs[i];
                    XmlNodeList texts = paragraph.SelectNodes(".//*[local-name()='" + textLocalName + "']");
                    if (texts == null) continue;
                    StringBuilder builder = new StringBuilder();
                    for (int t = 0; t < texts.Count; t++)
                    {
                        if (texts[t].NamespaceURI == namespaceUri) builder.Append(texts[t].InnerText);
                    }

                    string value = builder.ToString().Trim();
                    if (value.Length > 0) lines.Add(value);
                }
            }
        }

        private static string ReadWord(string path)
        {
            using (ZipArchive archive = OpenZip(path, ".docx"))
            {
                List<string> lines = new List<string>();
                AppendParagraphs(FindEntry(archive, "word/document.xml"), W, "p", "t", lines);
                List<ZipArchiveEntry> extras = new List<ZipArchiveEntry>();
                for (int i = 0; i < archive.Entries.Count; i++)
                {
                    string name = archive.Entries[i].FullName.Replace('\\', '/').ToLowerInvariant();
                    if ((name.StartsWith("word/header") || name.StartsWith("word/footer")) && name.EndsWith(".xml"))
                    {
                        extras.Add(archive.Entries[i]);
                    }
                }

                extras.Sort(delegate(ZipArchiveEntry left, ZipArchiveEntry right)
                {
                    return NaturalSortKey(left.FullName).CompareTo(NaturalSortKey(right.FullName));
                });
                for (int i = 0; i < extras.Count; i++) AppendParagraphs(extras[i], W, "p", "t", lines);
                AppendParagraphs(FindEntry(archive, "word/footnotes.xml"), W, "p", "t", lines);
                AppendParagraphs(FindEntry(archive, "word/endnotes.xml"), W, "p", "t", lines);
                return string.Join("\n", lines.ToArray());
            }
        }

        private static string ReadPowerPoint(string path)
        {
            using (ZipArchive archive = OpenZip(path, ".pptx"))
            {
                List<ZipArchiveEntry> slides = new List<ZipArchiveEntry>();
                List<ZipArchiveEntry> notes = new List<ZipArchiveEntry>();
                for (int i = 0; i < archive.Entries.Count; i++)
                {
                    string name = archive.Entries[i].FullName.Replace('\\', '/');
                    if (Regex.IsMatch(name, "^ppt/slides/slide\\d+\\.xml$", RegexOptions.IgnoreCase)) slides.Add(archive.Entries[i]);
                    else if (Regex.IsMatch(name, "^ppt/notesSlides/notesSlide\\d+\\.xml$", RegexOptions.IgnoreCase)) notes.Add(archive.Entries[i]);
                }

                Comparison<ZipArchiveEntry> comparer = delegate(ZipArchiveEntry left, ZipArchiveEntry right)
                {
                    return NaturalSortKey(left.FullName).CompareTo(NaturalSortKey(right.FullName));
                };
                slides.Sort(comparer);
                notes.Sort(comparer);
                List<string> lines = new List<string>();
                for (int i = 0; i < slides.Count; i++) AppendParagraphs(slides[i], A, "p", "t", lines);
                for (int i = 0; i < notes.Count; i++) AppendParagraphs(notes[i], A, "p", "t", lines);
                return string.Join("\n", lines.ToArray());
            }
        }

        private static List<string> ReadSharedStrings(ZipArchive archive)
        {
            List<string> values = new List<string>();
            ZipArchiveEntry entry = FindEntry(archive, "xl/sharedStrings.xml");
            if (entry == null) return values;
            using (Stream stream = entry.Open())
            {
                XmlDocument document = LoadXml(stream);
                XmlNodeList items = document.GetElementsByTagName("si", S);
                for (int i = 0; i < items.Count; i++)
                {
                    XmlElement item = items[i] as XmlElement;
                    if (item == null)
                    {
                        values.Add(string.Empty);
                        continue;
                    }

                    XmlNodeList texts = item.GetElementsByTagName("t", S);
                    StringBuilder builder = new StringBuilder();
                    for (int t = 0; t < texts.Count; t++) builder.Append(texts[t].InnerText);
                    values.Add(builder.ToString());
                }
            }

            return values;
        }

        private static List<ZipArchiveEntry> GetWorksheetEntries(ZipArchive archive)
        {
            List<ZipArchiveEntry> sheets = new List<ZipArchiveEntry>();
            for (int i = 0; i < archive.Entries.Count; i++)
            {
                string name = archive.Entries[i].FullName.Replace('\\', '/');
                if (Regex.IsMatch(name, "^xl/worksheets/sheet\\d+\\.xml$", RegexOptions.IgnoreCase)) sheets.Add(archive.Entries[i]);
            }

            sheets.Sort(delegate(ZipArchiveEntry left, ZipArchiveEntry right)
            {
                return NaturalSortKey(left.FullName).CompareTo(NaturalSortKey(right.FullName));
            });
            return sheets;
        }

        private static string ReadExcel(string path)
        {
            using (ZipArchive archive = OpenZip(path, ".xlsx"))
            {
                List<string> shared = ReadSharedStrings(archive);
                List<ZipArchiveEntry> sheets = GetWorksheetEntries(archive);
                StringBuilder builder = new StringBuilder();
                for (int s = 0; s < sheets.Count; s++)
                {
                    List<string[]> rows = ReadWorksheetRows(sheets[s], shared);
                    for (int r = 0; r < rows.Count; r++)
                    {
                        for (int c = 0; c < rows[r].Length; c++)
                        {
                            if (!string.IsNullOrEmpty(rows[r][c])) builder.Append(rows[r][c]).Append('\n');
                        }
                    }
                }

                return builder.ToString();
            }
        }

        /// <summary>读取工作簿第一张工作表的所有行（含数字单元格），供导入名词猎手 .xlsx 清单。</summary>
        internal static List<string[]> ReadFirstWorksheetRows(string path)
        {
            using (ZipArchive archive = OpenZip(path, ".xlsx"))
            {
                List<string> shared = ReadSharedStrings(archive);
                List<ZipArchiveEntry> sheets = GetWorksheetEntries(archive);
                if (sheets.Count == 0) throw new DocumentExtractionException("这个 Excel 文件里没有工作表。");
                return ReadWorksheetRows(sheets[0], shared);
            }
        }

        private static List<string[]> ReadWorksheetRows(ZipArchiveEntry entry, IList<string> shared)
        {
            List<string[]> rows = new List<string[]>();
            using (Stream stream = entry.Open())
            {
                XmlDocument document = LoadXml(stream);
                XmlNodeList rowNodes = document.GetElementsByTagName("row", S);
                for (int r = 0; r < rowNodes.Count; r++)
                {
                    List<string> values = new List<string>();
                    int nextColumn = 0;
                    XmlNodeList cells = rowNodes[r].ChildNodes;
                    for (int c = 0; c < cells.Count; c++)
                    {
                        XmlElement cell = cells[c] as XmlElement;
                        if (cell == null || cell.LocalName != "c") continue;
                        int column = nextColumn;
                        string reference = cell.GetAttribute("r");
                        int parsedColumn = ColumnIndexFromReference(reference);
                        if (parsedColumn >= 0) column = parsedColumn;
                        nextColumn = column + 1;
                        while (values.Count <= column) values.Add(string.Empty);

                        string value = ReadCellValue(cell, shared);
                        if (value != null) values[column] = value;
                    }

                    while (values.Count > 0 && values[values.Count - 1].Length == 0) values.RemoveAt(values.Count - 1);
                    rows.Add(values.ToArray());
                }
            }

            return rows;
        }

        private static string ReadCellValue(XmlElement cell, IList<string> shared)
        {
            string type = cell.GetAttribute("t");
            if (type == "inlineStr")
            {
                XmlNodeList texts = cell.GetElementsByTagName("t", S);
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < texts.Count; i++) builder.Append(texts[i].InnerText);
                return builder.ToString();
            }

            XmlNodeList valueNodes = cell.GetElementsByTagName("v", S);
            if (valueNodes.Count == 0) return null;
            string raw = valueNodes[0].InnerText;
            if (type == "s")
            {
                int index;
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)
                    && index >= 0 && index < shared.Count)
                {
                    return shared[index];
                }

                return string.Empty;
            }

            if (type == "b") return raw == "1" ? "是" : "否";
            if (type == "str" || string.IsNullOrEmpty(type) || type == "n") return raw;
            return raw;
        }

        private static int ColumnIndexFromReference(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return -1;
            int index = 0;
            int letters = 0;
            for (int i = 0; i < reference.Length; i++)
            {
                char c = char.ToUpperInvariant(reference[i]);
                if (c < 'A' || c > 'Z') break;
                index = index * 26 + (c - 'A' + 1);
                letters++;
            }

            return letters == 0 ? -1 : index - 1;
        }

        private static string ReadEpub(string path)
        {
            using (ZipArchive archive = OpenZip(path, ".epub"))
            {
                List<ZipArchiveEntry> parts = new List<ZipArchiveEntry>();
                for (int i = 0; i < archive.Entries.Count; i++)
                {
                    string lower = archive.Entries[i].FullName.ToLowerInvariant();
                    if (lower.EndsWith(".xhtml") || lower.EndsWith(".html") || lower.EndsWith(".htm")) parts.Add(archive.Entries[i]);
                }

                parts.Sort(delegate(ZipArchiveEntry left, ZipArchiveEntry right)
                {
                    return NaturalSortKey(left.FullName).CompareTo(NaturalSortKey(right.FullName));
                });
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < parts.Count; i++)
                {
                    using (Stream stream = parts[i].Open())
                    using (MemoryStream memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        string markup = DecodeBytes(memory.ToArray());
                        builder.Append(HtmlToText(markup)).Append('\n');
                    }
                }

                return builder.ToString();
            }
        }

        private static string RtfToText(string raw)
        {
            raw = Regex.Replace(raw, @"\{\\\*?\\(?:fonttbl|colortbl|stylesheet|info|pict|object)[^{}]*\}", " ");
            raw = Regex.Replace(raw, @"\\'([0-9a-fA-F]{2})", delegate(Match match)
            {
                return ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString();
            });
            raw = Regex.Replace(raw, @"\\u(-?\d+)\??", delegate(Match match)
            {
                int code = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                return ((char)(((code % 65536) + 65536) % 65536)).ToString();
            });
            raw = raw.Replace("\\par", "\n").Replace("\\line", "\n");
            raw = Regex.Replace(raw, @"\\[a-zA-Z]+-?\d* ?", " ");
            raw = raw.Replace("\\{", "{").Replace("\\}", "}").Replace("\\\\", "\\");
            raw = Regex.Replace(raw, @"[{}]", string.Empty);
            return raw;
        }

        private static string NaturalSortKey(string value)
        {
            return Regex.Replace(value ?? string.Empty, @"\d+", delegate(Match match)
            {
                return match.Value.PadLeft(10, '0');
            }).ToLowerInvariant();
        }
    }
}
