#!/usr/bin/env python3
"""Build the single-file offline HTML demo.

Source of truth for words/templates stays the C# desktop core. This script copies those
arrays into web/src/data.json, then inlines style.css + data + engine.js + app.js into
web/index.html. The generated HTML has no runtime dependency on Python, the network,
external fonts, or any CDN.
"""

from __future__ import annotations

import json
import pathlib
import re
import sys


ROOT = pathlib.Path(__file__).resolve().parents[1]
CORE = ROOT / "src" / "FuCi.Core"
WEB = ROOT / "web"
SRC = WEB / "src"
DOCS = ROOT / "docs"


def read(path: pathlib.Path) -> str:
    return path.read_text(encoding="utf-8")


def unescape_csharp_literals(chunk: str) -> list[str]:
    # Templates/words only contain plain Chinese + punctuation; json.loads decodes C# escapes.
    values = re.findall(r'"((?:[^"\\]|\\.)*)"', chunk)
    return [json.loads('"' + value + '"') for value in values]


def extract_words() -> dict[str, list[str]]:
    lex = read(CORE / "Lexicon.cs")
    array_names = {
        "Images": "N",
        "Concepts": "A",
        "Objects": "O",
        "Modifiers": "M",
        "Verbs": "V",
        "Agents": "P",
        "Quantifiers": "Q",
        "Openers": "D",
    }
    words: dict[str, list[str]] = {}
    for name, kind in array_names.items():
        match = re.search(
            r"public static readonly string\[\] " + name + r"\s*=\s*\{(.*?)\};",
            lex,
            re.S,
        )
        if not match:
            raise RuntimeError(f"Could not find Lexicon.{name}")
        words[kind] = unescape_csharp_literals(match.group(1))
    return words


def extract_line_patterns(tpl_source: str, method: str) -> list[str]:
    start = tpl_source.index("private static LineTemplate[] " + method + "()")
    end = tpl_source.find("private static LineTemplate[]", start + 20)
    if end < 0:
        end = tpl_source.find("private static TitleTemplate[]", start + 20)
    chunk = tpl_source[start:end]
    match = re.search(r"string\[\] patterns = new string\[\]\s*\{(.*?)\};", chunk, re.S)
    if not match:
        raise RuntimeError(f"Could not find patterns in {method}")
    return unescape_csharp_literals(match.group(1))


def extract_templates() -> dict:
    tpl_source = read(CORE / "TemplateCatalog.cs")
    style_keys = ["lyric", "treatise", "bureaucratic", "absurd"]
    mode_names = ["Lyric", "Treatise", "Bureaucratic", "Absurd"]
    own = {}
    titles = {}
    for key, mode in zip(style_keys, mode_names):
        own[key] = extract_line_patterns(tpl_source, "Build" + mode + "Lines")
        match = re.search(
            r"BuildTitles\(PoemMode\." + mode + r", new string\[\]\s*\{(.*?)\}\)",
            tpl_source,
            re.S,
        )
        if not match:
            raise RuntimeError(f"Could not find titles for {mode}")
        titles[key] = unescape_csharp_literals(match.group(1))
    return {
        "shared": extract_line_patterns(tpl_source, "BuildSharedLines"),
        "own": own,
        "titles": titles,
    }


def replace_marker(html: str, marker: str, content: str, name: str) -> str:
    token = "/*__" + marker + "__*/"
    if html.count(token) != 1:
        raise RuntimeError(f"Expected exactly one {token} in template")
    if "</script" in content.lower() and marker in ("DATA", "ENGINE", "APP"):
        content = re.sub(r"</script", r"<\\/script", content, flags=re.I)
    return html.replace(token, content)


def main() -> int:
    data = extract_words()
    templates = extract_templates()
    payload = {"words": data, **templates}

    SRC.mkdir(parents=True, exist_ok=True)
    (SRC / "data.json").write_text(
        json.dumps(payload, ensure_ascii=False, separators=(",", ":")), encoding="utf-8"
    )

    template = read(SRC / "index.template.html")
    style = read(SRC / "style.css")
    engine = read(SRC / "engine.js")
    app = read(SRC / "app.js")
    inline_data = json.dumps(payload, ensure_ascii=False, separators=(",", ":"))
    inline_data = inline_data.replace("</", "<\\/").replace("\u2028", "\\u2028").replace("\u2029", "\\u2029")

    html = template
    html = replace_marker(html, "STYLE", style, "style.css")
    html = replace_marker(html, "DATA", inline_data, "data.json")
    html = replace_marker(html, "ENGINE", engine, "engine.js")
    html = replace_marker(html, "APP", app, "app.js")
    if "/*__" in html and "__*/" in html:
        raise RuntimeError("Unreplaced template marker remains")

    output = WEB / "index.html"
    output.write_text(html, encoding="utf-8", newline="\n")

    # GitHub Pages' "Deploy from a branch" source can only be / (root) or /docs.
    # Keep a byte-identical copy in docs/ so the main /docs publishing source
    # serves the interactive single-file demo instead of this repo's README.
    DOCS.mkdir(parents=True, exist_ok=True)
    published = DOCS / "index.html"
    published.write_bytes(output.read_bytes())

    word_count = sum(len(words) for words in data.values())
    print(f"word entries: {word_count} ({', '.join(k + '=' + str(len(v)) for k, v in data.items())})")
    print(
        "line templates: shared=%d own=%s; title templates=%s"
        % (
            len(templates["shared"]),
            "/".join(str(len(templates["own"][k])) for k in ("lyric", "treatise", "bureaucratic", "absurd")),
            "/".join(str(len(templates["titles"][k])) for k in ("lyric", "treatise", "bureaucratic", "absurd")),
        )
    )
    print(f"wrote {output.relative_to(ROOT)} ({output.stat().st_size:,} bytes)")
    print(f"mirrored {published.relative_to(ROOT)} ({published.stat().st_size:,} bytes)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
