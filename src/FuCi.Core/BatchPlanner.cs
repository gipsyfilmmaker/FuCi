using System;

namespace FuCi.Core
{
    internal sealed class BatchPlan
    {
        public int[] CharacterCounts { get; private set; }
        public int[] LineCounts { get; private set; }
        public int TotalCharacters { get; private set; }
        public int TotalLines { get; private set; }
        public int ExpectedAverageLineLength { get; private set; }
        public int ExpectedAveragePoemLength { get; private set; }

        public BatchPlan(int[] characterCounts, int[] lineCounts, int totalCharacters, int totalLines,
            int expectedAverageLineLength, int expectedAveragePoemLength)
        {
            CharacterCounts = characterCounts;
            LineCounts = lineCounts;
            TotalCharacters = totalCharacters;
            TotalLines = totalLines;
            ExpectedAverageLineLength = expectedAverageLineLength;
            ExpectedAveragePoemLength = expectedAveragePoemLength;
        }
    }

    /// <summary>
    /// 批次排版分三步，先后顺序很重要：
    /// 1. 整批正文总字数固定为“首数 × 目标每首字数”，选出最接近目标单句长度的整数总行数；
    /// 2. 把总行数分给各首诗（每首至少一行、多少有变化）；
    /// 3. 再在各首 [3×行数, 32×行数] 的容量区间里分配每首字数，并随机搬运制造长短差异。
    /// 这样不会因为先随意浮动每首字数、后来才发现行数装不下，而把平均行长明显拉偏。
    /// 平均值与目标的微小出入，只可能来自“整批总行数必须是整数”的取整。
    /// </summary>
    internal static class BatchPlanner
    {
        public static BatchPlan Create(int count, int targetLineLength, int targetPoemLength, DeterministicRandom random)
        {
            int totalCharacters = count * targetPoemLength;
            int totalLines = ChooseClosestLineTotal(
                totalCharacters,
                targetLineLength,
                count,
                totalCharacters / GenerationLimits.MinLineLength);

            int[] lineCounts = AllocateLineCounts(totalLines, count, random);
            int[] characterCounts = AllocateCharacterCounts(totalCharacters, lineCounts, targetPoemLength, random);
            return new BatchPlan(characterCounts, lineCounts, totalCharacters, totalLines,
                targetLineLength, targetPoemLength);
        }

        /// <summary>在所有可行整数行数里，挑选使“总字数 / 总行数”最接近目标的行数。</summary>
        public static int ChooseClosestLineTotal(int totalCharacters, int targetLineLength, int minimumLines, int maximumLines)
        {
            if (maximumLines < minimumLines)
            {
                throw new InvalidOperationException("可行行数区间为空。");
            }

            double ideal = totalCharacters / (double)targetLineLength;
            if (ideal <= minimumLines) return minimumLines;
            if (ideal >= maximumLines) return maximumLines;

            int from = Math.Max(minimumLines, (int)Math.Floor(ideal) - 2);
            int to = Math.Min(maximumLines, (int)Math.Ceiling(ideal) + 2);
            int best = -1;
            double bestError = double.MaxValue;
            double bestDistanceFromIdeal = double.MaxValue;
            for (int lines = from; lines <= to; lines++)
            {
                double actual = totalCharacters / (double)lines;
                double error = Math.Abs(actual - targetLineLength);
                double distance = Math.Abs(lines - ideal);
                if (error < bestError - 1e-12d
                    || (Math.Abs(error - bestError) <= 1e-12d && distance < bestDistanceFromIdeal))
                {
                    best = lines;
                    bestError = error;
                    bestDistanceFromIdeal = distance;
                }
            }

            if (best < 0) throw new InvalidOperationException("未能在可行行数区间内找到解。");
            return best;
        }

        /// <summary>
        /// 把整批总行数尽量均匀地分给各首诗：每首只相差至多一行，再打乱顺序。
        /// 不再做大幅行数搬运——那会让某首诗只剩一行，破坏“平均每首多少字”的稳定感；
        /// 诗句的长短节奏交给后面的行内字数分配来完成。
        /// </summary>
        public static int[] AllocateLineCounts(int totalLines, int count, DeterministicRandom random)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException("count");
            if (totalLines < count) throw new InvalidOperationException("总行数少于诗的本数。");

            int[] counts = new int[count];
            int baseLines = totalLines / count;
            int remainder = totalLines % count;
            for (int i = 0; i < count; i++)
            {
                counts[i] = baseLines + (i < remainder ? 1 : 0);
            }

            random.Shuffle(counts);
            return counts;
        }

        /// <summary>
        /// 按行数比例把整批汉字分给各首诗，使每首的“平均每行字数”先大致一致；
        /// 再随机搬运，但绝不越过 3×行数 与 32×行数 的边界。
        /// </summary>
        public static int[] AllocateCharacterCounts(int totalCharacters, int[] lineCounts, int targetPoemLength,
            DeterministicRandom random)
        {
            int count = lineCounts.Length;
            int totalLines = 0;
            for (int i = 0; i < count; i++) totalLines += lineCounts[i];

            int[] minimums = new int[count];
            int[] caps = new int[count];
            double[] exact = new double[count];
            int[] characters = new int[count];
            int sum = 0;

            for (int i = 0; i < count; i++)
            {
                minimums[i] = lineCounts[i] * GenerationLimits.MinLineLength;
                caps[i] = lineCounts[i] * GenerationLimits.MaxLineLength;
                exact[i] = totalCharacters * (double)lineCounts[i] / totalLines;
                int initial = (int)Math.Floor(exact[i] + 1e-12d);
                if (initial < minimums[i]) initial = minimums[i];
                if (initial > caps[i]) initial = caps[i];
                characters[i] = initial;
                sum += initial;
            }

            int guard = 0;
            while (sum < totalCharacters)
            {
                int pick = -1;
                double bestScore = double.NegativeInfinity;
                for (int i = 0; i < count; i++)
                {
                    if (characters[i] >= caps[i]) continue;
                    double score = exact[i] - characters[i];
                    if (score > bestScore + 1e-12d)
                    {
                        bestScore = score;
                        pick = i;
                    }
                }

                if (pick < 0) throw new InvalidOperationException("无法分配目标字数。");
                characters[pick]++;
                sum++;
                if (++guard > totalCharacters + count + 8) throw new InvalidOperationException("字数分配未收敛。");
            }

            while (sum > totalCharacters)
            {
                int pick = -1;
                double worstScore = double.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    if (characters[i] <= minimums[i]) continue;
                    double score = exact[i] - characters[i];
                    if (score < worstScore - 1e-12d)
                    {
                        worstScore = score;
                        pick = i;
                    }
                }

                if (pick < 0) throw new InvalidOperationException("无法回收多余字数。");
                characters[pick]--;
                sum--;
                if (++guard > totalCharacters + count + 16) throw new InvalidOperationException("字数回收未收敛。");
            }

            if (count >= 2)
            {
                // 每首只允许在各自起点附近上下浮动，避免随机搬运累积成“一首只剩 3 个字、
                // 另一首 180 个字”的极端情况。起点大致是 C 或 32×C/L，随单行目标接近上限而自然分化。
                int band = Math.Min(24, Math.Max(3, (int)Math.Round(targetPoemLength * 0.16d)));
                int[] lowers = new int[count];
                int[] uppers = new int[count];
                for (int i = 0; i < count; i++)
                {
                    lowers[i] = Math.Max(minimums[i], (int)Math.Floor(exact[i] - band));
                    uppers[i] = Math.Min(caps[i], (int)Math.Ceiling(exact[i] + band));
                    if (lowers[i] > characters[i]) lowers[i] = characters[i];
                    if (uppers[i] < characters[i]) uppers[i] = characters[i];
                }

                int maxStep = Math.Max(1, Math.Min(6, band / 3));
                int operations = Math.Min(240, count * 3);
                for (int operation = 0; operation < operations; operation++)
                {
                    int donor = random.NextInt(count);
                    int receiver = random.NextInt(count - 1);
                    if (receiver >= donor) receiver++;
                    if (random.NextInt(2) == 0)
                    {
                        int temporary = donor;
                        donor = receiver;
                        receiver = temporary;
                    }

                    int available = characters[donor] - lowers[donor];
                    int room = uppers[receiver] - characters[receiver];
                    int step = random.NextRange(1, maxStep);
                    if (step > available) step = available;
                    if (step > room) step = room;
                    if (step <= 0) continue;
                    characters[donor] -= step;
                    characters[receiver] += step;
                }
            }

            return characters;
        }

        /// <summary>
        /// 在总和、上下界都不变的前提下，用随机“搬运”制造长短句。
        /// 一行允许的字数范围为 3–32；平均值的轻微偏离只来自取整。
        /// </summary>
        public static int[] DistributeLineLengths(int characters, int lineCount, DeterministicRandom random)
        {
            if (lineCount <= 0) throw new ArgumentOutOfRangeException("lineCount");
            if (characters < lineCount * GenerationLimits.MinLineLength ||
                characters > lineCount * GenerationLimits.MaxLineLength)
            {
                throw new InvalidOperationException("字数与行数不匹配，无法排版。");
            }

            int baseLength = characters / lineCount;
            int remainder = characters % lineCount;
            int[] lengths = new int[lineCount];
            for (int i = 0; i < lineCount; i++)
            {
                lengths[i] = baseLength + (i < remainder ? 1 : 0);
            }

            random.Shuffle(lengths);

            if (lineCount >= 2)
            {
                int operations = Math.Min(160, Math.Max(8, lineCount * 3));
                for (int operation = 0; operation < operations; operation++)
                {
                    int donor = random.NextInt(lineCount);
                    int receiver = random.NextInt(lineCount - 1);
                    if (receiver >= donor) receiver++;
                    if (random.NextInt(2) == 0)
                    {
                        int temporary = donor;
                        donor = receiver;
                        receiver = temporary;
                    }

                    int available = lengths[donor] - GenerationLimits.MinLineLength;
                    int room = GenerationLimits.MaxLineLength - lengths[receiver];
                    int step = random.NextRange(1, 4);
                    if (step > available) step = available;
                    if (step > room) step = room;
                    if (step <= 0) continue;

                    lengths[donor] -= step;
                    lengths[receiver] += step;
                }
            }

            return lengths;
        }
    }
}
