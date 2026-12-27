using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FuCi.Core
{
    internal sealed class PoemBuildContext
    {
        private readonly List<string> _recentTemplates;

        public DeterministicRandom Random { get; private set; }
        public PoemMode Mode { get; private set; }
        public char MotifKind { get; private set; }
        public string Motif { get; private set; }
        public int MotifUses { get; set; }
        public int LineIndex { get; set; }
        public Dictionary<string, int> LastUsed { get; private set; }
        public LexiconData Lexicon { get; private set; }

        public PoemBuildContext(DeterministicRandom random, PoemMode mode, char motifKind, string motif, LexiconData lexicon)
        {
            Random = random;
            Mode = mode;
            MotifKind = motifKind;
            Motif = motif;
            Lexicon = lexicon ?? LexiconData.Builtin;
            _recentTemplates = new List<string>();
            LastUsed = new Dictionary<string, int>();
        }

        public bool IsRecentTemplate(string pattern)
        {
            return _recentTemplates.Contains(pattern);
        }

        public void RememberTemplate(string pattern)
        {
            _recentTemplates.Add(pattern);
            if (_recentTemplates.Count > 4)
            {
                _recentTemplates.RemoveAt(0);
            }
        }
    }

    /// <summary>
    /// 用“动态规划判断能否凑够字数 + 带回溯余地的随机选词”填满一行。
    /// 词库字长不一，直接乱拼会时而多一字、时而少一字；DP 只回答“剩下的长度有没有解”，
    /// 于是每一行都能精确落在计划的汉字数上。
    /// </summary>
    internal static class LineWorkshop
    {
        private const int RecentWordWindow = 5;
        private const double CustomWordChance = 0.30d;

        public static bool CanCompose(PoemMode mode, int targetLength)
        {
            return CanCompose(mode, targetLength, LexiconData.Builtin);
        }

        public static bool CanCompose(PoemMode mode, int targetLength, LexiconData lexicon)
        {
            LineTemplate[] own = TemplateCatalog.ModeLines[(int)mode];
            for (int i = 0; i < own.Length; i++)
            {
                if (CanFill(own[i], targetLength, lexicon)) return true;
            }

            for (int i = 0; i < TemplateCatalog.SharedLines.Length; i++)
            {
                if (CanFill(TemplateCatalog.SharedLines[i], targetLength, lexicon)) return true;
            }

            return false;
        }

        public static bool CanFill(LineTemplate template, int targetLength)
        {
            return CanFill(template, targetLength, LexiconData.Builtin);
        }

        public static bool CanFill(LineTemplate template, int targetLength, LexiconData lexicon)
        {
            int remainder = targetLength - template.FixedHanCharacters;
            if (remainder < 0) return false;
            bool[,] table = BuildFeasibility(template.SlotKinds, remainder, lexicon);
            return table[0, remainder];
        }

        private static bool[,] BuildFeasibility(char[] slots, int remainder, LexiconData lexicon)
        {
            bool[,] can = new bool[slots.Length + 1, remainder + 1];
            can[slots.Length, 0] = true;
            for (int slot = slots.Length - 1; slot >= 0; slot--)
            {
                int[] lengths = lexicon.AvailableLengths(slots[slot]);
                for (int left = 0; left <= remainder; left++)
                {
                    for (int k = 0; k < lengths.Length; k++)
                    {
                        int length = lengths[k];
                        if (length <= left && can[slot + 1, left - length])
                        {
                            can[slot, left] = true;
                            break;
                        }
                    }
                }
            }

            return can;
        }

        public static string ComposeLine(PoemBuildContext context, int targetLength)
        {
            // 不同字长组合偶尔会把对仗用词逼到“同词重现”；允许换模板重试，而不是退回乱码。
            for (int retry = 0; retry < 16; retry++)
            {
                LineTemplate template = SelectTemplate(context, targetLength);
                if (template == null) break;
                string text = TryFillLine(template, context, targetLength);
                if (text != null)
                {
                    context.RememberTemplate(template.Pattern);
                    return text;
                }
            }

            throw new InvalidOperationException("没有找到能写满 " + targetLength + " 字的诗行模板。");
        }

        private static LineTemplate SelectTemplate(PoemBuildContext context, int targetLength)
        {
            LineTemplate[] own = TemplateCatalog.ModeLines[(int)context.Mode];
            LineTemplate[] shared = TemplateCatalog.SharedLines;
            for (int pass = 0; pass < 2; pass++)
            {
                bool skipRecent = pass == 0;
                List<LineTemplate> ownFeasible = new List<LineTemplate>();
                List<LineTemplate> sharedFeasible = new List<LineTemplate>();

                for (int i = 0; i < own.Length; i++)
                {
                    if ((!skipRecent || !context.IsRecentTemplate(own[i].Pattern)) && CanFill(own[i], targetLength, context.Lexicon))
                    {
                        ownFeasible.Add(own[i]);
                    }
                }

                for (int i = 0; i < shared.Length; i++)
                {
                    if ((!skipRecent || !context.IsRecentTemplate(shared[i].Pattern)) && CanFill(shared[i], targetLength, context.Lexicon))
                    {
                        sharedFeasible.Add(shared[i]);
                    }
                }

                // 约七成用本腔调的专属骨架，三成用共享骨架；缺位时自动让给另一组。
                bool preferOwn = context.Random.NextDouble() < 0.72d;
                if (preferOwn)
                {
                    if (ownFeasible.Count > 0) return context.Random.Pick(ownFeasible);
                    if (sharedFeasible.Count > 0) return context.Random.Pick(sharedFeasible);
                }
                else
                {
                    if (sharedFeasible.Count > 0) return context.Random.Pick(sharedFeasible);
                    if (ownFeasible.Count > 0) return context.Random.Pick(ownFeasible);
                }
            }

            return null;
        }

        private static string TryFillLine(LineTemplate template, PoemBuildContext context, int targetLength)
        {
            int remainder = targetLength - template.FixedHanCharacters;
            if (remainder < 0) return null;
            char[] slotKinds = template.SlotKinds;
            bool[,] can = BuildFeasibility(slotKinds, remainder, context.Lexicon);
            if (!can[0, remainder]) return null;

            StringBuilder builder = new StringBuilder(targetLength + 4);
            List<string> usedInLine = new List<string>(slotKinds.Length);
            int slotIndex = 0;
            int left = remainder;

            for (int partIndex = 0; partIndex < template.Parts.Length; partIndex++)
            {
                PatternPart part = template.Parts[partIndex];
                if (!part.IsSlot)
                {
                    builder.Append(part.Text);
                    continue;
                }

                char kind = part.Kind;
                List<string> candidates = CollectCandidates(kind, left, slotIndex, can, usedInLine, false, context.Lexicon);
                candidates = PreferNaturalAspect(template, partIndex, kind, candidates, usedInLine);
                if (candidates.Count == 0)
                {
                    candidates = CollectCandidates(kind, left, slotIndex, can, usedInLine, true, context.Lexicon);
                    candidates = PreferNaturalAspect(template, partIndex, kind, candidates, usedInLine);
                    if (candidates.Count == 0) return null;
                }

                List<string> preferred = new List<string>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                {
                    string word = candidates[i];
                    int previousLine;
                    bool usedRecently = context.LastUsed.TryGetValue(word, out previousLine)
                        && context.LineIndex - previousLine <= RecentWordWindow;
                    bool isActiveMotif = word == context.Motif && context.MotifUses < 2;
                    if (!usedRecently || isActiveMotif)
                    {
                        preferred.Add(word);
                    }
                }

                if (preferred.Count == 0) preferred = candidates;

                string chosen = null;
                if (kind == context.MotifKind && candidates.Contains(context.Motif)
                    && !usedInLine.Contains(context.Motif) && context.MotifUses < 2)
                {
                    double motifChance = context.MotifUses == 0 ? 0.86d : 0.22d;
                    if (context.Random.NextDouble() < motifChance)
                    {
                        chosen = context.Motif;
                    }
                }

                if (chosen == null)
                {
                    // 用户亲手从文档里选进来的词，值得多露面：约三成机会优先从自选词里挑。
                    if (context.Lexicon.HasCustom(kind) && context.Random.NextDouble() < CustomWordChance)
                    {
                        List<string> customPreferred = new List<string>();
                        for (int i = 0; i < preferred.Count; i++)
                        {
                            if (context.Lexicon.IsCustom(kind, preferred[i])) customPreferred.Add(preferred[i]);
                        }

                        if (customPreferred.Count > 0) chosen = customPreferred[context.Random.NextInt(customPreferred.Count)];
                    }

                    if (chosen == null) chosen = preferred[context.Random.NextInt(preferred.Count)];
                }

                usedInLine.Add(chosen);
                builder.Append(chosen);
                left -= TextMetrics.CountHanCharacters(chosen);
                slotIndex++;
            }

            if (left != 0) return null;

            for (int i = 0; i < usedInLine.Count; i++)
            {
                string word = usedInLine[i];
                context.LastUsed[word] = context.LineIndex;
                if (word == context.Motif) context.MotifUses++;
            }

            return builder.ToString();
        }

        /// <summary>
        /// 只做一件小小的润色：避免“写完了了”“正在涨价了”这类助词叠罗汉。
        /// 如果严格筛选会无词可用，则退回原始候选，字数正确永远优先。
        /// </summary>
        private static List<string> PreferNaturalAspect(LineTemplate template, int partIndex, char kind,
            List<string> candidates, List<string> usedInLine)
        {
            if (kind != 'V' || candidates.Count == 0) return candidates;

            string previousLiteral = partIndex > 0 && !template.Parts[partIndex - 1].IsSlot
                ? template.Parts[partIndex - 1].Text : string.Empty;
            string nextLiteral = partIndex + 1 < template.Parts.Length && !template.Parts[partIndex + 1].IsSlot
                ? template.Parts[partIndex + 1].Text : string.Empty;

            string[] auxiliaries = new string[]
            {
                "正在", "已经", "还在", "还没有", "还没", "没有", "忘了", "学会了", "不能", "也会", "决定",
                "已", "还要", "仍在", "打算去", "负责"
            };
            bool auxiliaryBefore = false;
            for (int i = 0; i < auxiliaries.Length; i++)
            {
                if (previousLiteral.EndsWith(auxiliaries[i], StringComparison.Ordinal))
                {
                    auxiliaryBefore = true;
                    break;
                }
            }

            bool particleAfter = nextLiteral.Length > 0 && "了着过成掉".IndexOf(nextLiteral[0]) >= 0;
            if (!auxiliaryBefore && !particleAfter) return candidates;

            List<string> filtered = new List<string>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                string word = candidates[i];
                bool endsWithAspect = word.EndsWith("了", StringComparison.Ordinal)
                    || word.EndsWith("着", StringComparison.Ordinal)
                    || word.EndsWith("过", StringComparison.Ordinal);
                if (!endsWithAspect)
                {
                    filtered.Add(word);
                }
            }

            return filtered.Count > 0 ? filtered : candidates;
        }

        private static List<string> CollectCandidates(char kind, int left, int slotIndex, bool[,] can,
            List<string> usedInLine, bool allowLineReuse, LexiconData lexicon)
        {
            List<string> result = new List<string>();
            int[] lengths = lexicon.AvailableLengths(kind);
            for (int i = 0; i < lengths.Length; i++)
            {
                int length = lengths[i];
                if (length > left) continue;
                if (!can[slotIndex + 1, left - length]) continue;
                string[] bucket = lexicon.PoolOfLength(kind, length);
                for (int j = 0; j < bucket.Length; j++)
                {
                    string word = bucket[j];
                    if (!allowLineReuse && usedInLine.Contains(word)) continue;
                    result.Add(word);
                }
            }

            return result;
        }

        public static string PickPunctuation(PoemMode mode, bool isFinal, DeterministicRandom random)
        {
            string[] marks;
            int[] weights;
            switch (mode)
            {
                case PoemMode.Lyric:
                    if (isFinal)
                    {
                        marks = new string[] { "。", "……", "？", "！", "——" };
                        weights = new int[] { 60, 17, 10, 5, 8 };
                    }
                    else
                    {
                        marks = new string[] { "，", "。", "……", "？", "；", "——" };
                        weights = new int[] { 68, 13, 8, 5, 2, 4 };
                    }
                    break;
                case PoemMode.Treatise:
                    if (isFinal)
                    {
                        marks = new string[] { "。", "？", "……", "！" };
                        weights = new int[] { 82, 10, 6, 2 };
                    }
                    else
                    {
                        marks = new string[] { "，", "。", "；", "？", "……" };
                        weights = new int[] { 54, 30, 8, 4, 4 };
                    }
                    break;
                case PoemMode.Bureaucratic:
                    if (isFinal)
                    {
                        marks = new string[] { "。", "？", "……" };
                        weights = new int[] { 92, 5, 3 };
                    }
                    else
                    {
                        marks = new string[] { "，", "。", "；", "？" };
                        weights = new int[] { 50, 38, 10, 2 };
                    }
                    break;
                default:
                    if (isFinal)
                    {
                        marks = new string[] { "。", "？", "！", "……", "——" };
                        weights = new int[] { 50, 24, 8, 12, 6 };
                    }
                    else
                    {
                        marks = new string[] { "，", "。", "？", "！", "……", "——" };
                        weights = new int[] { 56, 24, 9, 4, 5, 2 };
                    }
                    break;
            }

            int total = 0;
            for (int i = 0; i < weights.Length; i++) total += weights[i];
            int pick = random.NextInt(total);
            for (int i = 0; i < weights.Length; i++)
            {
                pick -= weights[i];
                if (pick < 0) return marks[i];
            }

            return marks[0];
        }
    }

    internal static class TitleWorkshop
    {
        public static string ComposeTitle(PoemBuildContext context, ICollection<string> existingTitles)
        {
            TitleTemplate[] templates = TemplateCatalog.Titles[(int)context.Mode];
            for (int attempt = 0; attempt < 120; attempt++)
            {
                TitleTemplate template = templates[context.Random.NextInt(templates.Length)];
                string title = FillTitle(template, context);
                int length = TextMetrics.CountHanCharacters(title);
                if (length < 4 || length > 28) continue;
                if (!existingTitles.Contains(title)) return title;
            }

            // 这条兜底只在极端种子下才可能触发；它确保同批标题不重复。
            string baseTitle = FillTitle(templates[context.Random.NextInt(templates.Length)], context);
            for (int suffix = 1; suffix <= 2000; suffix++)
            {
                string candidate = baseTitle + "（其" + ToChineseNumber(suffix) + "）";
                if (!existingTitles.Contains(candidate)) return candidate;
            }

            throw new InvalidOperationException("无法生成不重复的标题。");
        }

        private static string FillTitle(TitleTemplate template, PoemBuildContext context)
        {
            StringBuilder builder = new StringBuilder();
            List<string> used = new List<string>();
            for (int partIndex = 0; partIndex < template.Parts.Length; partIndex++)
            {
                PatternPart part = template.Parts[partIndex];
                if (!part.IsSlot)
                {
                    builder.Append(part.Text);
                    continue;
                }

                char kind = part.Kind;
                string chosen = null;
                if (kind == context.MotifKind && !used.Contains(context.Motif)
                    && context.Random.NextDouble() < 0.82d)
                {
                    chosen = context.Motif;
                }

                if (chosen == null)
                {
                    string[] customPool = context.Lexicon.CustomPool(kind);
                    if (customPool.Length > 0 && context.Random.NextDouble() < 0.28d)
                    {
                        for (int tries = 0; tries < 12; tries++)
                        {
                            string customCandidate = customPool[context.Random.NextInt(customPool.Length)];
                            if (!used.Contains(customCandidate))
                            {
                                chosen = customCandidate;
                                break;
                            }
                        }
                    }

                    if (chosen == null)
                    {
                        string[] pool = context.Lexicon.Pool(kind);
                        for (int tries = 0; tries < 24; tries++)
                        {
                            string candidate = pool[context.Random.NextInt(pool.Length)];
                            if (!used.Contains(candidate) && !(candidate == context.Motif && used.Contains(context.Motif)))
                            {
                                chosen = candidate;
                                break;
                            }
                        }

                        if (chosen == null) chosen = pool[context.Random.NextInt(pool.Length)];
                    }
                }

                builder.Append(chosen);
                if (!used.Contains(chosen)) used.Add(chosen);
            }

            return builder.ToString();
        }

        private static string ToChineseNumber(int value)
        {
            string digits = "零一二三四五六七八九";
            if (value <= 0) return "零";
            if (value < 10) return digits[value].ToString();
            if (value < 20) return "十" + (value % 10 == 0 ? string.Empty : digits[value % 10].ToString());
            if (value < 100)
            {
                return digits[value / 10].ToString() + "十"
                    + (value % 10 == 0 ? string.Empty : digits[value % 10].ToString());
            }

            if (value < 1000)
            {
                int hundreds = value / 100;
                int rest = value % 100;
                string tail;
                if (rest == 0) tail = string.Empty;
                else if (rest < 10) tail = "零" + digits[rest];
                else if (rest < 20) tail = "一" + ToChineseNumber(rest);
                else tail = ToChineseNumber(rest);
                return digits[hundreds].ToString() + "百" + tail;
            }

            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
