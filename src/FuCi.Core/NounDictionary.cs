using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace FuCi.Core
{
    /// <summary>
    /// 内置的只读“名词种子词典”：由 jieba 0.42.1 的 dict.txt（MIT 许可）里的名词类词条，
    /// 加上名词猎手的领域自定义词典压缩而成，仅包含 2–6 个汉字的词。
    /// 只在用户打开上传文档功能时按需解压加载，不占用程序启动时间。
    /// </summary>
    internal static class NounDictionary
    {
        private const string ResourceName = "FuCi.Core.NounLexicon.tsv.gz";
        private static readonly object SyncRoot = new object();
        private static Dictionary<string, string> _entries;

        public static Dictionary<string, string> Entries
        {
            get
            {
                EnsureLoaded();
                return _entries;
            }
        }

        public static int LoadedCount
        {
            get { return Entries.Count; }
        }

        private static void EnsureLoaded()
        {
            if (_entries != null) return;
            lock (SyncRoot)
            {
                if (_entries != null) return;

                Stream resourceStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
                if (resourceStream == null)
                {
                    throw new InvalidOperationException("内置名词词典资源缺失：" + ResourceName);
                }

                Dictionary<string, string> loaded = new Dictionary<string, string>(225000, StringComparer.Ordinal);
                using (resourceStream)
                using (GZipStream gzip = new GZipStream(resourceStream, CompressionMode.Decompress))
                using (StreamReader reader = new StreamReader(gzip, new UTF8Encoding(false), true, 65536))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int tab = line.IndexOf('\t');
                        if (tab <= 0) continue;
                        string word = line.Substring(0, tab);
                        string tag = line.Substring(tab + 1).Trim();
                        if (LexiconData.IsValidCustomWord(word) && tag.Length > 0)
                        {
                            loaded[word] = tag;
                        }
                    }
                }

                _entries = loaded;
            }
        }

        public static string TypeNameForTag(string tag)
        {
            switch (tag)
            {
                case "n": return "普通名词";
                case "nr": return "人名";
                case "ns": return "地名";
                case "nt": return "机构名";
                case "nz": return "专有名词";
                case "ng": return "名词性语素";
                case "an": return "名形词";
                case "vn": return "动名词";
                case "j": return "简称";
                case "s": return "处所词";
                default: return "普通名词";
            }
        }
    }
}
