using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FuCi.Core;

namespace FuCi.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> Failures = new List<string>();
        private static readonly MosaicPoemGenerator Generator = new MosaicPoemGenerator();

        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            string filter = args.Length > 0 ? args[0].ToLowerInvariant() : "all";

            Run(filter, "lexicon", TestLexicon);
            Run(filter, "documents", TestDocumentReaders);
            Run(filter, "extractor", TestNounExtractor);
            Run(filter, "nounhunter", TestNounHunterImport);
            Run(filter, "custom", TestCustomWordLexicon);
            Run(filter, "templates", TestTemplates);
            Run(filter, "metrics", TestMetricsAndValidation);
            Run(filter, "determinism", TestDeterminism);
            Run(filter, "grid", TestParameterGrid);
            Run(filter, "performance", TestWorstCasePerformance);
            Run(filter, "formatter", TestFormatter);
            Run(filter, "sample", PrintSamples);

            Console.WriteLine();
            Console.WriteLine("==== FuCi.Core test summary ====");
            Console.WriteLine("Passed checks: " + _passed);
            Console.WriteLine("Failed checks: " + _failed);
            for (int i = 0; i < Failures.Count; i++)
            {
                Console.WriteLine("  - " + Failures[i]);
            }

            return _failed == 0 ? 0 : 1;
        }

        private static void Run(string filter, string name, Action test)
        {
            if (filter != "all" && filter != name) return;
            Console.WriteLine();
            Console.WriteLine("---- " + name + " ----");
            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                test();
            }
            catch (Exception exception)
            {
                Check(false, name + " threw " + exception);
            }

            watch.Stop();
            Console.WriteLine("[" + name + "] " + watch.ElapsedMilliseconds + " ms");
        }

        private static void Check(bool condition, string message)
        {
            if (condition)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Failures.Add(message);
                Console.WriteLine("  FAIL: " + message);
            }
        }

        private static PoemBatch Generate(int count, int lineLength, int poemLength, int seed)
        {
            GenerationRequest request = new GenerationRequest();
            request.Count = count;
            request.AverageLineLength = lineLength;
            request.AveragePoemLength = poemLength;
            request.Seed = seed;
            return Generator.GenerateAsync(request, CancellationToken.None).GetAwaiter().GetResult();
        }

        private static void TestLexicon()
        {
            KeyValuePair<char, string[]>[] pools = Lexicon.AllPools();
            Check(pools.Length == 8, "应存在 8 个词库类别。");
            for (int p = 0; p < pools.Length; p++)
            {
                string[] words = pools[p].Value;
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                int minLength = int.MaxValue;
                int maxLength = 0;
                for (int i = 0; i < words.Length; i++)
                {
                    string word = words[i];
                    bool onlyHan = word.Length > 0;
                    for (int c = 0; c < word.Length; c++)
                    {
                        if (!TextMetrics.IsHan(word[c])) onlyHan = false;
                    }

                    Check(onlyHan, "词条只能含汉字：" + word);
                    Check(seen.Add(word), "词库 " + pools[p].Key + " 出现重复词条：" + word);
                    if (word.Length < minLength) minLength = word.Length;
                    if (word.Length > maxLength) maxLength = word.Length;
                }
            }

            Console.WriteLine("  lexicon entries: " + TotalLexiconEntries());
            foreach (char kind in new char[] { 'N', 'A', 'O', 'M', 'V', 'P', 'Q', 'D' })
            {
                Console.WriteLine("  " + kind + ": " + Lexicon.Pool(kind).Length + " entries");
            }
        }

        private static int TotalLexiconEntries()
        {
            int total = 0;
            KeyValuePair<char, string[]>[] pools = Lexicon.AllPools();
            for (int i = 0; i < pools.Length; i++) total += pools[i].Value.Length;
            return total;
        }

        private static string FixturePath(string name)
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = new string[]
            {
                Path.Combine(Path.Combine(baseDirectory, "Fixtures"), name),
                Path.Combine(Path.Combine(Path.Combine(baseDirectory, ".."), "src\\FuCi.Tests\\Fixtures"), name)
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return Path.GetFullPath(candidates[i]);
            }

            throw new FileNotFoundException("Missing test fixture: " + name);
        }

        private static void TestDocumentReaders()
        {
            string[] files = new string[]
            {
                "test_chinese.md", "test_mixed.docx", "test_slides.pptx", "test_data.xlsx",
                "test.rtf", "test_article.html", "test_book.epub"
            };
            for (int i = 0; i < files.Length; i++)
            {
                string path = FixturePath(files[i]);
                string text = string.Empty;
                Exception error = Capture(delegate { text = DocumentTextReader.Read(path).Text; });
                Check(error == null, "应能读取测试文档 " + files[i] + "：" + Describe(error));
                if (error != null) continue;
                Check(text.Length > 0, files[i] + " 应读出非空文本。");
                Check(TextMetrics.CountHanCharacters(text) > 10 || (files[i] == "test.rtf" && TextMetrics.CountHanCharacters(text) >= 4),
                    files[i] + " 应包含中文内容。");
                Check(text.Contains("人工智能"), files[i] + " 应包含“人工智能”。");
                Console.WriteLine("  " + files[i] + " -> " + TextMetrics.CountHanCharacters(text) + " Han chars");
            }

            Exception pdfError = Capture(delegate { DocumentTextReader.Read(FixturePath("test_chinese.pdf")); });
            Check(pdfError is DocumentExtractionException && pdfError.Message.Contains("名词猎手"),
                "PDF 应给出与名词猎手联动的提示，实际：" + Describe(pdfError));

            string markdown = DocumentTextReader.Read(FixturePath("test_chinese.md")).Text;
            Check(markdown.Contains("数据分析"), "Markdown 正文应保留中文。");
        }

        private static ExtractedNoun FindCandidate(NounExtractionResult result, string text)
        {
            for (int i = 0; i < result.Candidates.Count; i++)
            {
                if (result.Candidates[i].Text == text) return result.Candidates[i];
            }

            return null;
        }

        private static void TestNounExtractor()
        {
            List<string> paths = new List<string>();
            paths.Add(FixturePath("test_chinese.md"));
            NounExtractionResult result = NounExtractor.ExtractFiles(paths, new List<string> { "产品经理" });
            Check(result.FailedFileCount == 0, "抽取示例 Markdown 不应失败。");
            Check(result.Candidates.Count >= 12, "示例 Markdown 应抽出足够候选名词，实际 " + result.Candidates.Count);
            Check(FindCandidate(result, "产品经理") == null, "已在词库里的词不应再次成为候选。");
            string[] expected = new string[]
            {
                "工程师", "数据分析", "用户体验", "人工智能", "机器学习", "深度学习", "神经网络",
                "自然语言处理", "知识图谱", "大数据技术", "算法", "模型", "语言", "计算机"
            };
            int found = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                if (FindCandidate(result, expected[i]) != null) found++;
                else Console.WriteLine("  (not found, tolerating) " + expected[i]);
            }

            Check(found >= expected.Length - 2, "示例文档应命中绝大多数预期名词，实际 " + found + "/" + expected.Length);
            for (int i = 0; i < result.Candidates.Count; i++)
            {
                ExtractedNoun item = result.Candidates[i];
                Check(LexiconData.IsValidCustomWord(item.Text), "候选词必须是 2–6 个汉字：" + item.Text);
                Check(item.Count >= 1 && item.TypeName.Length > 0, "候选词应有次数和类型。");
                if (i > 0) Check(result.Candidates[i - 1].Count >= item.Count, "候选结果应按出现次数倒序。");
            }

            Console.WriteLine("  sample candidates: " + string.Join(" / ", CandidateTexts(result, 18)));

            string[] formats = new string[]
            {
                "test_chinese.md", "test_mixed.docx", "test_slides.pptx", "test_data.xlsx", "test_article.html", "test_book.epub"
            };
            List<string> multiPaths = new List<string>();
            for (int i = 0; i < formats.Length; i++) multiPaths.Add(FixturePath(formats[i]));
            NounExtractionResult multi = NounExtractor.ExtractFiles(multiPaths, new List<string> { "人工智能", "机器学习" });
            Check(multi.Documents.Count == formats.Length, "多个文档应逐个列出读取摘要。");
            Check(multi.FailedFileCount == 0, "六种测试格式均应读取成功。");
            Check(multi.TotalCharacters > 500, "多文档抽取应统计汉字数。");
            Check(multi.Candidates.Count >= 25, "多文档抽取应合并得到更多候选词，实际 " + multi.Candidates.Count);
            Check(FindCandidate(multi, "人工智能") == null, "已有词（人工智能）应从候选中排除。");
            Check(FindCandidate(multi, "工程师") != null, "跨文档合并后应保留工程师。");

            HashSet<string> texts = new HashSet<string>();
            for (int i = 0; i < multi.Candidates.Count; i++)
            {
                Check(texts.Add(multi.Candidates[i].Text), "候选中不应出现重复词：" + multi.Candidates[i].Text);
                Check(multi.Candidates[i].DocumentCount >= 1 && multi.Candidates[i].DocumentCount <= formats.Length,
                    "候选词的文件计数应在合理范围内。");
            }

            NounExtractionResult bad = NounExtractor.ExtractFiles(new string[] { FixturePath("test_chinese.pdf") }, null);
            Check(bad.FailedFileCount == 1 && bad.Documents[0].Error.Contains("名词猎手"),
                "PDF 在批量抽取中应报告可读的失败原因。");
        }

        private static string[] CandidateTexts(NounExtractionResult result, int count)
        {
            int take = Math.Min(count, result.Candidates.Count);
            string[] values = new string[take];
            for (int i = 0; i < take; i++) values[i] = result.Candidates[i].Text + "×" + result.Candidates[i].Count;
            return values;
        }

        private static void TestNounHunterImport()
        {
            string[] files = new string[] { "nounhunter-export.txt", "nounhunter-export.csv", "nounhunter-export.xlsx" };
            for (int i = 0; i < files.Length; i++)
            {
                IList<ExtractedNoun> list = null;
                Exception error = Capture(delegate { list = NounHunterListImporter.ImportFile(FixturePath(files[i])); });
                Check(error == null, "应能导入名词猎手清单 " + files[i] + "：" + Describe(error));
                if (error != null) continue;
                Dictionary<string, ExtractedNoun> map = new Dictionary<string, ExtractedNoun>();
                for (int k = 0; k < list.Count; k++)
                {
                    map[list[k].Text] = list[k];
                    Check(LexiconData.IsValidCustomWord(list[k].Text), "导入词必须是 2–6 个汉字：" + list[k].Text);
                    Check(list[k].Source == "名词猎手", "导入词应标记来源为名词猎手。");
                }

                Check(map.Count == list.Count, files[i] + " 导入结果不应重复。");
                ExtractedNoun manager;
                Check(map.TryGetValue("产品经理", out manager) && manager.Count == 2 && manager.TypeName == "普通名词",
                    files[i] + " 应保留“产品经理”的次数与类型。");
                ExtractedNoun ai;
                Check(map.TryGetValue("人工智能", out ai) && ai.Count == 1, files[i] + " 应包含人工智能。");
                Check(map.ContainsKey("自然语言处理") && map.ContainsKey("数据分析") && map.ContainsKey("知识图谱"),
                    files[i] + " 应包含主要领域名词。");
                Check(!map.ContainsKey("OpenAI"), files[i] + " 只收录汉语词条，应跳过 OpenAI。");
                Console.WriteLine("  " + files[i] + " -> " + list.Count + " imported candidates");
            }

            IList<ExtractedNoun> plain = NounHunterListImporter.ImportText("量子花园\n赛博禅意，星舰\n一个非常长的超过六个汉字的词条\n123");
            HashSet<string> plainTexts = new HashSet<string>();
            for (int i = 0; i < plain.Count; i++) plainTexts.Add(plain[i].Text);
            Check(plainTexts.Contains("量子花园") && plainTexts.Contains("赛博禅意") && plainTexts.Contains("星舰"),
                "两行/分隔的普通词表也应能导入。");
            Check(!plainTexts.Contains("一个非常长的超过六个汉字的词条"), "超过 6 个汉字的词条应被忽略。");
        }

        private static void TestCustomWordLexicon()
        {
            Check(LexiconData.Builtin.BuiltinUniqueWordCount == 2472,
                "内置去重词数应为 2472，实际 " + LexiconData.Builtin.BuiltinUniqueWordCount);
            GenerationRequest request = MakeRequest(8, 10, 96);
            request.Seed = 777;
            PoemBatch baseline = Generator.GenerateAsync(request, CancellationToken.None).GetAwaiter().GetResult();
            string baselineText = PoemFormatter.FormatPlainText(baseline);

            MosaicPoemGenerator customGenerator = new MosaicPoemGenerator();
            Check(customGenerator.CustomWordCount == 0 && customGenerator.TotalWordCount == 2472, "新生成器的自选词应为空。");
            List<CustomWord> words = new List<CustomWord>();
            words.Add(new CustomWord("量子花园", 9, "测试文档"));
            words.Add(new CustomWord("赛博禅意", 4, "测试文档"));
            words.Add(new CustomWord("星舰算法", 2, "手动"));
            words.Add(new CustomWord("月亮", 5, "内置重复"));
            words.Add(new CustomWord("AB", 2, "非法"));
            words.Add(new CustomWord("七个汉字的词条", 2, "非法"));
            words.Add(new CustomWord("量子花园", 3, "重复"));
            customGenerator.ReplaceCustomWords(words);
            Check(customGenerator.CustomWordCount == 3, "应只接受 3 个合法且不重复的自选词，实际 " + customGenerator.CustomWordCount);
            Check(customGenerator.TotalWordCount == 2475, "词库总数应为 2472 + 3。");

            PoemBatch customBatch = customGenerator.GenerateAsync(request, CancellationToken.None).GetAwaiter().GetResult();
            string customText = PoemFormatter.FormatPlainText(customBatch);
            Check(customText != baselineText, "加入自选词后，同一种子应得到不同的诗稿。");
            PoemBatch customAgain = customGenerator.GenerateAsync(request, CancellationToken.None).GetAwaiter().GetResult();
            Check(PoemFormatter.FormatPlainText(customAgain) == customText, "加入自选词后，相同种子仍应可复现。");
            ValidateBatch(customBatch, 8, 10, 96, 777, true);

            int hits = 0;
            int quantumHits = 0;
            for (int seed = 1; seed <= 28; seed++)
            {
                GenerationRequest sampleRequest = MakeRequest(8, 10, 104 + (seed % 5) * 4);
                sampleRequest.Seed = seed;
                PoemBatch sample = customGenerator.GenerateAsync(sampleRequest, CancellationToken.None).GetAwaiter().GetResult();
                string formatted = PoemFormatter.FormatPlainText(sample);
                int count = CountOccurrences(formatted, "量子花园");
                quantumHits += count;
                hits += count + CountOccurrences(formatted, "赛博禅意") + CountOccurrences(formatted, "星舰算法");
            }

            Console.WriteLine("  custom word hits over 28 batches: total=" + hits + ", 量子花园=" + quantumHits);
            Check(hits >= 12, "自选词应明显出现在后续诗稿中，实际命中 " + hits + " 次。");
            Check(quantumHits >= 3, "单个自选词不应被词海淹没，实际命中 " + quantumHits + " 次。");

            customGenerator.ReplaceCustomWords(new List<CustomWord>());
            Check(customGenerator.CustomWordCount == 0 && customGenerator.TotalWordCount == 2472, "清空自选词应恢复内置词数。");
            PoemBatch restored = customGenerator.GenerateAsync(request, CancellationToken.None).GetAwaiter().GetResult();
            Check(PoemFormatter.FormatPlainText(restored) == baselineText, "清空自选词后，同一颗种子应回到内置词库的结果。");

            string testDataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-data");
            Directory.CreateDirectory(testDataDirectory);
            string temp = Path.Combine(testDataDirectory, "fuchi-lexicon-test-" + Guid.NewGuid().ToString("N") + ".tsv");
            try
            {
                CustomLexiconStore.Save(temp, words);
                IList<CustomWord> loaded = CustomLexiconStore.Load(temp);
                Check(loaded.Count == 3, "自选词库存取应只保留 3 个有效词，实际 " + loaded.Count);
                HashSet<string> loadedTexts = new HashSet<string>();
                for (int i = 0; i < loaded.Count; i++) loadedTexts.Add(loaded[i].Text);
                Check(loadedTexts.Contains("量子花园") && loadedTexts.Contains("赛博禅意") && loadedTexts.Contains("星舰算法"),
                    "自选词库存取应保留全部有效词。");
                CustomLexiconStore.Save(temp, new List<CustomWord>());
                Check(CustomLexiconStore.Load(temp).Count == 0, "保存空词库应清空文件内容。");
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static int CountOccurrences(string text, string pattern)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(pattern)) return 0;
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(pattern, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += pattern.Length;
            }

            return count;
        }

        private static void TestTemplates()
        {
            for (int modeIndex = 0; modeIndex < TemplateCatalog.StyleCount; modeIndex++)
            {
                PoemMode mode = (PoemMode)modeIndex;
                List<int> missing = new List<int>();
                for (int length = GenerationLimits.MinLineLength; length <= GenerationLimits.MaxLineLength; length++)
                {
                    if (!LineWorkshop.CanCompose(mode, length)) missing.Add(length);
                }

                Check(missing.Count == 0,
                    "腔调 " + TemplateCatalog.StyleNames[modeIndex] + " 缺少可行行长的模板，长度：" + string.Join(",", missing));
                Console.WriteLine("  " + TemplateCatalog.StyleNames[modeIndex] + ": "
                    + TemplateCatalog.ModeLines[modeIndex].Length + " own + "
                    + TemplateCatalog.SharedLines.Length + " shared templates; title templates "
                    + TemplateCatalog.Titles[modeIndex].Length);
            }

            HashSet<string> seenPatterns = new HashSet<string>();
            List<LineTemplate> all = new List<LineTemplate>(TemplateCatalog.SharedLines);
            for (int mode = 0; mode < TemplateCatalog.ModeLines.Length; mode++) all.AddRange(TemplateCatalog.ModeLines[mode]);
            for (int i = 0; i < all.Count; i++)
            {
                Check(seenPatterns.Add(all[i].Pattern), "重复的行模板：" + all[i].Pattern);
            }

            Check(TitleWorkshopCanFillAllModes(), "每个腔调的标题模板都应能生成至少一个合法标题。");
        }

        private static bool TitleWorkshopCanFillAllModes()
        {
            try
            {
                for (int mode = 0; mode < TemplateCatalog.StyleCount; mode++)
                {
                    DeterministicRandom random = new DeterministicRandom(1234 + mode);
                    string[] pool = Lexicon.Pool('N');
                    PoemBuildContext context = new PoemBuildContext(random, (PoemMode)mode, 'N', pool[0], LexiconData.Builtin);
                    HashSet<string> titles = new HashSet<string>();
                    for (int i = 0; i < 30; i++)
                    {
                        string title = TitleWorkshop.ComposeTitle(context, titles);
                        if (TextMetrics.CountHanCharacters(title) < 4) return false;
                        titles.Add(title);
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TestMetricsAndValidation()
        {
            Check(TextMetrics.CountHanCharacters("月亮，ABC 123。") == 2, "字数只统计汉字。");
            Check(TextMetrics.CountHanCharacters("《月亮》\r\n……") == 2, "书名号、标点、换行为 0 字。");
            Check(TextMetrics.CountHanCharacters(null) == 0, "null 文本为 0 字。");

            int[] validCounts = { 1, 12, GenerationLimits.MaxCount };
            for (int i = 0; i < validCounts.Length; i++)
            {
                GenerationRequest valid = new GenerationRequest();
                valid.Count = validCounts[i];
                Exception error = Capture(delegate { GenerationRequestValidator.Validate(valid); });
                Check(error == null, "合法数量应通过验证：" + validCounts[i]);
            }

            AssertInvalid(null, typeof(ArgumentNullException), "null 请求");
            AssertInvalid(MakeRequest(0, 10, 96), typeof(ArgumentOutOfRangeException), "数量 0");
            AssertInvalid(MakeRequest(GenerationLimits.MaxCount + 1, 10, 96), typeof(ArgumentOutOfRangeException), "数量超出上限");
            AssertInvalid(MakeRequest(12, 3, 96), typeof(ArgumentOutOfRangeException), "行均长 3");
            AssertInvalid(MakeRequest(12, 25, 96), typeof(ArgumentOutOfRangeException), "行均长 25");
            AssertInvalid(MakeRequest(12, 10, 23), typeof(ArgumentOutOfRangeException), "首均长 23");
            AssertInvalid(MakeRequest(12, 10, GenerationLimits.MaxAveragePoemLength + 1), typeof(ArgumentOutOfRangeException), "首均长超出上限");

            Exception asyncError = Capture(delegate
            {
                Generator.GenerateAsync(MakeRequest(0, 10, 96), CancellationToken.None).GetAwaiter().GetResult();
            });
            Check(asyncError is ArgumentOutOfRangeException, "生成器应通过 Task 返回参数验证错误，实际：" + Describe(asyncError));

            CancellationTokenSource source = new CancellationTokenSource();
            source.Cancel();
            Task<PoemBatch> canceled = Generator.GenerateAsync(MakeRequest(4, 10, 60), source.Token);
            bool observedCancellation = false;
            try
            {
                canceled.GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                observedCancellation = true;
            }

            Check(canceled.IsCanceled && observedCancellation, "已取消的令牌应得到取消的 Task。");
        }

        private static GenerationRequest MakeRequest(int count, int lineLength, int poemLength)
        {
            GenerationRequest request = new GenerationRequest();
            request.Count = count;
            request.AverageLineLength = lineLength;
            request.AveragePoemLength = poemLength;
            return request;
        }

        private static void AssertInvalid(GenerationRequest request, Type expectedType, string label)
        {
            Exception error = Capture(delegate { GenerationRequestValidator.Validate(request); });
            Check(error != null && expectedType.IsInstanceOfType(error), "参数验证失败（" + label + "）：" + Describe(error));
        }

        private static Exception Capture(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        private static string Describe(Exception exception)
        {
            return exception == null ? "无异常" : exception.GetType().Name + ": " + exception.Message;
        }

        private static void TestDeterminism()
        {
            PoemBatch first = Generate(12, 10, 100, 20261220);
            PoemBatch second = Generate(12, 10, 100, 20261220);
            string firstText = PoemFormatter.FormatPlainText(first);
            string secondText = PoemFormatter.FormatPlainText(second);
            Check(first.Seed == 20261220, "显式种子应写回批次。");
            Check(firstText == secondText, "同种子应逐字一致。");
            Check(first.Request.Seed == 20261220, "批次应保留有效请求种子。");

            GenerationRequest replay = first.CreateReplayRequest();
            PoemBatch third = Generator.GenerateAsync(replay, CancellationToken.None).GetAwaiter().GetResult();
            Check(PoemFormatter.FormatPlainText(third) == firstText, "回放请求应复现同一批诗。");

            first.Request.Count = 1;
            Check(second.Request.Count == 12, "批次请求应为独立拷贝。");

            PoemBatch otherSeed = Generate(12, 10, 100, 20261221);
            Check(PoemFormatter.FormatPlainText(otherSeed) != firstText, "不同种子应得到不同诗稿。");

            PoemBatch noSeedA = Generator.GenerateAsync(MakeRequest(8, 10, 80), CancellationToken.None).GetAwaiter().GetResult();
            PoemBatch noSeedB = Generator.GenerateAsync(MakeRequest(8, 10, 80), CancellationToken.None).GetAwaiter().GetResult();
            Check(noSeedA.Seed != noSeedB.Seed || PoemFormatter.FormatPlainText(noSeedA) != PoemFormatter.FormatPlainText(noSeedB),
                "不指定种子时，两次生成应有变化。");

            Check(noSeedA.Request.Seed == noSeedA.Seed, "未指定种子时，实际种子应写回批次。");
            Check(noSeedA.CreateReplayRequest().Seed == noSeedA.Seed, "回放未指定种子的批次应能复现。");

            bool allModesSeen = false;
            if (first.Poems.Count >= 4)
            {
                HashSet<string> styles = new HashSet<string>();
                for (int i = 0; i < first.Poems.Count; i++) styles.Add(first.Poems[i].StyleKey);
                allModesSeen = styles.Count == 4;
            }

            Check(allModesSeen, "12 首的一批应覆盖全部四种腔调。");

            HashSet<string> bodies = new HashSet<string>();
            for (int i = 0; i < first.Poems.Count; i++)
            {
                StringBuilder builder = new StringBuilder();
                for (int j = 0; j < first.Poems[i].Lines.Count; j++) builder.Append(first.Poems[i].Lines[j].Text);
                bodies.Add(builder.ToString());
            }

            Check(bodies.Count == first.Poems.Count, "同批诗稿正文不应整首重复。");
        }

        private static void TestParameterGrid()
        {
            Stopwatch watch = Stopwatch.StartNew();
            int batches = 0;
            double maxDeviationCount1 = 0d;
            double maxDeviationCount2 = 0d;
            double maxDeviationWide = 0d;

            int[] exhaustiveCounts = new int[] { 1, 2 };
            for (int cIndex = 0; cIndex < exhaustiveCounts.Length; cIndex++)
            {
                int count = exhaustiveCounts[cIndex];
                for (int line = GenerationLimits.MinAverageLineLength; line <= GenerationLimits.MaxAverageLineLength; line++)
                {
                    for (int poem = GenerationLimits.MinAveragePoemLength; poem <= GenerationLimits.MaxAveragePoemLength; poem++)
                    {
                        int seed = unchecked(0x5F3759DF ^ (count * 1000003) ^ (line * 9176) ^ (poem * 131));
                        PoemBatch batch;
                        try
                        {
                            batch = Generate(count, line, poem, seed);
                        }
                        catch (Exception exception)
                        {
                            Check(false, "[grid] generation threw for count=" + count + " line=" + line + " poem=" + poem + " seed=" + seed + ": " + exception);
                            return;
                        }

                        ValidateBatch(batch, count, line, poem, seed, true);
                        double deviation = Math.Abs(batch.AverageLineLength - line);
                        if (count == 1) maxDeviationCount1 = Math.Max(maxDeviationCount1, deviation);
                        else maxDeviationCount2 = Math.Max(maxDeviationCount2, deviation);
                        batches++;
                    }
                }
            }

            Console.WriteLine("  exhaustive count=1,2 grid: " + batches + " batches in " + watch.ElapsedMilliseconds + " ms");
            Console.WriteLine("  max |avg line - target|: count1=" + maxDeviationCount1.ToString("0.000", CultureInfo.InvariantCulture)
                + ", count2=" + maxDeviationCount2.ToString("0.000", CultureInfo.InvariantCulture));

            watch.Restart();
            int[] wideCounts = new int[] { 3, 7, 24, GenerationLimits.MaxCount };
            int[] poemSamples = new int[] { 24, 25, 40, 57, 96, 119, 120, 239, 320, 359, 360 };
            int wideBatches = 0;
            for (int cIndex = 0; cIndex < wideCounts.Length; cIndex++)
            {
                int count = wideCounts[cIndex];
                for (int pIndex = 0; pIndex < poemSamples.Length; pIndex++)
                {
                    int poem = poemSamples[pIndex];
                    for (int line = GenerationLimits.MinAverageLineLength; line <= GenerationLimits.MaxAverageLineLength; line++)
                    {
                        int seed = unchecked(0x1234567 ^ (count * 1000003) ^ (line * 9176) ^ (poem * 131));
                        PoemBatch batch;
                        try
                        {
                            batch = Generate(count, line, poem, seed);
                        }
                        catch (Exception exception)
                        {
                            Check(false, "[wide grid] generation threw for count=" + count + " line=" + line + " poem=" + poem + " seed=" + seed + ": " + exception);
                            return;
                        }

                        ValidateBatch(batch, count, line, poem, seed, true);
                        double deviation = Math.Abs(batch.AverageLineLength - line);
                        maxDeviationWide = Math.Max(maxDeviationWide, deviation);
                        wideBatches++;
                    }
                }
            }

            batches += wideBatches;
            Console.WriteLine("  sampled counts 3,7,24," + GenerationLimits.MaxCount + ": " + wideBatches + " batches in " + watch.ElapsedMilliseconds + " ms");
            Console.WriteLine("  max |avg line - target| (wide sample)=" + maxDeviationWide.ToString("0.000", CultureInfo.InvariantCulture));
            Console.WriteLine("  total validated batches: " + batches);
        }

        private static void ValidateBatch(PoemBatch batch, int count, int targetLine, int targetPoem, int seed, bool checkBestAverage)
        {
            string tag = "[count=" + count + " line=" + targetLine + " poem=" + targetPoem + " seed=" + seed + "] ";
            Check(batch.Poems.Count == count, tag + "首数不符。");
            if (batch.Poems.Count != count) return;
            Check(batch.TotalCharacters == count * targetPoem, tag + "整批正文总字数应精确等于 首数×目标每首字数。");
            Check(Math.Abs(batch.AveragePoemLength - targetPoem) < 1e-9d, tag + "平均每首字数应精确命中目标。");
            Check(batch.TotalLines > 0, tag + "总行数应大于 0。");
            Check(Math.Abs(batch.AverageLineLength - batch.TotalCharacters / (double)batch.TotalLines) < 1e-12d, tag + "平均行长统计口径不一致。");

            int totalCharacters = 0;
            int totalLines = 0;
            for (int i = 0; i < batch.Poems.Count; i++)
            {
                Poem poem = batch.Poems[i];
                string where = tag + "poem#" + (i + 1) + " ";
                Check(poem.Lines.Count > 0 && poem.LineCount == poem.Lines.Count, where + "行数不符。");
                Check(!string.IsNullOrEmpty(poem.Title) && poem.Title.IndexOf('\n') < 0 && poem.Title.IndexOf('\r') < 0, where + "标题无效。");
                int titleHan = TextMetrics.CountHanCharacters(poem.Title);
                Check(titleHan >= 4 && titleHan <= 40, where + "标题汉字数异常：" + poem.Title);
                for (int t = 0; t < poem.Title.Length; t++)
                {
                    Check(TextMetrics.IsHan(poem.Title[t]) || IsAllowedPunctuation(poem.Title[t]), where + "标题含非法字符：" + poem.Title);
                }

                Check(!string.IsNullOrEmpty(poem.StyleName), where + "腔调名为空。");

                int poemCharacters = 0;
                for (int j = 0; j < poem.Lines.Count; j++)
                {
                    PoemLine line = poem.Lines[j];
                    string text = line.Text;
                    Check(!string.IsNullOrEmpty(text), where + "出现空行。");
                    int han = TextMetrics.CountHanCharacters(text);
                    poemCharacters += han;
                    Check(han >= GenerationLimits.MinLineLength && han <= GenerationLimits.MaxLineLength,
                        where + "行字数 " + han + " 越界：" + text);
                    for (int c = 0; c < text.Length; c++)
                    {
                        Check(TextMetrics.IsHan(text[c]) || IsAllowedPunctuation(text[c]), where + "诗行含非法字符：" + text);
                    }

                    Check(j == poem.Lines.Count - 1 ? line.EndsStanza : true, where + "最后一行的分节标记应为 true。");
                    Check(LooksLikeLineEnding(text), where + "诗行未以诗句标点收束：" + text);
                    Check(!HasDoubledSentencePunctuation(text), where + "诗行末尾出现重复标点：" + text);
                }

                Check(poemCharacters == poem.CharacterCount, where + "单首字数统计不符。");
                Check(poemCharacters >= GenerationLimits.MinLineLength * poem.LineCount, where + "字数与行数下界不自洽。");
                if (count > 1)
                {
                    int minLinesPerPoem = batch.TotalLines / count;
                    int maxLinesPerPoem = (batch.TotalLines + count - 1) / count;
                    Check(poem.LineCount >= minLinesPerPoem && poem.LineCount <= maxLinesPerPoem,
                        where + "行数应在全批均分附近（至多差 1 行），实际 " + poem.LineCount);
                    int band = Math.Min(24, Math.Max(3, (int)Math.Round(targetPoem * 0.16d)));
                    double expectedCharacters = batch.TotalCharacters * poem.LineCount / (double)batch.TotalLines;
                    int minExpectedCharacters = Math.Max(6, (int)Math.Round(targetPoem * 0.35d));
                    if (minExpectedCharacters < GenerationLimits.MinLineLength * poem.LineCount)
                    {
                        minExpectedCharacters = GenerationLimits.MinLineLength * poem.LineCount;
                    }

                    int maxExpectedCharacters = Math.Min(GenerationLimits.MaxLineLength * poem.LineCount,
                        (int)Math.Ceiling(expectedCharacters + band) + 2);
                    Check(poemCharacters >= minExpectedCharacters && poemCharacters <= maxExpectedCharacters,
                        where + "单首字数偏离合理带宽（不应出现退化短诗或滚雪球长诗）：" + poemCharacters
                        + "，期望约 " + expectedCharacters.ToString("0.0", CultureInfo.InvariantCulture)
                        + " ± " + band + "，全批平均仍为 " + batch.AveragePoemLength);
                }
                totalCharacters += poemCharacters;
                totalLines += poem.Lines.Count;
            }

            Check(totalCharacters == batch.TotalCharacters, tag + "总字数汇总不符。");
            Check(totalLines == batch.TotalLines, tag + "总行数汇总不符。");

            if (count > 1)
            {
                // 同批标题必须唯一；引擎的兜底也应保证这一点。
                HashSet<string> titles = new HashSet<string>(StringComparer.Ordinal);
                bool unique = true;
                for (int i = 0; i < batch.Poems.Count; i++)
                {
                    if (!titles.Add(batch.Poems[i].Title)) unique = false;
                }

                Check(unique, tag + "同批标题出现重复。");
            }

            if (checkBestAverage)
            {
                double best = BestPossibleDeviation(totalCharacters, targetLine,
                    count, totalCharacters / GenerationLimits.MinLineLength);
                double actual = Math.Abs(batch.AverageLineLength - targetLine);
                Check(actual <= best + 1e-9d, tag + "平均行长不是当前边界下的最优取整：actual=" + actual + " best=" + best);
            }
        }

        private static double BestPossibleDeviation(int totalCharacters, int targetLine, int minimumLines, int maximumLines)
        {
            double best = double.MaxValue;
            for (int lines = minimumLines; lines <= maximumLines; lines++)
            {
                double deviation = Math.Abs(totalCharacters / (double)lines - targetLine);
                if (deviation < best) best = deviation;
            }

            return best;
        }

        private static bool IsAllowedPunctuation(char character)
        {
            string allowed = "，。？！；：、…—《》（）·";
            return allowed.IndexOf(character) >= 0;
        }

        private static bool LooksLikeLineEnding(string text)
        {
            string[] endings = new string[] { "。", "？", "！", "；", "，", "……", "——" };
            for (int i = 0; i < endings.Length; i++)
            {
                if (text.EndsWith(endings[i], StringComparison.Ordinal)) return true;
            }

            return false;
        }

        private static bool HasDoubledSentencePunctuation(string text)
        {
            const string stops = "。？！；，";
            for (int i = 0; i + 1 < text.Length; i++)
            {
                if (stops.IndexOf(text[i]) >= 0 && stops.IndexOf(text[i + 1]) >= 0) return true;
            }

            return false;
        }

        private static void TestWorstCasePerformance()
        {
            int[][] cases = new int[][]
            {
                new int[] { GenerationLimits.MaxCount, GenerationLimits.MinAverageLineLength, GenerationLimits.MaxAveragePoemLength },
                new int[] { GenerationLimits.MaxCount, GenerationLimits.MaxAverageLineLength, GenerationLimits.MaxAveragePoemLength },
                new int[] { GenerationLimits.MaxCount, 10, GenerationLimits.MaxAveragePoemLength },
                new int[] { GenerationLimits.MaxCount, GenerationLimits.MaxAverageLineLength, 240 }
            };

            // 预热 JIT 与静态词库。
            Generate(12, 10, 96, 7);

            for (int c = 0; c < cases.Length; c++)
            {
                int count = cases[c][0];
                int line = cases[c][1];
                int poem = cases[c][2];
                Stopwatch watch = Stopwatch.StartNew();
                PoemBatch batch = Generate(count, line, poem, 314159 + c);
                watch.Stop();
                ValidateBatch(batch, count, line, poem, 314159 + c, true);
                Console.WriteLine("  " + count + " poems / " + line + " chars per line / " + poem + " chars per poem -> "
                    + batch.TotalCharacters.ToString("N0", CultureInfo.InvariantCulture) + " Han chars, "
                    + batch.TotalLines + " lines, " + watch.ElapsedMilliseconds + " ms, avg line "
                    + batch.AverageLineLength.ToString("0.00", CultureInfo.InvariantCulture));
                Check(watch.ElapsedMilliseconds < 3000, "最坏情况生成超过 3 秒：" + watch.ElapsedMilliseconds + " ms");
            }

            long before = GC.GetTotalMemory(true);
            PoemBatch heavy = Generate(GenerationLimits.MaxCount, GenerationLimits.MinAverageLineLength,
                GenerationLimits.MaxAveragePoemLength, 271828);
            long after = GC.GetTotalMemory(false);
            Console.WriteLine("  managed heap delta for max batch: " + ((after - before) / 1024) + " KiB; working set: "
                + (Process.GetCurrentProcess().WorkingSet64 / 1024 / 1024) + " MiB");
            Check(heavy.Poems.Count == GenerationLimits.MaxCount, "最大批次应为上限首数。");
        }

        private static void TestFormatter()
        {
            PoemBatch batch = Generate(5, 9, 56, 42);
            string text = PoemFormatter.FormatPlainText(batch);
            Check(text.EndsWith("\r\n", StringComparison.Ordinal), "导出文本应以 CRLF 结尾。");
            Check(text.Replace("\r\n", string.Empty).IndexOf('\n') < 0, "导出文本不应含裸 LF。");
            Check(text.Replace("\r\n", string.Empty).IndexOf('\r') < 0, "导出文本不应含裸 CR。");
            for (int i = 0; i < batch.Poems.Count; i++)
            {
                Poem poem = batch.Poems[i];
                string number = (i + 1).ToString("00", CultureInfo.InvariantCulture);
                Check(text.Contains(number + " / " + poem.StyleName), "导出缺少序号或腔调标签：" + number);
                Check(text.Contains("《" + poem.Title + "》"), "导出缺少标题：" + poem.Title);
                for (int j = 0; j < poem.Lines.Count; j++)
                {
                    Check(text.Contains(poem.Lines[j].Text), "导出缺少诗行：" + poem.Lines[j].Text);
                }
            }

            Check(PoemFormatter.FormatPlainText(Generate(1, 12, 96, 1)).Contains("01 / "), "单首导出序号应为 01。");
        }

        private static void PrintSamples()
        {
            Console.WriteLine("=== default sample, seed 20261220 ===");
            PoemBatch sample = Generate(12, 10, 100, 20261220);
            string text = PoemFormatter.FormatPlainText(sample);
            string[] blocks = text.Split(new string[] { "\r\n\r\n" }, StringSplitOptions.None);
            int printed = 0;
            for (int i = 0; i < sample.Poems.Count && printed < 3; i++)
            {
                Poem poem = sample.Poems[i];
                Console.WriteLine();
                Console.WriteLine((i + 1).ToString("00") + " / " + poem.StyleName + "   [" + poem.CharacterCount + " 字, " + poem.LineCount + " 行]");
                Console.WriteLine("《" + poem.Title + "》");
                for (int j = 0; j < poem.Lines.Count; j++)
                {
                    Console.WriteLine(poem.Lines[j].Text);
                    if (poem.Lines[j].EndsStanza) Console.WriteLine();
                }

                printed++;
            }

            Console.WriteLine();
            Console.WriteLine("=== target 14 chars/line, 180 chars/poem, 6 poems, seed 77 ===");
            PoemBatch wide = Generate(6, 14, 180, 77);
            Console.WriteLine("actual averages: " + wide.AverageLineLength.ToString("0.00", CultureInfo.InvariantCulture)
                + " chars/line, " + wide.AveragePoemLength.ToString("0.00", CultureInfo.InvariantCulture)
                + " chars/poem, total " + wide.TotalCharacters + " chars");
            for (int i = 0; i < wide.Poems.Count; i++)
            {
                Poem poem = wide.Poems[i];
                Console.WriteLine();
                Console.WriteLine((i + 1).ToString("00") + " / " + poem.StyleName);
                Console.WriteLine("《" + poem.Title + "》");
                for (int j = 0; j < poem.Lines.Count; j++)
                {
                    Console.WriteLine(poem.Lines[j].Text);
                    if (poem.Lines[j].EndsStanza) Console.WriteLine();
                }
            }
        }
    }
}
