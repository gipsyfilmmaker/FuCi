using System;
using System.Collections.Generic;
using System.Text;

namespace FuCi.Core
{
    /// <summary>四种内部“腔调”。界面只把它们作为小标签展示，用户无需配置。</summary>
    internal enum PoemMode
    {
        Lyric = 0,
        Treatise = 1,
        Bureaucratic = 2,
        Absurd = 3
    }

    internal sealed class PatternPart
    {
        public bool IsSlot { get; private set; }
        public char Kind { get; private set; }
        public string Text { get; private set; }
        public int HanCount { get; private set; }

        private PatternPart(bool isSlot, char kind, string text, int hanCount)
        {
            IsSlot = isSlot;
            Kind = kind;
            Text = text;
            HanCount = hanCount;
        }

        public static PatternPart Literal(string text)
        {
            return new PatternPart(false, '\0', text, TextMetrics.CountHanCharacters(text));
        }

        public static PatternPart Slot(char kind)
        {
            return new PatternPart(true, kind, null, 0);
        }
    }

    internal static class PatternParser
    {
        private static readonly HashSet<char> KnownKinds = new HashSet<char>(new char[] { 'N', 'A', 'O', 'M', 'V', 'P', 'Q', 'D' });

        public static PatternPart[] Parse(string pattern)
        {
            List<PatternPart> parts = new List<PatternPart>();
            StringBuilder literal = new StringBuilder();
            int index = 0;
            while (index < pattern.Length)
            {
                char current = pattern[index];
                if (current == '{')
                {
                    FlushLiteral(parts, literal);
                    int close = pattern.IndexOf('}', index + 1);
                    if (close < 0 || close != index + 2 || !KnownKinds.Contains(pattern[index + 1]))
                    {
                        throw new InvalidOperationException("模板占位符无效：" + pattern);
                    }

                    parts.Add(PatternPart.Slot(pattern[index + 1]));
                    index = close + 1;
                }
                else if (current == '}')
                {
                    throw new InvalidOperationException("模板花括号不成对：" + pattern);
                }
                else
                {
                    literal.Append(current);
                    index++;
                }
            }

            FlushLiteral(parts, literal);
            return parts.ToArray();
        }

        private static void FlushLiteral(List<PatternPart> parts, StringBuilder literal)
        {
            if (literal.Length > 0)
            {
                parts.Add(PatternPart.Literal(literal.ToString()));
                literal.Length = 0;
            }
        }
    }

    internal sealed class LineTemplate
    {
        public string Pattern { get; private set; }
        public PoemMode? Mode { get; private set; }
        public PatternPart[] Parts { get; private set; }
        public char[] SlotKinds { get; private set; }
        public int FixedHanCharacters { get; private set; }

        public LineTemplate(string pattern, PoemMode? mode)
        {
            Pattern = pattern;
            Mode = mode;
            Parts = PatternParser.Parse(pattern);
            FixedHanCharacters = 0;
            List<char> slots = new List<char>();
            for (int i = 0; i < Parts.Length; i++)
            {
                if (Parts[i].IsSlot)
                {
                    slots.Add(Parts[i].Kind);
                }
                else
                {
                    FixedHanCharacters += Parts[i].HanCount;
                }
            }

            SlotKinds = slots.ToArray();
        }
    }

    internal sealed class TitleTemplate
    {
        public string Pattern { get; private set; }
        public PoemMode Mode { get; private set; }
        public PatternPart[] Parts { get; private set; }

        public TitleTemplate(string pattern, PoemMode mode)
        {
            Pattern = pattern;
            Mode = mode;
            Parts = PatternParser.Parse(pattern);
        }
    }

    /// <summary>
    /// 模板只负责语法骨架；词库负责血肉。共享模板保证任意腔调、任意单行长度都有解，
    /// 专属模板负责各自的味道。新增腔调时：加枚举值、样式名、专属模板与标题模板即可。
    /// </summary>
    internal static class TemplateCatalog
    {
        public static readonly string[] StyleKeys = { "lyric", "treatise", "bureaucratic", "absurd" };
        public static readonly string[] StyleNames = { "抒情", "玄思", "公文", "荒诞" };

        public static readonly LineTemplate[] SharedLines;
        public static readonly LineTemplate[][] ModeLines;
        public static readonly TitleTemplate[][] Titles;

        static TemplateCatalog()
        {
            SharedLines = BuildSharedLines();
            ModeLines = new LineTemplate[][]
            {
                BuildLyricLines(),
                BuildTreatiseLines(),
                BuildBureaucraticLines(),
                BuildAbsurdLines()
            };
            Titles = new TitleTemplate[][]
            {
                BuildTitles(PoemMode.Lyric, new string[]
                {
                    "{M}{N}", "{N}与{Q}{N}", "{M}{N}，或{M}{N}", "{N}的{M}{N}",
                    "{N}、{N}与{Q}{N}", "{Q}{N}的{A}", "在{M}{N}里{V}", "{N}落在{M}{N}上",
                    "{N}的{A}，{N}的{A}", "{Q}{N}，以及{M}{N}"
                }),
                BuildTitles(PoemMode.Treatise, new string[]
                {
                    "论{M}{N}的{A}", "{A}的{A}简史", "关于{M}{N}的{A}研究", "从{A}到{A}：{M}{N}的{A}",
                    "{N}的{A}及其{A}", "试论{N}如何{V}{Q}{N}", "{M}{N}的{A}考辨", "{Q}{N}的{A}，以{N}为例",
                    "再论{M}{N}的{A}", "{N}为什么是{M}{N}"
                }),
                BuildTitles(PoemMode.Bureaucratic, new string[]
                {
                    "关于{M}{N}的说明书", "关于{M}{N}的{A}情况说明", "{M}{N}使用说明", "{M}{N}售后服务细则",
                    "{N}的{A}补充条款", "关于开展{M}{N}{A}工作的通知", "关于{Q}{N}的{A}公告", "{M}{N}年度{A}报告",
                    "关于{N}无法{V}的说明", "{N}的{A}告知书"
                }),
                BuildTitles(PoemMode.Absurd, new string[]
                {
                    "当{N}{V}了{Q}{N}", "{P}把{Q}{N}{V}成{M}{N}", "{P}与{Q}{N}", "{N}为什么{V}了{Q}{N}？",
                    "{P}给{Q}{N}起的名字", "关于{M}{N}的投诉信", "{P}梦见{Q}{N}{V}了", "{N}、{N}与失踪的{Q}{N}",
                    "一封来自{M}{N}的挂号信", "{N}学会{V}的那天", "{N}的{A}保修卡", "{P}的{M}{N}"
                })
            };
        }

        private static LineTemplate[] BuildSharedLines()
        {
            List<LineTemplate> list = new List<LineTemplate>();
            string[] patterns = new string[]
            {
                "{N}，{N}", "{N}、{N}", "{N}与{N}", "{N}啊", "{M}",
                "{Q}{N}", "{Q}{A}", "{Q}{O}", "{M}{N}", "{M}{A}", "{M}{O}",
                "{V}{Q}{N}", "{N}{V}了", "{A}{V}了", "{N}是{M}{N}", "{A}是{M}{N}",
                "{N}像{M}{N}", "{P}{V}{N}", "{N}{V}着{Q}{N}", "{N}的{M}{N}",
                "{M}{N}，{M}{N}", "{N}，{N}，还有{Q}{N}", "{N}，或者{Q}{N}", "{N}，以及{Q}{N}",
                "{N}还在{V}", "{N}已经{V}了", "{N}还没有{V}", "{N}学会了{V}", "{N}忘了{V}",
                "{N}正在{V}", "{N}也会{V}", "{P}在等{N}", "{D}",
                "{D}，{N}还在{V}", "{D}，{M}{N}正在{V}", "{D}，{P}把{N}{V}了",
                "{D}，{Q}{N}学会了{V}", "{D}，{N}还没有{V}", "{D}，{N}决定{V}{Q}{N}",
                "{N}的{A}", "{A}的{N}", "{N}，{A}，以及{Q}{N}", "{N}、{A}与{Q}{N}",
                "{A}在{M}{N}里{V}", "{N}把{A}{V}了", "{V}着{Q}{N}的{A}", "{N}，{N}，{N}",
                "{Q}{N}，{Q}{A}", "{N}比{Q}{N}还{V}", "{N}在{M}{N}里，{V}着{Q}{N}",
                "{P}把{Q}{N}{V}成{M}{N}", "{D}，{P}把{Q}{N}{V}成{M}{N}",
                "{D}，{Q}{N}被{P}装进{M}{N}里", "{N}、{N}、{Q}{N}和{M}{N}，同时{V}了",
                "{N}，{N}，{Q}{N}，以及{M}{N}", "{D}，{N}和{N}交换了{Q}{A}",
                "{N}把{Q}{N}还给{D}", "{D}，{P}把{N}和{Q}{N}一起{V}了"
            };

            for (int i = 0; i < patterns.Length; i++)
            {
                list.Add(new LineTemplate(patterns[i], null));
            }

            return list.ToArray();
        }

        private static LineTemplate[] BuildLyricLines()
        {
            string[] patterns = new string[]
            {
                "{N}在{M}{N}里{V}", "{N}从{M}{N}里{V}", "{N}被{Q}{N}{V}了",
                "{N}把{Q}{N}{V}成{M}{N}", "{N}像{M}{N}一样{V}", "{N}的{M}{N}，在等{Q}{N}",
                "{V}掉{Q}{N}，再{V}掉{Q}{N}", "{Q}{N}，{Q}{N}，都是{M}{N}",
                "{N}是{M}{N}的遗物", "{N}，是{M}{N}最后的{N}", "{D}，{N}{V}着{M}{N}",
                "{D}，{Q}{N}落在{M}{N}上", "{N}落在{M}{N}上，变成{M}{N}",
                "{N}把{M}{N}别在衣襟上", "{Q}{N}的倒影，比{M}{N}还{V}",
                "{N}，{M}{N}，和一场{M}{A}",
                "{N}在{M}{N}里，等一场{M}{N}", "{N}的{A}，被{Q}{N}{V}了",
                "{N}学会了{V}，却忘了怎么{V}", "{N}睡在{M}{N}里，梦见{Q}{N}",
                "{Q}{N}落在{M}{N}上，没有{V}", "{M}{N}在{M}{N}里，慢慢{V}成{A}",
                "{D}，{N}把{Q}{N}轻轻放进{M}{N}", "{N}用{Q}{N}，换回一场{M}{N}"
            };
            return BuildLines(PoemMode.Lyric, patterns);
        }

        private static LineTemplate[] BuildTreatiseLines()
        {
            string[] patterns = new string[]
            {
                "所谓{M}{N}，不过是{M}{N}", "所谓{N}，即{Q}{N}的{A}", "{N}不是{N}，而是{M}{N}",
                "{N}之所以{V}，是因为它{Q}{N}", "{A}的本质，是{M}{N}的{A}", "从{A}到{A}，只差{Q}{N}",
                "根据{A}，{N}不过是{Q}{N}", "{N}是一种{A}，也是一种{A}", "每一个{N}，都是{Q}{N}的{A}",
                "没有{Q}{N}，就没有{M}{N}", "{N}并不存在，存在的只是{M}{N}", "如果{N}会{V}，那么{N}就会{V}",
                "{N}证明了{A}，{N}反驳了{A}", "{P}认为，{N}的{A}有待考证", "综上所述，{N}只是{M}{N}",
                "严格来说，{N}不能{V}{Q}{N}", "{Q}{N}的{A}，约等于{Q}{N}", "换言之，{A}就是{M}{N}",
                "{N}的尽头，是另一个{N}的{A}", "在{A}的坐标系里，{N}只是{Q}{N}",
                "与其说{N}，不如说{Q}{N}", "论{M}{N}，必须先论{Q}{N}",
                "{Q}{N}，在{A}那里不过是{Q}{N}", "如果{A}有重量，{Q}{N}约等于{Q}{N}",
                "{N}的{A}，不能用{Q}{N}来衡量"
            };
            return BuildLines(PoemMode.Treatise, patterns);
        }

        private static LineTemplate[] BuildBureaucraticLines()
        {
            string[] patterns = new string[]
            {
                "关于{M}{N}的{A}，现说明如下", "根据《{N}管理条例》，{N}应当{V}",
                "经研究决定，{N}于今日起{V}", "{P}负责{V}{Q}{N}，特此通知",
                "请于{M}{N}前，完成{Q}{N}的{V}", "如需{V}{Q}{N}，请提前预约",
                "{N}的{A}问题，请咨询{P}", "本批次{Q}{N}，有效期至{M}{N}",
                "{Q}{N}已{V}，恕不退换", "您的{Q}{N}正在{V}，请耐心等待",
                "{N}已加入豪华套餐，最终解释权归{A}所有", "逾期未{V}的{N}，将自动{V}成{M}{N}",
                "{N}的{A}，以实物为准", "温馨提示：{N}可能含有少量{A}",
                "本{N}不支持{V}，也不支持{V}", "如需退换{N}，请保持{M}{N}完好",
                "{Q}{N}限时{V}，{Q}{N}售完即止", "{N}属于{M}{N}，最终以{M}{N}为准",
                "关于{N}的{A}，请以最新通知为准", "{P}已签收{Q}{N}，请及时{V}",
                "{N}的配送范围，不包括{M}{N}", "{Q}{N}的售后由{A}全权负责",
                "经核实，{N}的{A}与{Q}{N}无关", "{N}暂时缺货，预计{M}{N}到货",
                "您预约的{Q}{N}，已自动{V}成{M}{N}"
            };
            return BuildLines(PoemMode.Bureaucratic, patterns);
        }

        private static LineTemplate[] BuildAbsurdLines()
        {
            string[] patterns = new string[]
            {
                "{P}在{M}{N}里，{V}了{Q}{N}", "昨天，{P}和{Q}{N}{V}了", "{P}说，他昨天梦见{Q}{N}",
                "{P}决定{V}{Q}{N}，因为{M}{N}", "{N}居然{V}了，{P}一点也不惊讶",
                "{P}把{N}{V}进冰箱，第二天它{V}了", "{N}学会了{V}，{P}却学会了{V}",
                "{P}问{N}：你为什么不{V}", "{N}的保质期，比{Q}{N}还长",
                "{P}在等{Q}{N}，等它{V}成{M}{N}", "{P}把{N}借给了{M}{N}",
                "{N}突然开口说话，它说它想{V}", "{P}在{M}{N}里，发现{Q}{N}正在{V}",
                "{N}被{P}借走以后，至今没有{V}过", "{D}，{P}还在等{Q}{N}",
                "{N}没有{V}，{N}也没有{V}", "{P}给{Q}{N}起了个名字，叫{M}{N}",
                "{N}把{P}的{A}，{V}成了{Q}{N}", "如果{N}会{V}，{P}就再也不用{V}",
                "{P}梦见{Q}{N}，醒来发现它在{M}{N}里", "{N}为什么{V}了{Q}{N}",
                "{N}给{P}发来一条消息：它想{V}了", "{Q}{N}正在排队，准备{V}{P}",
                "{D}，{P}决定和{N}一起{V}", "{N}教{P}学会了{V}，学费是{Q}{N}",
                "{P}把{Q}{N}寄给了自己，邮费是{M}{N}"
            };
            return BuildLines(PoemMode.Absurd, patterns);
        }

        private static LineTemplate[] BuildLines(PoemMode mode, string[] patterns)
        {
            LineTemplate[] result = new LineTemplate[patterns.Length];
            for (int i = 0; i < patterns.Length; i++)
            {
                result[i] = new LineTemplate(patterns[i], mode);
            }

            return result;
        }

        private static TitleTemplate[] BuildTitles(PoemMode mode, string[] patterns)
        {
            TitleTemplate[] result = new TitleTemplate[patterns.Length];
            for (int i = 0; i < patterns.Length; i++)
            {
                result[i] = new TitleTemplate(patterns[i], mode);
            }

            return result;
        }

        public static int StyleCount
        {
            get { return StyleNames.Length; }
        }
    }
}
