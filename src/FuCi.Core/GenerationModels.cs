using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FuCi.Core
{
    /// <summary>
    /// UI 与任何生成后端之间的唯一输入契约。
    /// 后续接入联网或 AI 引擎时，沿用此模型即可，无需改动桌面界面。
    /// </summary>
    public sealed class GenerationRequest
    {
        public int Count { get; set; }
        public int AverageLineLength { get; set; }
        public int AveragePoemLength { get; set; }

        /// <summary>可选。相同种子会得到完全相同的诗稿，便于测试与复现。</summary>
        public int? Seed { get; set; }

        public GenerationRequest()
        {
            Count = GenerationLimits.DefaultCount;
            AverageLineLength = GenerationLimits.DefaultAverageLineLength;
            AveragePoemLength = GenerationLimits.DefaultAveragePoemLength;
        }

        public GenerationRequest Clone()
        {
            GenerationRequest copy = new GenerationRequest();
            copy.Count = Count;
            copy.AverageLineLength = AverageLineLength;
            copy.AveragePoemLength = AveragePoemLength;
            copy.Seed = Seed;
            return copy;
        }
    }

    /// <summary>
    /// 参数边界同时约束界面与核心。最大值经过控制：最坏一批正文 3.6 万汉字、
    /// 9000 行左右，界面仍可一口气完成渲染，不依赖 GPU、不写入临时文件。
    /// 这些上限是产品决定，不是算法极限；若要放宽，请同时重测界面渲染耗时。
    /// </summary>
    public static class GenerationLimits
    {
        public const int MinCount = 1;
        public const int MaxCount = 100;

        public const int MinAverageLineLength = 4;
        public const int MaxAverageLineLength = 24;

        public const int MinAveragePoemLength = 24;
        public const int MaxAveragePoemLength = 360;

        public const int DefaultCount = 12;
        public const int DefaultAverageLineLength = 10;
        public const int DefaultAveragePoemLength = 96;

        public const int MinLineLength = 3;
        public const int MaxLineLength = 32;
    }

    public static class GenerationRequestValidator
    {
        public static void Validate(GenerationRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException("request");
            }

            RequireRange("Count", request.Count, GenerationLimits.MinCount, GenerationLimits.MaxCount, "生成数量");
            RequireRange("AverageLineLength", request.AverageLineLength,
                GenerationLimits.MinAverageLineLength, GenerationLimits.MaxAverageLineLength, "平均单句长度");
            RequireRange("AveragePoemLength", request.AveragePoemLength,
                GenerationLimits.MinAveragePoemLength, GenerationLimits.MaxAveragePoemLength, "平均每首诗的字数");
        }

        private static void RequireRange(string parameterName, int value, int min, int max, string displayName)
        {
            if (value < min || value > max)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    value,
                    string.Format("{0}必须在 {1} 到 {2} 之间。", displayName, min, max));
            }
        }
    }

    /// <summary>一行诗及其分节信息。标点不参与字数统计。</summary>
    public sealed class PoemLine
    {
        public string Text { get; private set; }
        public bool EndsStanza { get; private set; }

        public PoemLine(string text, bool endsStanza)
        {
            if (text == null)
            {
                throw new ArgumentNullException("text");
            }

            Text = text;
            EndsStanza = endsStanza;
        }
    }

    public sealed class Poem
    {
        public string Title { get; private set; }
        public string StyleKey { get; private set; }
        public string StyleName { get; private set; }
        public IList<PoemLine> Lines { get; private set; }
        public int CharacterCount { get; private set; }
        public int LineCount { get; private set; }

        public Poem(string title, string styleKey, string styleName, IList<PoemLine> lines)
        {
            if (title == null) throw new ArgumentNullException("title");
            if (styleKey == null) throw new ArgumentNullException("styleKey");
            if (styleName == null) throw new ArgumentNullException("styleName");
            if (lines == null) throw new ArgumentNullException("lines");

            Title = title;
            StyleKey = styleKey;
            StyleName = styleName;

            List<PoemLine> copy = new List<PoemLine>(lines.Count);
            int characters = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                PoemLine line = lines[i];
                if (line == null) throw new ArgumentException("诗行不能为空。", "lines");
                copy.Add(line);
                characters += TextMetrics.CountHanCharacters(line.Text);
            }

            Lines = copy.AsReadOnly();
            CharacterCount = characters;
            LineCount = copy.Count;
        }
    }

    public sealed class PoemBatch
    {
        public IList<Poem> Poems { get; private set; }
        public GenerationRequest Request { get; private set; }
        public int Seed { get; private set; }
        public int TotalCharacters { get; private set; }
        public int TotalLines { get; private set; }

        public double AverageLineLength
        {
            get { return TotalLines == 0 ? 0d : TotalCharacters / (double)TotalLines; }
        }

        public double AveragePoemLength
        {
            get { return Poems.Count == 0 ? 0d : TotalCharacters / (double)Poems.Count; }
        }

        public PoemBatch(IList<Poem> poems, GenerationRequest request, int seed)
        {
            if (poems == null) throw new ArgumentNullException("poems");
            if (request == null) throw new ArgumentNullException("request");

            List<Poem> copy = new List<Poem>(poems.Count);
            int totalCharacters = 0;
            int totalLines = 0;
            for (int i = 0; i < poems.Count; i++)
            {
                Poem poem = poems[i];
                if (poem == null) throw new ArgumentException("诗稿不能为空。", "poems");
                copy.Add(poem);
                totalCharacters += poem.CharacterCount;
                totalLines += poem.LineCount;
            }

            Poems = copy.AsReadOnly();
            Request = request.Clone();
            Seed = seed;
            TotalCharacters = totalCharacters;
            TotalLines = totalLines;
        }

        /// <summary>“再来一批”时可把此种子写回请求，得到同一批诗。</summary>
        public GenerationRequest CreateReplayRequest()
        {
            GenerationRequest replay = Request.Clone();
            replay.Seed = Seed;
            return replay;
        }
    }

    /// <summary>
    /// 生成后端的抽象。离线词藻引擎、未来的在线引擎或 AI 适配器都实现这个接口。
    /// 返回 Task 是为了让未来的网络请求可以真正异步，界面不必为此重写。
    /// </summary>
    public interface IPoemGenerator
    {
        Task<PoemBatch> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken);
    }
}
