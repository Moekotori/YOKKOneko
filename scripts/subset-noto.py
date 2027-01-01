"""Rebuild the optional JP/KR UI font subsets from local Noto Sans variable TTFs."""

import argparse
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont

GAME = Path(__file__).resolve().parents[1] / "game"


def characters(locale: str, cmap: dict[int, str]) -> set[int]:
    if locale == "jp":
        text = set((GAME / "i18n/ja.po").read_text(encoding="utf-8") + "日本語")
        return {c for c in cmap if 0x3000 <= c <= 0x30FF or 0xFF01 <= c <= 0xFF9F
                or (c >= 0x3400 and chr(c) in text)}
    # Keep Hangul for song titles, names and free text, including syllables absent from the PO.
    return {c for c in cmap if 0xAC00 <= c <= 0xD7A3 or 0x1100 <= c <= 0x11FF
            or 0x3130 <= c <= 0x318F or 0xA960 <= c <= 0xA97F or 0xD7B0 <= c <= 0xD7FF}


def build(locale: str, source: Path, output: Path) -> None:
    with TTFont(source, recalcTimestamp=False) as font:
        family = font["name"].getDebugName(16) or font["name"].getDebugName(1)
        if family != "Noto Sans " + locale.upper() or "fvar" not in font:
            raise ValueError(f"Expected Noto Sans {locale.upper()} variable font, got {source}")
        codes = characters(locale, font.getBestCmap())
        options = subset.Options()
        options.hinting = False
        options.layout_features = ["locl", "ccmp", "mark", "kern", "liga", "ljmo", "vjmo", "tjmo"]
        builder = subset.Subsetter(options=options)
        builder.populate(unicodes=codes)
        builder.subset(font)
        # Match the MiSans line box so mixing scripts does not change row heights.
        font["hhea"].ascent, font["hhea"].descent = 1044, -282
        output.mkdir(parents=True, exist_ok=True)
        path = output / f"noto-{locale}.ttf"
        font.save(path)
        print(f"{path}: {len(codes)} characters")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--jp", type=Path, help="NotoSansJP[wght].ttf")
    parser.add_argument("--kr", type=Path, help="NotoSansKR[wght].ttf")
    parser.add_argument("--output", type=Path, default=GAME / "assets/fonts")
    args = parser.parse_args()
    if not args.jp and not args.kr:
        parser.error("provide --jp, --kr or both")
    if args.jp:
        build("jp", args.jp, args.output)
    if args.kr:
        build("kr", args.kr, args.output)
