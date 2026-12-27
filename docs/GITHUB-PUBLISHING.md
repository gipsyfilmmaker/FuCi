# 把浮辞分享到 GitHub：实用发布建议

仓库：<https://github.com/gipsyfilmmaker/FuCi>（2026-12-27 检查：public、默认分支 `main`、目前为空、尚未选择 License）

## 结论：不要只上传一个 HTML 文件

只上传 `web/index.html` 在 GitHub 上**不能直接当网页玩**：仓库里的 `.html` 默认是源码视图，Raw 链接也不保证以 `text/html` 展示。建议把「在线试玩 / 下载桌面版 / 看源码」三件事分开：

| 用途 | 放哪里 | 用户怎么用 |
| --- | --- | --- |
| 立即试玩（不装东西） | **GitHub Pages**，发布分支 `main` 的 `/docs` 目录 | 打开 `https://gipsyfilmmaker.github.io/FuCi/`，浏览器里直接造诗、复制、导出 TXT |
| Windows 完整版 | **GitHub Releases** | 下载 `FuCi-v1.0.0-zh-CN.exe`（或保留中文文件名） |
| 可信、可审查、可复现 | 仓库源码：`src/`、`web/`、`tools/`、`assets/`、构建脚本、文档、测试 | 看实现、提 Issue、自己从源码构建 |

`web/index.html` 是构建产物（约 104 KB，CSS/JS/词库全内联）。它适合发到 Pages/Release，但**不建议作为仓库里唯一的文件**；源码应保留，否则想改一个词都要解压整份 HTML。

## 推荐上传结构

仓库根目录建议直接是目前的 `fuchi-poet/`：

```text
FuCi/
├─ README.md                    # 仓库首页：先放「在线试玩」「下载 Windows 版」两个按钮
├─ LICENSE                      # 目前没有；想让人使用/修改，建议明确选择（如 MIT）
├─ THIRD_PARTY_NOTICES.md       # 保留 jieba 词典的 MIT 声明
├─ .gitignore                   # 已有；忽略 .build/、dist/FuCi-Data/、*.tmp*
├─ build.ps1 / build.cmd
├─ src/                         # C# 核心、桌面、测试（约 51 个文件）
├─ web/                         # 中文离线网页：index.html + src/ + tests/ + README
├─ tools/                       # 图标、词典、HTML 构建
├─ assets/                      # 图标 + 名词种子词典（约 1 MB）
├─ docs/                        # 架构、截图、示例诗稿/诗卡、AI Works 封面
│  ├─ index.html               # GitHub Pages 站点入口（web/index.html 的逐字节副本）
│  └─ .nojekyll                # 让 Pages 原样提供单文件 HTML，不经过 Jekyll
└─ dist/                        # 中文 EXE + SHA256SUMS.txt（约 1.3 MB；另可在 Releases 提供下载）
```

**不要提交：**

- `.build/`（编译缓存、Chrome profile、测试截图等，约 28 MB；已在 `.gitignore`）；
- `FuCi-Data/`、`dist/FuCi-Data/`（本机设置、自选词库、导出文件）；当前 `.gitignore` 只忽略了 `dist/FuCi-Data/`，如本机根目录出现 `FuCi-Data/` 也应忽略；
- 任何用户生成的 `浮辞输出`、个人词库、API Key/Token/凭据、`.chrome-profile/` 等。

> 本次首次公开只包含中文版：英文 `en/` 与 `dist/en/` 仍保留在本地磁盘，但已加入本仓库的 `.git/info/exclude`，不进入首次提交；根 README 的英文版介绍与相关链接也已暂时移除。以后准备公开英文版时再移除排除规则并加回介绍。

## 1）开启 GitHub Pages（在线试玩）

在仓库页面：`Settings → Pages → Build and deployment → Source: Deploy from a branch → Branch: main /docs → Save`。

发布后通常会得到：

`https://gipsyfilmmaker.github.io/FuCi/`

这个地址可以直接作为 AI Works 项目的「在线体验」链接。网页版纯前端、无服务器、无 API Key；因为 `web/index.html` 是单文件，不需要额外静态资源或 Jekyll 构建。

> **为什么不是 `/web`？** GitHub Pages 的 “Deploy from a branch” 文件夹下拉框只列出 `/ (root)` 和 `/docs`（GitHub 官方限制，不是仓库问题），搜索 `web` 会显示 “No results found”。所以仓库把 `web/index.html` 同步了一份到 `docs/index.html`，并放了 `docs/.nojekyll`；`tools/build-web.py` 每次重新构建网页时会自动同步 `docs/index.html`，不会再出现两份不同步的问题。如果更想保留 `/web` 目录名，可以改用 GitHub Actions 的 Pages 部署（upload-pages-artifact 指定 `web`），但维护一个 workflow 比 `/docs` 方案复杂，当前不需要。

## 2）用 Releases 发 Windows EXE

推荐做法：

1. 在 GitHub 仓库右侧 `Releases → Draft a new release`；
2. Tag 例如 `v1.0.0`，标题 `浮辞 v1.0.0（中文版）`；
3. 上传 Release asset：当前 [`dist/浮辞-现代诗生成器.exe`](../dist/浮辞-现代诗生成器.exe)（1,265,152 字节，SHA-256 `19944B36DCB5F0454A4B95606414B58A225D5708A65A2274181B8B4BDF49B891`）；建议文件名用 ASCII，如 `FuCi-v1.0.0-zh-CN.exe`，避免下载 URL 中文编码问题；
4. 同时上传/贴出 `SHA256SUMS.txt`；Release Notes 写明：Windows 10/11、单文件、不联网、零模型；EXE 未做商业代码签名，SmartScreen 可能提示，请核对 SHA-256；
5. 需要的话把 `web/index.html` 也附在 Release（方便只想下载单个离线 HTML 的用户）。

本次首版把 `dist/`（中文 EXE + `SHA256SUMS.txt`，约 1.3 MB）一并提交，让 README 中的相对下载链接直接可用；同时仍建议在 Releases 上传同一 EXE 方便非开发者一键下载。长期更推荐：**二进制放 Release，Git source 只放源码和网页产物**；若以后不提交 `dist/`，请把 README 的下载链接改成 `https://github.com/gipsyfilmmaker/FuCi/releases/latest`。

## 3）仓库首页第一屏

README 顶部建议在现有标题/截图下面增加一个很短的两行区（Pages 和 Release 都建好后再提交）：

```markdown
**立即体验**：[在线网页版](https://gipsyfilmmaker.github.io/FuCi/)（无需安装）

**下载 Windows 版**：[最新 Release](https://github.com/gipsyfilmmaker/FuCi/releases/latest)
```

其余现有中文 README 已经写清：功能、三枚旋钮、文档词库、诗卡工坊、隐私、已知限制、构建与测试。GitHub 的 Markdown 能直接渲染已有的相对图片和文档链接；只需确保 `dist` 的去留与链接一致。

## 4）License 与 AI Works 文案

- 当前 GitHub API 显示 `license: null`。公开仓库不等于允许别人使用/修改；若希望社区试用、提交 PR、二次创作，建议加 `LICENSE`（如 MIT）。同时保留 [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md)，其中包含 jieba 词典的第三方许可说明。
- AI Works 活动里请**如实标注**：这是一个 Vibe-coded 的离线词藻拼贴引擎，**运行时不调用任何大模型**，不是“AI 自动写诗”。这恰好是它的特点和记忆点，不需要包装成大模型作品。“AI Works”可以展示 Vibe Coding 的工程与产品完成度。
- 活动若要求在线体验链接，用 GitHub Pages；Windows EXE 作为额外下载。不要把 EXE 放进网页 iframe（浏览器无法运行，也不送进沙箱）。

## 5）本地 Git 状态与推送

本地仓库已经初始化并完成首次提交（尚未 push）：

- 工作区：`G:\DSH-Workspace\fuchi-poet`
- 分支：`main`；远程 `origin`：`https://github.com/gipsyfilmmaker/FuCi.git`
- 本地作者配置：`gipsyfilmmaker <101188078+gipsyfilmmaker@users.noreply.github.com>`（仅仓库级，不会改全局设置）
- 首次提交：`Initial public release: Fuci Chinese edition`；只包含中文版源码、文档、中文 EXE 与封面。英文 `en/`、`dist/en/` 保留在本地但不提交
- `.build/`、`dist/FuCi-Data/` 被 `.gitignore` 忽略；`en/`、`dist/en/` 被本地 `.git/info/exclude` 排除；提交前已扫描暂存文本，未发现凭证类字符串

确认无误后，在 PowerShell 里推送（第一次会弹出 GitHub 登录，不需要把 Token 发到聊天里）：

```powershell
cd G:\DSH-Workspace\fuchi-poet
git status --short --branch
git log -1 --oneline
git push -u origin main
```

推送后，后续更新就是：

```powershell
git add <改动文件>
git commit -m "说明改了什么"
git push
```

以后不要把 `.build`、`FuCi-Data` 或个人工作区加入提交；提交前用 `git status --short` 看清单，用 `git grep -n -I -E "(api[_-]?key|token|password|secret)"` 自查文本。若要改本地作者信息，可在推送前修改 `git config user.name/user.email` 后执行 `git commit --amend --reset-author --no-edit`。

## 6）AI Works 封面

已生成在 [`docs/ai-works-cover/`](ai-works-cover/README.md)：

- **主封面**：[`fuci-ai-works-cover-1600x900.png`](ai-works-cover/fuci-ai-works-cover-1600x900.png)（16:9，1600×900，1,591,026 字节，< 5 MB）；
- 适配版：[`fuci-ai-works-cover-1200x675.jpg`](ai-works-cover/fuci-ai-works-cover-1200x675.jpg)（1200×675，125,039 字节）。

封面视觉：米纸色 + 深松绿 + 朱砂红；大字「浮辞」、主张「词藻管够，逻辑不包。」以及用真实示例诗稿片段做的诗卡。不是用图像生成模型做的，文字为可编辑 HTML/CSS 源，在 [`cover-16x9.html`](ai-works-cover/cover-16x9.html)。

来源说明：AI Works 引导文章提到项目封面为选填、上传图片不超过 5 MB、缩略图仍需能辨认产品；我没有在公开页面找到官方规定的精确宽高比，所以先出通用的 16:9。详见封面文件夹 README 的来源与使用说明。

## 7）AI Works 投稿文案参考（可直接改）

- **项目名**：浮辞 FuCi · 批量现代诗生成器
- **一句话简介**：一个完全离线、零模型的现代诗小工具：拧三枚旋钮，批量写出辞藻华丽、不太讲道理的小诗。
- **在线体验**：开启 Pages 后填 `https://gipsyfilmmaker.github.io/FuCi/`
- **标签**：Vibe Coding、创意写作、现代诗、离线工具、纯前端
- **项目说明开头**：
  > 浮辞是一个不调用大模型、不联网的离线词藻拼贴器。它把 4 种腔调（抒情 / 玄思 / 公文 / 荒诞）、2,473 个中文词藻和可上传的私人词库，按三枚旋钮（首数、每行字数、每首字数）组装成批量现代诗。你可以一次写 100 首，把文档变成只属于自己的词库，再把喜欢的诗做成 1080×1440 的分享诗卡。它不保证通顺，只负责把月亮、邮差、修辞和“正在审批的黄昏”放在同一首诗里。
- **可以提醒评委的点**：纯离线零 API 成本、中文桌面 EXE 单文件、离线网页 Demo、C#/.NET Framework + 原生 WinForms、零 SDK 构建、上万条自动化断言；AI Works 展示的是 Vibe Coding 的完成度，而不是运行时模型能力。
