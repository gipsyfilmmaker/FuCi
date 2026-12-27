using System;

namespace FuCi.Core
{
    /// <summary>
    /// 字数的唯一定义：只统计汉字，不含标点、空白和标题。
    /// 换行、全角标点都不会被算进“字”里。
    /// </summary>
    public static class TextMetrics
    {
        public static bool IsHan(char character)
        {
            return (character >= '\u4E00' && character <= '\u9FFF')
                || (character >= '\u3400' && character <= '\u4DBF');
        }

        public static int CountHanCharacters(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (IsHan(text[i]))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
