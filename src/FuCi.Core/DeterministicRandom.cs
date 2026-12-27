using System;
using System.Collections.Generic;

namespace FuCi.Core
{
    /// <summary>
    /// 自带的小型伪随机数发生器（SplitMix64）。
    /// 不依赖系统版本或 System.Random 的内部实现，换平台也能凭种子复现同一批诗。
    /// 它不是密码学安全随机数，只用于选词与排版节奏。
    /// </summary>
    internal sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(int seed)
        {
            unchecked
            {
                _state = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL;
                _state ^= 0xD1B54A32D192ED03UL;
            }
        }

        public uint NextUInt32()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z = z ^ (z >> 31);
                return (uint)(z >> 32);
            }
        }

        /// <summary>无偏的 [0, maxExclusive) 整数。</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException("maxExclusive");
            }

            // 拒绝采样，避免直接取模带来的偏差。
            uint limit = uint.MaxValue - (uint.MaxValue % (uint)maxExclusive);
            uint sample;
            do
            {
                sample = NextUInt32();
            }
            while (sample >= limit);

            return (int)(sample % (uint)maxExclusive);
        }

        public int NextRange(int minInclusive, int maxInclusive)
        {
            if (maxInclusive < minInclusive)
            {
                throw new ArgumentOutOfRangeException("maxInclusive");
            }

            return minInclusive + NextInt(maxInclusive - minInclusive + 1);
        }

        public double NextDouble()
        {
            return (NextUInt32() >> 8) / 16777216.0d;
        }

        public T Pick<T>(IList<T> items)
        {
            if (items == null || items.Count == 0)
            {
                throw new ArgumentException("列表不能为空。", "items");
            }

            return items[NextInt(items.Count)];
        }

        public void Shuffle<T>(IList<T> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException("items");
            }

            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                T temporary = items[i];
                items[i] = items[j];
                items[j] = temporary;
            }
        }
    }
}
