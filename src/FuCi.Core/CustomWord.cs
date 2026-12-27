using System;
using System.Collections.Generic;

namespace FuCi.Core
{
    /// <summary>
    /// 用户从自己的文档里选进词库的词。只有 2–6 个汉字的纯汉字词会生效。
    /// Count 与 Source 仅用于展示与追溯，不参与选词概率的权重计算。
    /// </summary>
    [Serializable]
    public sealed class CustomWord
    {
        public string Text { get; private set; }
        public int Count { get; private set; }
        public string Source { get; private set; }

        public CustomWord(string text, int count, string source)
        {
            Text = text == null ? string.Empty : text.Trim();
            Count = count < 0 ? 0 : count;
            Source = string.IsNullOrEmpty(source) ? "自定义" : source.Trim();
        }

        public override string ToString()
        {
            return Text;
        }
    }

    /// <summary>
    /// 某个时刻的完整词库快照：内置词藻 + 用户自选词。不可变，生成时读取同一份快照，
    /// 因而未来即便生成放到后台线程，也不会读到“改了一半”的词库。
    /// </summary>
    internal sealed class LexiconData
    {
        public const int MinCustomWordLength = 2;
        public const int MaxCustomWordLength = 6;

        private static readonly string[] AbstractSuffixes = new string[]
        {
            "性", "感", "学", "论", "法", "主义", "力", "度", "化", "观", "意识", "理论", "机制",
            "系统", "模型", "文明", "文化", "精神", "价值", "关系", "结构", "过程", "现象", "效应",
            "定律", "原理", "思维", "逻辑", "哲学", "美学", "伦理", "心理", "情绪", "状态", "趋势",
            "模式", "策略", "方法", "技术", "科学", "知识", "思想", "观念", "记忆", "印象", "幻觉",
            "梦想", "意义", "真理", "秘密", "答案", "故事", "历史", "未来", "时间", "空间", "世界",
            "宇宙", "生命", "灵魂", "信仰", "自由", "孤独", "幸福", "痛苦", "希望", "欲望", "爱情",
            "友情", "亲情", "乡愁", "怀旧", "浪漫", "荒诞", "幽默", "叙事", "修辞", "隐喻", "悖论"
        };

        public static readonly LexiconData Builtin = new LexiconData(new CustomWord[0]);

        private readonly Dictionary<char, string[]> _pools;
        private readonly Dictionary<char, Dictionary<int, string[]>> _poolsByLength;
        private readonly Dictionary<char, string[]> _customPools;
        private readonly Dictionary<char, HashSet<string>> _customSets;
        private readonly HashSet<string> _builtinWords;

        public int BuiltinUniqueWordCount { get; private set; }
        public int CustomCount { get; private set; }
        public int TotalWordCount { get; private set; }

        private LexiconData(IList<CustomWord> customWords)
        {
            _pools = new Dictionary<char, string[]>();
            _poolsByLength = new Dictionary<char, Dictionary<int, string[]>>();
            _customPools = new Dictionary<char, string[]>();
            _customSets = new Dictionary<char, HashSet<string>>();
            _builtinWords = new HashSet<string>(StringComparer.Ordinal);

            KeyValuePair<char, string[]>[] builtin = Lexicon.AllPools();
            for (int p = 0; p < builtin.Length; p++)
            {
                string[] words = builtin[p].Value;
                for (int i = 0; i < words.Length; i++) _builtinWords.Add(words[i]);
            }

            BuiltinUniqueWordCount = _builtinWords.Count;

            Dictionary<char, List<string>> customByKind = new Dictionary<char, List<string>>();
            char[] kinds = new char[] { 'N', 'A', 'O', 'M', 'V', 'P', 'Q', 'D' };
            for (int i = 0; i < kinds.Length; i++) customByKind[kinds[i]] = new List<string>();

            HashSet<string> accepted = new HashSet<string>(StringComparer.Ordinal);
            if (customWords != null)
            {
                for (int i = 0; i < customWords.Count; i++)
                {
                    CustomWord item = customWords[i];
                    if (item == null) continue;
                    string text = item.Text == null ? string.Empty : item.Text.Trim();
                    if (!IsValidCustomWord(text)) continue;
                    if (_builtinWords.Contains(text)) continue;
                    if (!accepted.Add(text)) continue;

                    // 所有自选词都进入意象名词池，保证它们能当主角、进标题、入正文。
                    customByKind['N'].Add(text);
                    // 看起来像抽象概念的词额外进入概念池，能出现在“所谓……不过是……”等骨架里。
                    if (text.Length <= 5 && LooksAbstract(text)) customByKind['A'].Add(text);
                }
            }

            CustomCount = accepted.Count;

            for (int p = 0; p < builtin.Length; p++)
            {
                char kind = builtin[p].Key;
                string[] builtinPool = builtin[p].Value;
                List<string> combined = new List<string>(builtinPool.Length + customByKind[kind].Count);
                combined.AddRange(builtinPool);
                combined.AddRange(customByKind[kind]);
                string[] combinedArray = combined.ToArray();
                _pools[kind] = combinedArray;

                Dictionary<int, List<string>> groupedLists = new Dictionary<int, List<string>>();
                for (int i = 0; i < combinedArray.Length; i++)
                {
                    int length = TextMetrics.CountHanCharacters(combinedArray[i]);
                    List<string> bucket;
                    if (!groupedLists.TryGetValue(length, out bucket))
                    {
                        bucket = new List<string>();
                        groupedLists[length] = bucket;
                    }

                    bucket.Add(combinedArray[i]);
                }

                Dictionary<int, string[]> grouped = new Dictionary<int, string[]>();
                foreach (KeyValuePair<int, List<string>> bucket in groupedLists)
                {
                    grouped[bucket.Key] = bucket.Value.ToArray();
                }

                _poolsByLength[kind] = grouped;
                _customPools[kind] = customByKind[kind].ToArray();
                _customSets[kind] = new HashSet<string>(customByKind[kind], StringComparer.Ordinal);
            }

            TotalWordCount = BuiltinUniqueWordCount + CustomCount;
        }

        public static LexiconData WithCustomWords(IList<CustomWord> customWords)
        {
            if (customWords == null || customWords.Count == 0) return Builtin;
            return new LexiconData(customWords);
        }

        public static bool IsValidCustomWord(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (text.Length < MinCustomWordLength || text.Length > MaxCustomWordLength) return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (!TextMetrics.IsHan(text[i])) return false;
            }

            return true;
        }

        private static bool LooksAbstract(string text)
        {
            for (int i = 0; i < AbstractSuffixes.Length; i++)
            {
                if (text.EndsWith(AbstractSuffixes[i], StringComparison.Ordinal)) return true;
            }

            return false;
        }

        public string[] Pool(char kind)
        {
            string[] pool;
            if (!_pools.TryGetValue(kind, out pool)) throw new ArgumentException("未知的词库类别：" + kind, "kind");
            return pool;
        }

        public string[] PoolOfLength(char kind, int length)
        {
            Dictionary<int, string[]> grouped;
            if (!_poolsByLength.TryGetValue(kind, out grouped)) throw new ArgumentException("未知的词库类别：" + kind, "kind");
            string[] bucket;
            if (!grouped.TryGetValue(length, out bucket)) return new string[0];
            return bucket;
        }

        public int[] AvailableLengths(char kind)
        {
            Dictionary<int, string[]> grouped = _poolsByLength[kind];
            List<int> lengths = new List<int>(grouped.Keys);
            lengths.Sort();
            return lengths.ToArray();
        }

        public string[] CustomPool(char kind)
        {
            string[] pool;
            if (!_customPools.TryGetValue(kind, out pool)) return new string[0];
            return pool;
        }

        public bool IsCustom(char kind, string word)
        {
            HashSet<string> set;
            return _customSets.TryGetValue(kind, out set) && set.Contains(word);
        }

        public bool HasCustom(char kind)
        {
            return _customPools[kind].Length > 0;
        }

        public bool ContainsBuiltin(string word)
        {
            return word != null && _builtinWords.Contains(word);
        }
    }
}
