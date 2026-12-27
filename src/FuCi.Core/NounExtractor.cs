using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace FuCi.Core
{
    /// <summary>
    /// 轻量的本地名词发现器：用内置的 22 万词“名词种子词典”做最长匹配，
    /// 再把相邻名词拼成出现两次以上的复合术语。没有模型、没有网络请求。
    /// 这是名词猎手 jieba 词性标注思路的零依赖轻量版；需要更深的 PDF/OCR、
    /// 人名机构专名识别时，用“导入名词猎手清单”接入前一个工具的成果。
    /// </summary>
    public static class NounExtractor
    {
        public const int DefaultMaxCandidates = 800;
        public const int DefaultMaxCompoundLength = 6;

        private static readonly HashSet<string> GenericWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "问题", "情况", "方面", "时候", "东西", "事情", "地方", "样子", "办法", "过程", "结果",
            "原因", "内容", "部分", "类型", "方式", "等等", "什么的", "人们", "大家", "自己", "我们",
            "你们", "他们", "她们", "它们", "这个", "那个", "这些", "那些", "什么", "怎样", "怎么",
            "为什么", "这里", "那里", "这样", "那样", "一个", "一些", "一下", "一切", "一起", "一样",
            "一直", "同时", "目前", "当时", "现在", "今天", "明天", "昨天", "今年", "去年", "明年",
            "以前", "以后", "之前", "之后", "其中", "其他", "另外", "开始", "结束", "进行", "成为",
            "作为", "通过", "根据", "关于", "对于", "由于", "为了", "以及", "及其", "比如", "例如",
            "然而", "因此", "所以", "但是", "不过", "只是", "只有", "还有", "所有", "每个", "各种",
            "不同", "相同", "主要", "重要", "一般", "普通", "基本", "具体", "实际", "真正", "完全",
            "非常", "十分", "比较", "更加", "最为", "能够", "愿意", "希望", "喜欢", "觉得", "认为",
            "知道", "看到", "发现", "表示", "说明", "显示", "介绍", "包括", "具有", "存在", "出现",
            "发生", "产生", "形成", "发展", "提高", "加强", "促进", "实现", "完成", "开展", "工作",
            "研究", "分析", "学习", "讨论", "服务", "使用", "处理", "管理", "建设", "提供", "支持",
            "需要", "要求", "帮助", "影响", "作用"
        };

        private sealed class Accumulator
        {
            public string Text;
            public string TypeName;
            public int Count;
            public int DocumentCount;
            public int LastDocument = -1;
            public bool IsCompound;
        }

        public static NounExtractionResult ExtractFiles(IEnumerable<string> paths, ICollection<string> existingWords)
        {
            return ExtractFiles(paths, existingWords, DefaultMaxCandidates, CancellationToken.None);
        }

        public static NounExtractionResult ExtractFiles(IEnumerable<string> paths, ICollection<string> existingWords,
            int maxCandidates, CancellationToken cancellationToken)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            if (maxCandidates <= 0) maxCandidates = DefaultMaxCandidates;

            HashSet<string> skip = new HashSet<string>(StringComparer.Ordinal);
            KeyValuePair<char, string[]>[] builtinPools = Lexicon.AllPools();
            for (int p = 0; p < builtinPools.Length; p++)
            {
                string[] words = builtinPools[p].Value;
                for (int i = 0; i < words.Length; i++) skip.Add(words[i]);
            }

            if (existingWords != null)
            {
                foreach (string word in existingWords)
                {
                    if (!string.IsNullOrEmpty(word)) skip.Add(word);
                }
            }

            Dictionary<string, Accumulator> nouns = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
            Dictionary<string, Accumulator> compounds = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
            List<DocumentExtractionSummary> documents = new List<DocumentExtractionSummary>();
            List<string> warnings = new List<string>();
            int totalCharacters = 0;
            int failedFiles = 0;
            int documentIndex = 0;

            foreach (string path in paths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string fileName = Path.GetFileName(path);
                try
                {
                    DocumentReadResult read = DocumentTextReader.Read(path);
                    int hanCount = TextMetrics.CountHanCharacters(read.Text);
                    totalCharacters += hanCount;
                    documents.Add(new DocumentExtractionSummary(fileName, hanCount, string.Empty));
                    if (!string.IsNullOrEmpty(read.Warning)) warnings.Add(fileName + "：" + read.Warning);
                    Accumulate(read.Text, documentIndex, skip, nouns, compounds);
                    documentIndex++;
                }
                catch (DocumentExtractionException exception)
                {
                    failedFiles++;
                    documents.Add(new DocumentExtractionSummary(fileName, 0, exception.Message));
                }
                catch (Exception exception)
                {
                    failedFiles++;
                    documents.Add(new DocumentExtractionSummary(fileName, 0, "读取失败：" + exception.Message));
                }
            }

            Dictionary<string, Accumulator> all = new Dictionary<string, Accumulator>(nouns, StringComparer.Ordinal);
            foreach (KeyValuePair<string, Accumulator> pair in compounds)
            {
                Accumulator compound = pair.Value;
                if (compound.Count < 2) continue;
                if (skip.Contains(compound.Text) || all.ContainsKey(compound.Text)) continue;
                all[compound.Text] = compound;
            }

            List<Accumulator> ordered = new List<Accumulator>(all.Values);
            ordered.Sort(CompareAccumulators);
            int textCandidateCount = ordered.Count;
            if (ordered.Count > maxCandidates) ordered.RemoveRange(maxCandidates, ordered.Count - maxCandidates);

            List<ExtractedNoun> candidates = new List<ExtractedNoun>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                Accumulator item = ordered[i];
                candidates.Add(new ExtractedNoun(item.Text, item.Count, item.TypeName, item.DocumentCount,
                    item.IsCompound ? "文档复合词" : "文档提取"));
            }

            return new NounExtractionResult(candidates, documents, warnings, totalCharacters, failedFiles, textCandidateCount);
        }

        private static int CompareAccumulators(Accumulator left, Accumulator right)
        {
            int byCount = right.Count.CompareTo(left.Count);
            if (byCount != 0) return byCount;
            int byLength = right.Text.Length.CompareTo(left.Text.Length);
            if (byLength != 0) return byLength;
            return string.CompareOrdinal(left.Text, right.Text);
        }

        private static void Accumulate(string text, int documentIndex, HashSet<string> skip,
            Dictionary<string, Accumulator> nouns, Dictionary<string, Accumulator> compounds)
        {
            if (string.IsNullOrEmpty(text)) return;
            Dictionary<string, string> dictionary = NounDictionary.Entries;
            int index = 0;
            while (index < text.Length)
            {
                if (!TextMetrics.IsHan(text[index]))
                {
                    index++;
                    continue;
                }

                int runStart = index;
                while (index < text.Length && TextMetrics.IsHan(text[index])) index++;
                int runEnd = index;

                int position = runStart;
                int previousNounStart = -1;
                int previousNounEnd = -1;
                while (position < runEnd)
                {
                    int remaining = runEnd - position;
                    int maxLength = Math.Min(LexiconData.MaxCustomWordLength, remaining);
                    string matchedWord = null;
                    string matchedTag = null;
                    int matchedLength = 0;

                    for (int length = maxLength; length >= LexiconData.MinCustomWordLength; length--)
                    {
                        string candidate = text.Substring(position, length);
                        string tag;
                        if (dictionary.TryGetValue(candidate, out tag))
                        {
                            matchedWord = candidate;
                            matchedTag = tag;
                            matchedLength = length;
                            break;
                        }
                    }

                    if (matchedWord == null)
                    {
                        position++;
                        previousNounStart = -1;
                        previousNounEnd = -1;
                        continue;
                    }

                    bool ignored = GenericWords.Contains(matchedWord);
                    if (!ignored)
                    {
                        if (!skip.Contains(matchedWord))
                        {
                            AddOccurrence(nouns, matchedWord, NounDictionary.TypeNameForTag(matchedTag), documentIndex, false);
                        }

                        if (previousNounEnd == position && previousNounStart >= 0)
                        {
                            int phraseLength = position + matchedLength - previousNounStart;
                            if (phraseLength >= 3 && phraseLength <= DefaultMaxCompoundLength)
                            {
                                string phrase = text.Substring(previousNounStart, phraseLength);
                                if (!dictionary.ContainsKey(phrase) && !skip.Contains(phrase))
                                {
                                    AddOccurrence(compounds, phrase, "复合术语", documentIndex, true);
                                }
                            }
                        }

                        previousNounStart = position;
                        previousNounEnd = position + matchedLength;
                    }
                    else
                    {
                        previousNounStart = -1;
                        previousNounEnd = -1;
                    }

                    position += matchedLength;
                }
            }
        }

        private static void AddOccurrence(Dictionary<string, Accumulator> store, string text, string typeName,
            int documentIndex, bool isCompound)
        {
            if (string.IsNullOrEmpty(text) || text.Length < 2 || text.Length > 6) return;
            Accumulator item;
            if (!store.TryGetValue(text, out item))
            {
                item = new Accumulator();
                item.Text = text;
                item.TypeName = typeName;
                item.IsCompound = isCompound;
                store[text] = item;
            }

            item.Count++;
            if (item.LastDocument != documentIndex)
            {
                item.LastDocument = documentIndex;
                item.DocumentCount++;
            }
        }
    }
}
