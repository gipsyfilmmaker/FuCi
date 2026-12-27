# -*- coding: utf-8 -*-
"""Build the compact, read-only noun seed dictionary bundled into FuCi.

Source: jieba 0.42.1 dict.txt (MIT, https://github.com/fxsjy/jieba) and the
custom userdict.txt from the local NounHunter project.  We keep only noun-like
POS entries that consist of 2-6 Han characters.  At runtime the extractor first
matches these known nouns (longest match), then layers manual words and
NounHunter list imports on top.
"""
from __future__ import annotations

import gzip
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
JIEBA_DICT = ROOT.parent / "noun-hunter" / "vendor" / "jieba" / "dict.txt"
USER_DICT = ROOT.parent / "noun-hunter" / "userdict.txt"
OUTPUT = ROOT / "assets" / "noun-dictionary.tsv.gz"

NOUN_TAGS = {"n", "nr", "ns", "nt", "nz", "ng", "an", "vn", "j", "s"}
HAN_WORD = re.compile(r"^[\u3400-\u4dbf\u4e00-\u9fff]{2,6}$")


def main() -> int:
    jieba_path = Path(sys.argv[1]) if len(sys.argv) > 1 else JIEBA_DICT
    user_path = Path(sys.argv[2]) if len(sys.argv) > 2 else USER_DICT
    output_path = Path(sys.argv[3]) if len(sys.argv) > 3 else OUTPUT
    if not jieba_path.exists():
        print(f"Missing jieba dictionary: {jieba_path}", file=sys.stderr)
        return 2

    entries: dict[str, str] = {}
    with jieba_path.open("r", encoding="utf-8", errors="ignore") as fh:
        for line in fh:
            parts = line.rstrip("\n").split(" ")
            if len(parts) < 3:
                continue
            word, tag = parts[0], parts[2]
            if tag in NOUN_TAGS and HAN_WORD.match(word):
                entries.setdefault(word, tag)

    # The previous tool's user dictionary contains domain terms; merge them
    # with priority so words such as 产品经理 / 数据分析 are always available.
    if user_path.exists():
        with user_path.open("r", encoding="utf-8-sig", errors="ignore") as fh:
            for line in fh:
                line = line.strip()
                if not line or line.startswith("#"):
                    continue
                parts = line.split()
                if len(parts) < 3:
                    continue
                word, tag = parts[0], parts[2]
                if tag not in NOUN_TAGS:
                    tag = "n"
                if HAN_WORD.match(word):
                    entries[word] = tag

    output_path.parent.mkdir(parents=True, exist_ok=True)
    rows = sorted(entries.items(), key=lambda item: item[0])
    payload = "".join(f"{word}\t{tag}\n" for word, tag in rows).encode("utf-8")
    with output_path.open("wb") as raw:
        with gzip.GzipFile(filename="", mode="wb", fileobj=raw, mtime=0, compresslevel=9) as gz:
            gz.write(payload)
    print(f"Wrote {output_path} ({len(rows)} words, gzip {output_path.stat().st_size:,} bytes)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
