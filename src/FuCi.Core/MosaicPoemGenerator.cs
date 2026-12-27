using System;
using System.Threading;
using System.Threading.Tasks;

namespace FuCi.Core
{
    /// <summary>
    /// 纯离线的词藻拼贴引擎。整个实现只用到内存里的词库、模板、伪随机数和循环，
    /// 不引用任何网络、模型或外部进程接口。它也是当前唯一的 IPoemGenerator 实现。
    /// </summary>
    public sealed class MosaicPoemGenerator : IPoemGenerator
    {
        private volatile LexiconData _lexicon = LexiconData.Builtin;

        /// <summary>当前快照中生效的自选词数量（仅含合法且未与内置词重复的词）。</summary>
        public int CustomWordCount
        {
            get { return _lexicon.CustomCount; }
        }

        public int TotalWordCount
        {
            get { return _lexicon.TotalWordCount; }
        }

        /// <summary>
        /// 替换用户自选词。调用是原子的：已经在生成的批次继续用旧快照，下一批才使用新词库。
        /// 自选词全部进入意象名词池，其中像抽象概念的词还会进入概念池。
        /// </summary>
        public void ReplaceCustomWords(System.Collections.Generic.IList<CustomWord> customWords)
        {
            _lexicon = LexiconData.WithCustomWords(customWords);
        }

        public Task<PoemBatch> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken)
        {
            TaskCompletionSource<PoemBatch> completion = new TaskCompletionSource<PoemBatch>();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                GenerationRequestValidator.Validate(request);

                int seed = request.Seed.HasValue ? request.Seed.Value : CreateSeed();
                GenerationRequest normalized = request.Clone();
                normalized.Seed = seed;

                PoemBatch batch = PoemComposer.Compose(normalized, seed, _lexicon, cancellationToken);
                completion.SetResult(batch);
            }
            catch (OperationCanceledException)
            {
                completion.SetCanceled();
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }

            return completion.Task;
        }

        private static int CreateSeed()
        {
            unchecked
            {
                long ticks = DateTime.UtcNow.Ticks;
                int mixed = (int)(ticks ^ (ticks >> 32));
                return mixed ^ (Guid.NewGuid().GetHashCode() * 397);
            }
        }
    }
}
