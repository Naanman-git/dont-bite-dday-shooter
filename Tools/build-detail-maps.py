"""Generate seamless tileable high-frequency Detail Normal Maps (zero external deps)."""
from pathlib import Path
import math
import random
import struct
import zlib

OUT = Path(__file__).resolve().parents[1] / "Runner/Assets/Resources/Front"
SIZE = 512


def write_png_rgb(path, width, height, rgb_bytes):
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    raw = bytearray()
    stride = width * 3
    for y in range(height):
        raw.append(0)
        start = y * stride
        raw.extend(rgb_bytes[start:start + stride])

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(bytes(raw), 6)) + chunk(b"IEND", b"")
    path.write_bytes(png)


def tileable_field(rng, size, grid):
    base = [[rng.random() for _ in range(grid)] for _ in range(grid)]
    xs = [x * grid / size for x in range(size)]
    x0s = [int(v) % grid for v in xs]
    x1s = [(i + 1) % grid for i in x0s]
    fxs = [(v - int(v)) ** 2 * (3.0 - 2.0 * (v - int(v))) for v in xs]

    out = [0.0] * (size * size)
    for y in range(size):
        vy = y * grid / size
        y0 = int(vy) % grid
        y1 = (y0 + 1) % grid
        fy = vy - int(vy)
        fy = fy * fy * (3.0 - 2.0 * fy)
        row0 = base[y0]
        row1 = base[y1]
        off = y * size
        inv_fy = 1.0 - fy
        for x in range(size):
            x0, x1, fx = x0s[x], x1s[x], fxs[x]
            top = row0[x0] * (1.0 - fx) + row0[x1] * fx
            bot = row1[x0] * (1.0 - fx) + row1[x1] * fx
            out[off + x] = top * inv_fy + bot * fy
    return out


def build_normal_png(height, strength, out_path):
    rgb = bytearray(SIZE * SIZE * 3)
    s = SIZE
    for y in range(s):
        ym = ((y - 1) % s) * s
        yp = ((y + 1) % s) * s
        row = y * s
        for x in range(s):
            xm = (x - 1) % s
            xp = (x + 1) % s
            dx = (height[row + xm] - height[row + xp]) * strength
            dy = (height[yp + x] - height[ym + x]) * strength
            inv = 1.0 / math.sqrt(dx * dx + dy * dy + 1.0)
            idx = (row + x) * 3
            rgb[idx] = max(0, min(255, int((dx * inv * 0.5 + 0.5) * 255.0)))
            rgb[idx + 1] = max(0, min(255, int((dy * inv * 0.5 + 0.5) * 255.0)))
            rgb[idx + 2] = max(0, min(255, int((inv * 0.5 + 0.5) * 255.0)))
    write_png_rgb(out_path, s, s, rgb)
    print(f"Wrote {out_path.name} ({out_path.stat().st_size // 1024} KB)")


def normalize(arr):
    lo = min(arr)
    span = max(arr) - lo + 1e-6
    inv = 1.0 / span
    return [(v - lo) * inv for v in arr]


def build_concrete_detail():
    rng = random.Random(1944)
    n16 = tileable_field(rng, SIZE, 16)
    n48 = tileable_field(rng, SIZE, 48)
    n128 = tileable_field(rng, SIZE, 128)
    pits = tileable_field(rng, SIZE, 64)
    ridge = tileable_field(rng, SIZE, 12)
    h = [0.0] * (SIZE * SIZE)
    for i in range(SIZE * SIZE):
        v = n16[i] * 0.25 + n48[i] * 0.25 + n128[i] * 0.28 + rng.random() * 0.22
        if pits[i] < 0.20:
            v -= min(0.55, (0.20 - pits[i]) * 3.2)
        cr = 1.0 - abs(ridge[i] * 2.0 - 1.0)
        if cr > 0.90:
            v -= min(0.35, (cr - 0.90) * 4.5)
        h[i] = v
    build_normal_png(normalize(h), 4.2, OUT / "concreteDetailNormal.png")


def build_brick_detail():
    rng = random.Random(1945)
    n24 = tileable_field(rng, SIZE, 24)
    n64 = tileable_field(rng, SIZE, 64)
    n160 = tileable_field(rng, SIZE, 160)
    chips = tileable_field(rng, SIZE, 40)
    h = [0.0] * (SIZE * SIZE)
    for i in range(SIZE * SIZE):
        v = n24[i] * 0.20 + n64[i] * 0.30 + n160[i] * 0.30 + rng.random() * 0.20
        if chips[i] < 0.23:
            v -= min(0.45, (0.23 - chips[i]) * 2.8)
        h[i] = v
    build_normal_png(normalize(h), 5.0, OUT / "brickDetailNormal.png")


if __name__ == "__main__":
    build_concrete_detail()
    build_brick_detail()
