"""Generate the application icon at both sizes without external dependencies."""

import struct
import zlib
from pathlib import Path

output = Path(__file__).resolve().parents[1] / "src/NhatTanMail.Web/wwwroot/img"
output.mkdir(parents=True, exist_ok=True)


def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))


def icon(size):
    pixels = bytearray()
    for row in range(size):
        pixels.append(0)
        y = (row + 0.5) / size
        for col in range(size):
            x = (col + 0.5) / size
            frame = 0.29 <= x <= 0.71 and 0.35 <= y <= 0.65
            border = x < 0.315 or x > 0.685 or y < 0.375 or y > 0.625
            flap = abs(y - (0.52 - 0.67 * abs(x - 0.5))) < 0.014
            pixels.extend((255, 255, 255) if frame and (border or flap) else (220, 38, 38))
    header = struct.pack(">2I5B", size, size, 8, 2, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(pixels)) + chunk(b"IEND", b"")


for dimension in (192, 512):
    (output / f"mail-{dimension}.png").write_bytes(icon(dimension))
