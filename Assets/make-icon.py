"""Regenerate Assets/app.png and Assets/app.ico from the two SVG masters.

Two artworks on purpose: the neumorphic tile carries its detail in 2-4% luminance deltas, which a
24 px grid cannot hold, so the shell sizes get a simplified high-contrast mark. Measured spread at
24 px: 47 (single-artwork downscale) vs 194 (this split).

    python Assets/make-icon.py
"""
import io
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image

ASSETS = Path(__file__).resolve().parent
CHROME = Path(r"C:\Program Files\Google\Chrome\Application\chrome.exe")
LARGE = ASSETS / "app-icon-lg.svg"   # 64 px and up: folder + media cards + badge
SMALL = ASSETS / "app-icon-sm.svg"   # 16-48 px: folder + sort arrows only
LARGE_SIZES = [(256, 256), (128, 128), (96, 96), (64, 64)]
SMALL_SIZES = [(48, 48), (40, 40), (32, 32), (24, 24), (20, 20), (16, 16)]


def render(svg: Path) -> Image.Image:
    with tempfile.TemporaryDirectory() as tmp:
        png = Path(tmp) / "out.png"
        subprocess.run(
            [str(CHROME), "--headless=new", "--disable-gpu", "--hide-scrollbars",
             "--default-background-color=00000000", "--window-size=512,512",
             f"--screenshot={png}", str(svg)],
            check=True, capture_output=True, timeout=120)
        return Image.open(png).convert("RGBA")


def dib(img: Image.Image) -> bytes:
    """BMP/DIB entry, the format GDI+ and the shell have always understood: BITMAPINFOHEADER with a
    doubled height (colour + AND mask), BGRA bottom-up, then a 1 bpp mask padded to 32 bits."""
    w, h = img.size
    px = img.load()
    rows = bytearray()
    for y in range(h - 1, -1, -1):
        for x in range(w):
            r, g, b, a = px[x, y]
            rows += bytes((b, g, r, a))
    mask_row = ((w + 31) // 32) * 4
    mask = bytearray()
    for y in range(h - 1, -1, -1):
        line = bytearray(mask_row)
        for x in range(w):
            if px[x, y][3] == 0:
                line[x // 8] |= 0x80 >> (x % 8)
        mask += line
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0,
                         len(rows) + len(mask), 0, 0, 0, 0)
    return header + bytes(rows) + bytes(mask)


def write_ico(path: Path, frames: list[tuple[tuple[int, int], Image.Image]]) -> None:
    """256 px as PNG (the modern shell path), everything smaller as DIB so that
    new Icon(path) in System.Drawing - which TrayIcon uses - can still decode the file."""
    body = b""
    directory = b""
    payloads = []
    for (w, h), img in frames:
        buf = io.BytesIO()
        if (w, h) == (256, 256):
            img.save(buf, format="PNG", optimize=True)
        else:
            buf.write(dib(img))
        payloads.append(buf.getvalue())
    for ((w, h), _img), data in zip(frames, payloads):
        directory += struct.pack(
            "<BBBBHHII",
            w % 256, h % 256, 0, 0, 1, 32, len(data), 6 + 16 * len(frames) + len(body))
        body += data
    path.write_bytes(struct.pack("<HHH", 0, 1, len(frames)) + directory + body)


def main() -> int:
    large, small = render(LARGE), render(SMALL)
    small.save(ASSETS / "app.png")
    frames = [(s, (large if s in LARGE_SIZES else small).resize(s, Image.LANCZOS))
              for s in LARGE_SIZES + SMALL_SIZES]
    write_ico(ASSETS / "app.ico", sorted(frames, key=lambda f: -f[0][0]))
    check = Image.open(ASSETS / "app.ico")
    print("png :", Image.open(ASSETS / "app.png").size)
    print("ico :", sorted(check.ico.sizes(), reverse=True), len(check.ico.entry), "entries")
    return 0


if __name__ == "__main__":
    sys.exit(main())
