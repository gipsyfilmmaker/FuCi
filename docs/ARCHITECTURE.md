# 浮辞的代码地图与扩展指南

这份文档给未来的维护者看：它说明代码分了几层、数据怎么流动，以及以后要做多平台、联网版、AI 版时从哪里下手。**当前发布版不包含任何联网或 AI 生成实现。**

## 1. 原则

1. **核心可移植。** `src/FuCi.Core` 只使用基础类库（集合、文本、IO/压缩、XML、线程），不引用 WinForms、GDI+、注册表或网络。现在运行在 .NET Framework 4.8 上，但算法与领域模型不依赖 Windows 专属 API。
2. **界面只是外壳。** Windows 界面通过 `IPoemGenerator` 拿诗稿，不关心句子怎么拼出来。未来换前端或换生成后端，不需要推倒重来。
3. **离线引擎零外部依赖。** `MosaicPoemGenerator` 只读内存里的词库、模板和伪随机数；没有 HTTP 客户端、模型运行时或外部进程调用。
4. **词库是快照。** 每次生成拿一份不可变的 `LexiconData`（内置词 + 当时已生效的自选词）。用户改词库时原子替换快照，不会出现“读到一半改了”的状态。
5. **写盘由用户触发。** 程序只在用户点“完成”保存自选词、或点保存导出 TXT/PNG 时写入用户指定的内容；文档原文从不写盘。

## 2. 目录

```text
fuchi-poet/
├─ src/
│  ├─ FuCi.Core/                 纯 C# 离线核心（不依赖前端）
│  │  ├─ GenerationModels.cs      请求、诗行、诗、批次、IPoemGenerator 接口
│  │  ├─ GenerationLimits / Validator  参数边界与校验（嵌在 GenerationModels.cs）
│  │  ├─ BatchPlanner.cs          整批字数、行数、节奏的守恒分配
│  │  ├─ Lexicon.cs               2,472 个内置词藻（8 类）
│  │  ├─ TemplateCatalog.cs       四种腔调 × 专属/共享句式骨架 × 标题模板
│  │  ├─ LineWorkshop.cs          动态规划凑字数、选词、润色、押标点
│  │  ├─ TitleWorkshop.cs         标题生成（在 LineWorkshop.cs 内）
│  │  ├─ PoemComposer.cs          单批编排、分节、分腔调
│  │  ├─ MosaicPoemGenerator.cs   离线 IPoemGenerator 实现 + 自选词快照切换
│  │  ├─ CustomWord.cs            CustomWord 模型与 LexiconData 不可变快照
│  │  ├─ CustomLexiconStore.cs    自选词库 TSV 读写、可写路径协商
│  │  ├─ DocumentTextReader.cs    本地文档取字（OOXML/HTML/EPUB/RTF/文本）
│  │  ├─ NounDictionary.cs        按需加载的内置名词种子词典（gzip 资源）
│  │  ├─ NounExtractor.cs         最长匹配 + 邻接复合词的名词发现
│  │  ├─ NounHunterListImporter.cs  读取名词猎手导出的 TXT/CSV/XLSX
│  │  ├─ ExtractionModels.cs      候选词/文档摘要/提取结果
│  │  ├─ DeterministicRandom.cs   SplitMix64，跨平台可复现
│  │  ├─ TextMetrics.cs           字数口径（仅汉字）
│  │  └─ PoemFormatter.cs         剪贴板/TXT 共用的纯文本排版
│  ├─ FuCi.Desktop/               Windows WinForms 前端
│  │  ├─ Program.cs, MainForm.cs  启动、主窗、配色/字体/自绘工具（Theme.cs）
│  │  ├─ ImageExportDialog.cs     诗卡工坊：选诗/选样式/翻页/保存
│  │  ├─ LexiconDialog.cs         扩充词库：上传、候选、我的词库
│  │  ├─ Controls/                滑杆、圆角按钮、空稿页、海报预览、样式缩略卡等
│  │  ├─ Posters/
│  │  │  ├─ PosterEngine.cs       排版规格、分页、字体缓存、渲染与保存
│  │  │  └─ PosterThemes.cs       4 款主题与 GDI+ 绘制（素笺朱砂/夜航星图/奶油来信/午夜波普）
│  │  ├─ app.manifest             DPI aware、asInvoker、Common Controls 6、长路径
│  │  └─ AssemblyInfo.cs
│  └─ FuCi.Tests/                 核心自动化测试 + 文档/清单测试夹具
├─ assets/
│  ├─ fuchi.ico                   多尺寸应用图标
│  └─ noun-dictionary.tsv.gz      只读名词种子词典（约 22.5 万词，按需加载）
├─ tools/
│  ├─ make-icon.ps1               从零生成 .ico 与预览图
│  └─ make-noun-dictionary.py     从 jieba dict + 名词猎手 userdict 生成词典资源
├─ dist/                          发布目录（最终只带一个 EXE）
├─ docs/                          截图与本架构文档
├─ build.ps1 / build.cmd          零 SDK 构建（调用 Windows 自带 csc.exe）
├─ THIRD_PARTY_NOTICES.md         第三方词典许可
└─ README.md                      使用手册
```

## 3. 生成流程

```text
界面（WinForms）
  └─ IPoemGenerator.GenerateAsync(request, token)
       └─ MosaicPoemGenerator
            ├─ GenerationRequestValidator（边界）
            ├─ 取 _lexicon 不可变快照
            └─ PoemComposer.Compose(request, seed, lexicon, token)
                 ├─ BatchPlanner.Create
                 │    ├─ 总字数 = 首数 × 目标每首字数（精确）
                 │    ├─ ChooseClosestLineTotal：在所有 [N, 总字数/3] 内取总行数，
                 │    │   使 总字数/总行数 最接近目标单句长度
                 │    ├─ AllocateLineCounts：总行数尽量均匀分给各首（至多差 1 行）
                 │    └─ AllocateCharacterCounts：按行数比例给字数，再在
                 │         [3×行数, 32×行数] ∩ 起点±band 内守恒搬运
                 ├─ 每首：腔调（四腔调袋式轮换）、主题意象
                 ├─ TitleWorkshop：标题模板 + 词库填充，保证同批标题不重复
                 ├─ 行字数：DistributeLineLengths（总和不变，制造 3–32 字长短句）
                 ├─ LineWorkshop：CanFill（DP 长度可行性）→ 选模板 → 选词填充
                 │    - 近 5 行词避开复现，主题词可再现 2 次
                 │    - 避免“写完了了/正在涨价了”等助词叠加
                 │    - 约 30% 的概率优先从自选词里挑
                 └─ 分节、行末标点、Poem/PoemBatch 统计
```

**字数口径**：只统计 U+3400–U+4DBF、U+4E00–U+9FFF 的汉字；标点、空白、标题、序号都不算。界面和导出共用同一口径。

**平均值取整**：整批总字数严格等于“首数 × 平均每首诗的字数”，所以平均每首字数精确命中。平均单行长度只能在“总行数是整数”的约束下最接近目标；界面页脚总是显示**实测值**（例如 10.0 字/行），不谎报参数。

**极端值保护**：单行 3–32 字；每首诗只会在自己的合理起点附近上下浮动（参数 `band`），避免出现“一首只有 3 个字、另一首 180 个字”却仍凑出平均值的退化分布。

## 4. 词库与文档扩充

- `Lexicon` 的 8 个池：`N` 意象名词、`A` 抽象概念、`O` 日常物件、`M` 修饰语、`V` 动词/谓语、`P` 人物、`Q` 量词、`D` 句首状语。
- 自选词全部进入 `N`（保证能成为主题词、进标题、进正文）；像抽象概念的词（按后缀启发式）同时进入 `A`。`M/V/P/Q/D` 不支持自选词，避免破坏语法骨架。
- 词库偏好：主题选择约 35% 先取自选词；行内填词约 30% 先从自选词候选中挑；标题槽位约 28%。若没有合法候选则自动走内置词，不会因词库改变而让某一行凑不出字数。
- `DocumentTextReader` 支持 `.txt/.md/.markdown/.csv/.tsv/.log/.json/.xml/.srt/.yaml/.yml/.ini/.ass/.html/.htm/.xhtml/.docx/.docm/.pptx/.pptm/.xlsx/.xlsm/.epub/.rtf`。不解析 PDF 与旧版 `.doc/.ppt/.xls/.wps`；PDF 可由名词猎手深度提取后导入清单。单文件限制 40 MB、取字上限约 150 万字符，都是为了让界面保持轻快。
- `NounDictionary` 资源只在上传文档时解压进入内存；约 22.5 万条词条，不参与诗行直接填充。`NounExtractor` 逐段扫描连续汉字，用最长匹配找名词（排除泛词/已存在词），把相邻且总长 ≤6 的名词作为复合术语候选，且复合术语出现 ≥2 次才保留。
- `NounHunterListImporter` 读取`.txt`（“名词猎手 · 名词清单”或每行一词）、`.csv`、`.xlsx`（第一张工作表）；只收 2–6 个汉字、忽略英文与示例句，保留次数/类型/来源；提取出的都是预览候选，必须用户点“加入词库”并点“完成”才保存。
- 自选词库默认在 EXE 旁的 `FuCi-Data/custom-lexicon.tsv`（UTF-8，`词<TAB>次数<TAB>来源`）；程序启动时会探测目录可写性，若目录只读（如 Program Files），自动退到 `%LOCALAPPDATA%/FuCi/custom-lexicon.tsv`。最大 300 条自选词。
- **原文不保存**：上传文档的文本只在内存里参与词频与名词匹配；保存的只有用户选中的词条、次数与来源标签。

## 5. 海报渲染

- `PosterRenderer.Width=1080, Height=1440`；全部在 `System.Drawing.Bitmap` 内绘制，之后直接 `SavePng`，不依赖浏览器或任何图像库。
- `IPosterTheme` 约定：`Layout`（标题区/正文区、字体家族与风格、字号上下限、行高倍率、每页舒适行数等）和 `Render`。现有四款实现都在 `PosterThemes.cs`。
- `PosterRenderer.Build(poem, theme)`：
  1. 标题按区域宽度逐字换行，从 `TitleFontMax` 向下找到能放进 `TitleFontMin` 的最大字号（最多两行）；标题段落同样会从上一行借字，尽量避免末行只剩一两个字的“孤字”情况。
  2. 正文从 `BodyFontMax` 向下试排，每行按区域宽度逐字换行（中文标点不另起一行、避头尾、避孤字），把每首诗行折算成若干视觉行；逐行装页，超过正文区高度即翻页。
  3. 目标页数取 `ceil(诗行数 / PreferredRowsPerPage)`，取能使页数不超过目标的最大字号；若最小字号仍超出，接受自然翻页。这样短诗得到一张大字号诗卡，长诗自然变成 2–N 张可发九宫格的组图。
- 分页不丢字：所有页的 `Rows` 拼接后严格等于原诗各行拼接（只是增加换行），每页重复标题，页脚显示 `01 / 03` 这样的页码。
- 保存：单页用 SaveFileDialog 的精确路径；多页时把选定文件名拆成 `文件名_01.png`、`_02.png`……；若任一同名文件存在会二次确认。导出后弹回主窗口，页脚给短暂回执。
- 未来若要跨平台，可把 `Posters/` 的绘制调用换成 SkiaSharp / Canvas 实现，`PosterRenderer.Build` 的分页算法与 `IPosterTheme` 约定可保留；或在 Web 端复用分页后的行与尺寸参数。

## 6. 未来：多平台、联网、AI 从哪里接

### 多平台前端

`FuCi.Core` 可单独编成类库引用到 Avalonia / WPF / WinUI / .NET MAUI / WebAssembly 的 C# 后端。桌面专属部分只有 `FuCi.Desktop`；`Theme.cs`、`Controls/`、`Posters/` 为 WinForms/GDI+ 实现，可在新前端重写。文本导出与文档解析都在 Core 里，可直接复用。

### 联网版 / AI 版生成后端

只需要实现一个类：

```csharp
public sealed class YourRemotePoemGenerator : IPoemGenerator
{
    public async Task<PoemBatch> GenerateAsync(GenerationRequest request, CancellationToken ct)
    {
        GenerationRequestValidator.Validate(request);
        // 组装提示词、HTTPS 调用、解析成 Poem / PoemLine 对象
        // 返回 new PoemBatch(poems, request, seed)
    }
}
```

然后把 `MainForm` 里 `_generator` 的类型改成 `IPoemGenerator`，构造时选择后端即可（当前发布版为了自选词热更新，把字段声明为 `MosaicPoemGenerator`，接新后端时把“自选词相关调用”移到可选接口/配置里）。`PoemBatch`、`Poem` 的构造函数是公开的，外部后端不用碰内部词库或模板。

注意：

- 远程后端必须自己处理超时、重试、隐私告知与内容安全；UI 目前没有“联网开关”或 API Key 界面，这些应在真正引入在线功能时增加，并在首次联网前征得用户同意。
- 离线核心永远不加入网络代码；远程适配器放独立程序集/命名空间。
- `IPoemGenerator` 返回 `Task<PoemBatch>` 本来就为异步网络而设；离线实现目前同步完成并立即返回，因此最大批次时 UI 线程会等待约半秒。接入在线后端后 `await` 自然让出 UI 线程，界面已经按异步写法写好。
- `CreateReplayRequest()` 与 `Seed` 可用于复现/评测；AI 后端不一定能逐字复现，可在适配器里选择忽略种子或写入会话编号。

### 新词性/新腔调

- 新词性：在 `Lexicon` 加池、`LexiconData` 加入口、`PatternParser.KnownKinds` 加入槽位字符、模板里即可使用。
- 新腔调：`PoemMode` 加枚举值，`TemplateCatalog.StyleKeys/StyleNames` 同步，`ModeLines` 与 `Titles` 各加一组模板。现有 `LineWorkshop.CanCompose` 会自动验证所有 3–32 长度是否有解。

### 新海报样式

在 `Posters/PosterThemes.cs` 里继承 `PosterThemeBase`，设置 `PosterLayoutSpec` 并实现 `Render`，再在 `PosterRenderer.CreateThemes()` 返回的数组里追加即可；样式选择卡、缩略图、预览、分页与保存会自动接上。

## 7. 构建、发布与验证

- `build.cmd`（内部调用 Windows PowerShell + .NET Framework 自带的 `csc.exe`）不需要安装 .NET SDK、Node 或 Python；`-SkipTests` 可只出 EXE。
- 输出：`dist/浮辞-现代诗生成器.exe`（约 1.2 MB），单文件即可运行；旁边会出现 `FuCi-Data/` 保存自选词。
- 测试的主要维度：
  - 词库：无重复、只含汉字、长度边界；模板覆盖所有腔调 × 3–32 字行。
  - 参数：Count 1–100、Line 4–24、Poem 24–360 的合法/非法输入；取消令牌。
  - 随机/复现：同种子逐字一致、回放请求、不同种子有变化。
  - 参数网格：所有单首/两首的 Line×Poem 组合穷举；3/7/24/100 首抽样；检查字数、行数、字数口径、标点、最小/最大行长、平均值最优取整、标题唯一、单首不退化等。
  - 文档：七种格式读取样例、词数统计、PDF 联动提示、名词抽取、合并、排除已有词、超长/非法词过滤。
  - 名词猎手：TXT/CSV/XLSX 三种导出格式导入一致性；纯文本词表回退；只收汉字词。
  - 自选词库：输入校验、生成偏好命中、清空后恢复内置词库、复现性、TSV 存取。
  - 性能：最大批次（100 首 × 360 字、4 字/行约 9000 行）在本机约 0.4 s 核心生成，UI 线程实测最大停顿约 0.55 s；启动内存约几十 MB。界面的渲染走一次性 RTF，不逐行 AppendText。
  - 海报：`FuCi.PosterTests` 自动检查 4 个主题、7 组参数、116 张整幅渲染（标题/正文字号、分页不丢字、区域高度、PNG 签名、缩略图尺寸，共 4,588 项断言）；另人工目检 4 款样式、长短诗、分页与 1080×1440 界面导出（见 `docs/screenshots/`）。

## 8. 网页轻量版（`web/`）

`web/index.html` 是另一个独立前端：没有服务器、没有 npm 构建链，双击经由 `file://` 打开即可用。它不包含文档扩充词库、海报、自定义词库或朗诵，只保留造诗 + 一键复制 + 导出 TXT；网页参数范围相应为 1–36 首、4–24 字/行、24–240 字/首。

```text
web/
├─ index.html                  单文件成品（分发用，约 104 KB）
├─ src/
│  ├─ index.template.html      结构 + 标记位
│  ├─ style.css                响应式界面
│  ├─ engine.js                纯 JS 造诗引擎（UMD，无 DOM/网络依赖）
│  ├─ app.js                   界面状态、渲染、复制、下载
│  └─ data.json                从 C# 词库/模板抽取的数据（自动生成）
└─ tests/engine.test.cjs       引擎回归测试
```

- 数据流：`tools/build-web.py` 从 `Lexicon.cs` / `TemplateCatalog.cs` 抽取词库与模板（写入 `data.json` 并内联进 HTML），随后内联 `engine.js` 与 `app.js`。**词库与模板的源头仍是 C# 源文件**，网页版不另维护一份词表。
- 引擎：`engine.js` 是 `DeterministicRandom / BatchPlanner / LineWorkshop / TitleWorkshop / PoemComposer` 的逐段移植；随机数用 BigInt 保持 64 位 SplitMix64，词长 DP、模板顺序、标点权重都与 C# 相同。同一请求与种子会得到逐字相同的诗稿（9 组 SHA-256 黄金向量写入 `engine.test.cjs`）。
- 界面：三枚原生 range + 三个预设、空稿页、诗稿渲染、复制（`navigator.clipboard.writeText`，失败时回退 `execCommand`）、导出（BOM + CRLF Blob 下载）、`Ctrl+Enter`、390px 手机布局。`app.js` 把诗稿拼成 DOM 后一次性替换 `#poems`；2,160 行的最大批次在本机无头 Chrome 生成并渲染约 134 ms。
- 离线：页面带 CSP `default-src 'none'; connect-src 'none'`；Chrome 自动化测试捕获的请求只有 `file:///…/web/index.html` 自身。不写 Cookie/localStorage。
- 测试：`web/tests/engine.test.cjs`（190,742 项断言：378 个参数组合批次 + 9 个 C# 对拍黄金向量 + 边界/确定性/格式）；`web/tests/ui.test.cjs` 的真实无头 Chrome 自动化 39/39（复制、剪贴板回退读回、TXT 下载 BOM/CRLF、快捷键、手机布局、无外部请求）。两者都没有引入 npm 包；UI 测试用 Node 内置 WebSocket 直连 Chrome DevTools Protocol，默认查找 Chrome/Edge（也可用 `CHROME_PATH` 指定），截图与下载写到 `.build/`，不参与运行时。
- 维护：改 `web/src/*` 后运行 `py -3 tools/build-web.py`；桌面版 EXE 的 `build.cmd` 不受影响。更详细说明见 [`web/README.md`](../web/README.md)。

## 9. 桌面设置、输出位置与分发

**为什么继续用单 EXE**：这次故障的根源是进程以低完整性（Low integrity）令牌运行，而不是未安装/打包方式。普通资源管理器启动的进程是 Medium，配合默认输出路径和写前探测即可直接保存。MSIX 能改善安装、卸载、包身份和更新体验，但需要受信任证书签名（自签名还得让用户先装证书），且不会自动解决“程序被沙箱启动后无权写普通目录”；WinUI 3 / WebView2 / Electron 则引入更大的运行时或重写成本。当前结论是保留原生单 EXE，后续对外分发优先补 Authenticode 代码签名，需要安装器或商店分发时再用同一程序包一层签名 MSIX。

**新增桌面代码**：

- `src/FuCi.Desktop/AppSettings.cs`
  - `AppSettings`：`settings.ini`（UTF-8 with BOM，`output_directory=...`）的读写；临时文件 + `File.Replace`/`Move` 原子替换；缺文件/坏文件回退为空设置。
  - `ExportDirectoryService`：写前探测 `IsWritableDirectory`；`TryPrepareDirectory` 规范化/创建/检测路径；默认候选顺序为 `我的文档\浮辞输出` → `%LOCALAPPDATA%\FuCi\exports` → `EXE\FuCi-Data\exports` → `%TEMP%\FuCi\exports`；`ResolveStartupOutput` 先验证已保存路径，不可用则自动回退。
  - `IsLowIntegrityProcess` 用 P/Invoke `GetTokenInformation(TokenIntegrityLevel)` 读取最后一个 SID RID（Low=0x1000，Medium=0x2000）。**不能用 `WindowsIdentity.Groups`**，它不含强制完整性标签，会误报 Medium。
- `src/FuCi.Desktop/Controls/Masthead.cs`：页眉在线状态签右侧加 `PillButton`「设置」，右对齐布局同步让离线签左移；`SettingsRequested` 事件与 `SettingsButton` 属性供主窗接线。
- `src/FuCi.Desktop/SettingsDialog.cs`：输出位置设置。路径输入框、系统文件夹选择器、恢复默认、打开文件夹、保存前校验；校验失败红字留在窗口内；回车保存、Esc 取消。用 `DrawToBitmap` 离屏截图与反射调用实际校验/保存方法做过测试。
- `src/FuCi.Desktop/MainForm.cs`：启动时读设置，`settings.ini` 位于词库数据目录（`ChooseWritablePath` 同级的 FuCi-Data 或 LocalAppData 回退）；解析输出目录并持有 `_outputDirectory`；`EnsureOutputDirectory` 在保存前重新探测（U 盘拔出/权限变动时可临时回退）；`SaveToFile` 与 `OpenImageExportDialog` 均传默认目录（后者通过 `ImageExportDialog(batch, defaultOutputDirectory)`）。
- `ImageExportDialog.SaveCurrentDocument` 设置 `SaveFileDialog.InitialDirectory` 为设置目录；多页 `_01`、`_02` 仍按所选文件名派生。保存失败提示现在会引导去「设置」里选可写文件夹。

**设置存储位置**：一般 `<EXE>\FuCi-Data\settings.ini`；程序目录只读时 `<EXE>` 的 `ChooseWritablePath` 会选 `%LOCALAPPDATA%\FuCi\custom-lexicon.tsv`，设置同级存到 `%LOCALAPPDATA%\FuCi\settings.ini`。原始诗稿和上传文档内容不写进设置。

**测试**：完整构建继续通过 C# 核心（15,907,886 项断言）与海报测试（4,588 项断言）。另用临时的 `.build\SettingsHarness.exe`（直接编译全部桌面源）做离屏/真实保存对话框验证：设置与路径校验单测、低完整性与正常默认目录候选、设置窗口渲染与错误状态、MainForm 启动读取已存设置、设置按钮存在；并通过 Win32 查找并点击真实的原生「保存诗稿」「保存诗卡」对话框，确认 TXT 与 1080×1440 PNG 实际落入设置的目录（31/31 通过）。这类 UI 测试会弹出真实系统对话框，未放进默认 `build.cmd`，避免拖慢/干扰普通构建。

**PillButton 的外缘底色**：`PillButton` 自己绘制圆角填充，同时用 `BackColor` 清空矩形四角；它不会自动读取父控件的真实表面颜色。放在纸面卡片内时默认的 `Palette.Paper` 正确；直接放在窗体画布或 `Masthead` 上时必须设 `BackColor = Palette.Canvas`（如设置窗口底部的取消/保存、扩充词库的上传/导入/取消/完成、页眉的设置按钮）。用离屏 `SurfaceAudit` 遍历 4 个窗体与全部 `PillButton`，逐一比较 `BackColor` 与父表面（CardPanel 取 `FillColor`，其他取父 `BackColor`），当前 29 个按钮全部一致。
