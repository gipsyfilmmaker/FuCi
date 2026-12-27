using System;
using System.Globalization;
using System.Text;

namespace FuCi.Core
{
    /// <summary>
    /// 给剪贴板与 TXT 导出共用的纯文本排版。换行固定为 Windows 记事本习惯的 CRLF。
    /// 标题《》和序号、腔调标签不属于正文，也不计入任何字数。
    /// </summary>
    public static class PoemFormatter
    {
        public static string FormatPlainText(PoemBatch batch)
        {
            if (batch == null) throw new ArgumentNullException("batch");

            StringBuilder builder = new StringBuilder();
            for (int poemIndex = 0; poemIndex < batch.Poems.Count; poemIndex++)
            {
                if (poemIndex > 0) builder.Append("\r\n\r\n");
                Poem poem = batch.Poems[poemIndex];
                builder.Append((poemIndex + 1).ToString("00", CultureInfo.InvariantCulture));
                builder.Append(" / ");
                builder.Append(poem.StyleName);
                builder.Append("\r\n《");
                builder.Append(poem.Title);
                builder.Append("》\r\n\r\n");

                for (int lineIndex = 0; lineIndex < poem.Lines.Count; lineIndex++)
                {
                    PoemLine line = poem.Lines[lineIndex];
                    builder.Append(line.Text);
                    builder.Append("\r\n");
                    if (line.EndsStanza && lineIndex < poem.Lines.Count - 1)
                    {
                        builder.Append("\r\n");
                    }
                }
            }

            return builder.ToString();
        }
    }
}
