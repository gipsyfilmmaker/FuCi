# 浮辞 · AI Works 封面

## 交付文件

| 文件 | 规格 | 建议用途 |
| --- | --- | --- |
| [`fuci-ai-works-cover-1600x900.png`](fuci-ai-works-cover-1600x900.png) | 1600×900 · PNG · 1,591,026 字节 | **主封面**，16:9，AI Works 项目封面上传 |
| [`fuci-ai-works-cover-1200x675.jpg`](fuci-ai-works-cover-1200x675.jpg) | 1200×675 · JPG · 125,039 字节 | 同版式的轻量 JPG，便于对图片大小敏感的页面 |
| [`fuci-ai-works-cover-thumbnail-400x225.png`](fuci-ai-works-cover-thumbnail-400x225.png) | 400×225 · PNG | 缩略图可读性检查，不建议作为主上传 |
| [`cover-16x9.html`](cover-16x9.html) | 可编辑 HTML/CSS 源 | 改字、换色、重新渲染 |
| [`render-cover.js`](render-cover.js) | 无头 Chrome 渲染脚本 | 重新导出 1600×900 PNG |

主封面 SHA-256：`92A14FC690D7CD29A41C57332A5D15D935471058DA41919C8316BF255436305F`。  
JPG 版本由主 PNG 用 Lanczos 缩放并高质量压缩（Pillow）；没有改变设计内容。

## 设计

- **配色**：米纸底 `#f5eddf`、深松绿 `#17362f`、朱砂红 `#b0462e`、落日金 `#c39a64`；复用浮辞原有视觉系统。
- **第一眼**：超大书法字「浮辞」+ 朱砂「。」+ 主张「词藻管够，逻辑不包。」；缩到 400×225 时标题与主张仍清晰。
- **右侧**：深色诗卡面板——落日、月亮/修辞词牌、两首真实示例诗稿节选：
  - 《倔强的群岛》「云层关评论了，／树影啊，／沙漏、矩阵与五克蝉鸣。」——取自 [`../samples/示例诗稿-浮辞.txt`](../samples/示例诗稿-浮辞.txt) 第 01 首（抒情节选，封面按版面需要重新断行）；
  - 《带刺的放大镜使用说明》「雪地的存在，／以实物为准。」——取自同一示例第 04 首（公文）。
- **文案**：「一个完全离线、零模型的现代诗生成器。点三下鼠标，写一百首不太讲道理的诗。」；底部「不联网，不调用模型，只调用词藻」。
- **不使用**外部图片、在线字体或图像生成模型；封面用本地系统字体与 CSS 绘制，再用无头 Chrome 截图为 PNG。文字可继续编辑。

## 重新渲染

在 `docs\ai-works-cover` 下运行（Node.js，含全局 `WebSocket` 的版本；Chrome/Edge 默认安装路径或 `CHROME_PATH` 指定）：

```powershell
node render-cover.js
```

输出会覆盖 `fuci-ai-works-cover-1600x900.png`；JPG 与缩略图由读取 PNG 的 Pillow 脚本另行缩放。

## 平台要求说明

找不到官方公开的精确封面比例/尺寸页面；可查的 AI Works 发布引导（第三方整理，2026-08-10 创建页字段）写的是：项目封面**选填**，支持上传或智能生成，**上传图片不超过 5 MB**，应选择能让缩略图仍辨认出产品特征的图，**避免堆叠小字**。因此先提供通用 16:9 的 1600×900 主版（1.59 MB），并额外准备 1200×675 JPG。若知乎后台上传页实际提示了别的比例，可以以页面为准再基于 `cover-16x9.html` 调整。

来源：[知乎 AI Works：把 AI 项目带到真实用户面前 — 项目发布指南](https://qunzhizeqiang.cn/insights/zhihu-ai-works-project-publishing-guide/#1)（第三方指南；上传时仍以知乎页面实际提示为准）。
