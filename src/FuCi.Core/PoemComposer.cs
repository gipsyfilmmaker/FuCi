using System;
using System.Collections.Generic;
using System.Threading;

namespace FuCi.Core
{
    internal static class PoemComposer
    {
        public static PoemBatch Compose(GenerationRequest request, int seed, LexiconData lexicon,
            CancellationToken cancellationToken)
        {
            GenerationRequestValidator.Validate(request);
            if (lexicon == null) lexicon = LexiconData.Builtin;
            DeterministicRandom random = new DeterministicRandom(seed);
            BatchPlan plan = BatchPlanner.Create(
                request.Count,
                request.AverageLineLength,
                request.AveragePoemLength,
                random);

            List<Poem> poems = new List<Poem>(request.Count);
            HashSet<string> existingTitles = new HashSet<string>(StringComparer.Ordinal);
            List<int> modeBag = new List<int>(4);

            for (int poemIndex = 0; poemIndex < request.Count; poemIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                PoemMode mode = NextMode(modeBag, random);
                char motifKind;
                string motif = PickMotif(mode, random, lexicon, out motifKind);
                PoemBuildContext context = new PoemBuildContext(random, mode, motifKind, motif, lexicon);

                string title = TitleWorkshop.ComposeTitle(context, existingTitles);
                existingTitles.Add(title);

                int[] lineLengths = BatchPlanner.DistributeLineLengths(
                    plan.CharacterCounts[poemIndex], plan.LineCounts[poemIndex], random);
                bool[] stanzaEnds = PlanStanzas(lineLengths.Length, random);
                List<PoemLine> lines = new List<PoemLine>(lineLengths.Length);

                for (int lineIndex = 0; lineIndex < lineLengths.Length; lineIndex++)
                {
                    if ((lineIndex & 15) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    string body = LineWorkshop.ComposeLine(context, lineLengths[lineIndex]);
                    int actualCharacters = TextMetrics.CountHanCharacters(body);
                    if (actualCharacters != lineLengths[lineIndex])
                    {
                        throw new InvalidOperationException(
                            string.Format("诗行字数偏离计划：期望 {0}，实际 {1}。", lineLengths[lineIndex], actualCharacters));
                    }

                    bool isFinal = lineIndex == lineLengths.Length - 1;
                    string punctuation = LineWorkshop.PickPunctuation(mode, isFinal, random);
                    lines.Add(new PoemLine(body + punctuation, stanzaEnds[lineIndex]));
                    context.LineIndex++;
                }

                Poem poem = new Poem(title, TemplateCatalog.StyleKeys[(int)mode],
                    TemplateCatalog.StyleNames[(int)mode], lines);
                if (poem.CharacterCount != plan.CharacterCounts[poemIndex])
                {
                    throw new InvalidOperationException("诗稿字数偏离批次计划。");
                }

                poems.Add(poem);
            }

            return new PoemBatch(poems, request, seed);
        }

        private static PoemMode NextMode(List<int> bag, DeterministicRandom random)
        {
            if (bag.Count == 0)
            {
                for (int i = 0; i < TemplateCatalog.StyleCount; i++)
                {
                    bag.Add(i);
                }

                random.Shuffle(bag);
            }

            int index = bag.Count - 1;
            int mode = bag[index];
            bag.RemoveAt(index);
            return (PoemMode)mode;
        }

        private static string PickMotif(PoemMode mode, DeterministicRandom random, LexiconData lexicon, out char kind)
        {
            double roll = random.NextDouble();
            switch (mode)
            {
                case PoemMode.Lyric:
                    kind = 'N';
                    break;
                case PoemMode.Treatise:
                    kind = roll < 0.62d ? 'A' : 'N';
                    break;
                case PoemMode.Bureaucratic:
                    kind = roll < 0.66d ? 'O' : 'N';
                    break;
                default:
                    if (roll < 0.45d) kind = 'N';
                    else if (roll < 0.72d) kind = 'O';
                    else kind = 'P';
                    break;
            }

            string[] customPool = lexicon.CustomPool(kind);
            if (customPool.Length > 0 && random.NextDouble() < 0.35d)
            {
                return customPool[random.NextInt(customPool.Length)];
            }

            string[] pool = lexicon.Pool(kind);
            return pool[random.NextInt(pool.Length)];
        }

        private static bool[] PlanStanzas(int lineCount, DeterministicRandom random)
        {
            bool[] ends = new bool[lineCount];
            int remaining = lineCount;
            int cursor = 0;
            while (remaining > 0)
            {
                int size;
                if (remaining <= 6)
                {
                    size = remaining;
                }
                else
                {
                    int upper = Math.Min(6, remaining - 3);
                    size = random.NextRange(3, upper);
                }

                cursor += size;
                ends[cursor - 1] = true;
                remaining -= size;
            }

            return ends;
        }
    }
}
