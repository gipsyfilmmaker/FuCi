# 第三方声明 / Third-party notices

## jieba 0.42.1 词典

浮辞在 `assets/noun-dictionary.tsv.gz` 中内置了一份**为离线名词发现而裁剪的词典**：

- 来源：[jieba](https://github.com/fxsjy/jieba) 0.42.1 的 `dict.txt`（MIT License）。
- 处理方式：只保留词性为 `n`、`nr`、`ns`、`nt`、`nz`、`ng`、`an`、`vn`、`j`、`s` 且由 2–6 个汉字组成的词条，保存为 `词语<TAB>词性` 的 UTF-8 文本并 gzip 压缩；同时合并了同一工作区里「名词猎手」项目的 `userdict.txt` 领域词条。
- 它只在用户上传文档时按需加载，用于“在本地找出候选名词”；不包含任何在线内容或模型推理。

```
The MIT License (MIT)

Copyright (c) 2012 fxsjy

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

## 其他说明

- `src/FuCi.Tests/Fixtures/` 里的示例文档、名词猎手导出清单来自同一工作区中前一个工具「名词猎手」，仅用于自动化测试，不包含在最终 EXE 中。
- 界面与海报所用的字体（楷体、仿宋、微软雅黑 UI、Georgia 等）来自用户系统，程序本身不打包字体文件。
- 生成的诗句来自本项目自编词库与模板；上传文档的原文只在本机内存中参与名词匹配，不会保存在词库文件中。
