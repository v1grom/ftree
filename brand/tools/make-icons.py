#!/usr/bin/env python3
"""Пересобирает SVG/PNG/ICO Kindred из brand/svg/mark-kindred*.svg.

Нужны VectorCraft CLI (VECTORCRAFT_CLI или установка ArtCraft) и Pillow.
Запуск: python brand/tools/make-icons.py
"""
import os
import re
import shutil
import struct
import subprocess
from pathlib import Path

from PIL import Image

REPO = Path(__file__).resolve().parents[2]
BRAND = REPO / "brand"
SVG = BRAND / "svg"
EXP = BRAND / "export"
WEB = REPO / "wwwroot"
VC = (os.environ.get("VECTORCRAFT_CLI") or shutil.which("vectorcraft-cli")
      or r"C:\Program Files\ArtCraft\VectorCraft\vectorcraft-cli.exe")
PINK = "#E90765"
INK = "#121316"


def convert(src: Path, out: Path, width: int, background: str = "transparent") -> None:
    if out.exists():
        out.unlink()
    r = subprocess.run(
        [VC, "convert", str(src), str(out), "--width", str(width), "--background", background],
        capture_output=True, text=True, encoding="utf-8",
    )
    if r.returncode:
        raise SystemExit(r.stderr or r.stdout)


def icon_svg(points: str, scale: float) -> str:
    """Иконка 512 x 512: розовый квадрат и знак цветом accent-text."""
    tx = (512 - 32 * scale) / 2
    ty = (512 - 32 * scale) / 2
    return (
        '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="512" height="512">'
        f'<rect width="512" height="512" fill="{PINK}"/>'
        f'<polygon points="{points}" fill="{INK}" '
        f'transform="translate({tx:.4f} {ty:.4f}) scale({scale:.6f})"/>'
        '</svg>'
    )


def main() -> None:
    EXP.mkdir(parents=True, exist_ok=True)

    # SVG приложения: основной, мастер 16 px и одноцветный.
    for src, dst in [("mark-kindred.svg", "mark.svg"), ("mark-kindred-16.svg", "mark-16.svg")]:
        shutil.copyfile(SVG / src, WEB / dst)
    mono = (SVG / "mark-kindred.svg").read_text(encoding="utf-8").replace(
        'fill="#e90765"', 'fill="currentColor"'
    )
    (SVG / "mark-kindred-mono.svg").write_text(mono, encoding="utf-8")
    shutil.copyfile(SVG / "mark-kindred-mono.svg", WEB / "mark-mono.svg")

    # Иконки приложения: обычная и maskable (знак меньше, внутри безопасной зоны).
    text = (SVG / "mark-kindred.svg").read_text(encoding="utf-8")
    points = re.search(r'<polygon[^>]*points="([^"]+)"', text).group(1)
    (SVG / "icon-app.svg").write_text(icon_svg(points, 0.66 * 512 / 28), encoding="utf-8")
    (SVG / "icon-maskable.svg").write_text(icon_svg(points, 0.44 * 512 / 28), encoding="utf-8")
    for name, src, size in [
        ("icon-192.png", "icon-app.svg", 192),
        ("icon-512.png", "icon-app.svg", 512),
        ("icon-maskable-512.png", "icon-maskable.svg", 512),
        ("apple-touch-icon.png", "icon-app.svg", 180),
    ]:
        convert(SVG / src, EXP / name, size)
        shutil.copyfile(EXP / name, WEB / name)

    # PNG знака в настоящих размерах: 16 и 24 — отдельные мастера.
    for s in (16, 24, 32, 48, 64, 128, 256, 512):
        src = "mark-kindred-16.svg" if s == 16 else "mark-kindred-24.svg" if s == 24 else "mark-kindred.svg"
        convert(SVG / src, EXP / f"mark-{s}.png", s)

    # ICO из PNG-кадров: 16, 24, 32, 48, 64, 256.
    frames = []
    for s in (16, 24, 32, 48, 64, 256):
        src = SVG / ("mark-kindred-16.svg" if s == 16 else "mark-kindred-24.svg" if s == 24 else "mark-kindred.svg")
        png = EXP / f"_ico-{s}.png"
        convert(src, png, s)
        frames.append((s, png.read_bytes()))
    header = struct.pack("<HHH", 0, 1, len(frames))
    offset = 6 + 16 * len(frames)
    directory = b""
    data = b""
    for s, blob in frames:
        w = 0 if s >= 256 else s
        h = 0 if s >= 256 else s
        directory += struct.pack("<BBBBHHII", w, h, 0, 0, 1, 32, len(blob), offset)
        data += blob
        offset += len(blob)
    (EXP / "kindred.ico").write_bytes(header + directory + data)
    shutil.copyfile(EXP / "kindred.ico", WEB / "favicon.ico")
    for s in (16, 24, 32, 48, 64, 256):
        (EXP / f"_ico-{s}.png").unlink()
    print("OK: mark SVG, PNG 16–512, icons, favicon.ico")


if __name__ == "__main__":
    main()
