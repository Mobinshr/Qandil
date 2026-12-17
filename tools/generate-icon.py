from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "src" / "QandilW" / "Assets" / "Qandil-W.ico"
OUTPUT.parent.mkdir(parents=True, exist_ok=True)

def build_icon(size: int) -> Image.Image:
    image = Image.new("RGBA", (size, size), (7, 29, 43, 255))
    draw = ImageDraw.Draw(image)

    for y in range(size):
        ratio = y / max(1, size - 1)
        top = (9, 44, 63)
        bottom = (12, 118, 115)
        color = tuple(int(top[i] * (1 - ratio) + bottom[i] * ratio) for i in range(3)) + (255,)
        draw.line((0, y, size, y), fill=color)

    margin = max(1, int(size * 0.035))
    draw.rounded_rectangle(
        (margin, margin, size - margin - 1, size - margin - 1),
        radius=max(2, int(size * 0.21)),
        outline=(91, 220, 207, 220),
        width=max(1, size // 48),
    )

    draw.ellipse(
        (int(size * 0.55), int(size * 0.12), int(size * 0.84), int(size * 0.41)),
        fill=(255, 207, 103, 255),
    )

    cloud = (235, 248, 250, 255)
    draw.ellipse((int(size * 0.16), int(size * 0.36), int(size * 0.55), int(size * 0.78)), fill=cloud)
    draw.ellipse((int(size * 0.35), int(size * 0.27), int(size * 0.75), int(size * 0.76)), fill=cloud)
    draw.ellipse((int(size * 0.59), int(size * 0.42), int(size * 0.87), int(size * 0.77)), fill=cloud)
    draw.rounded_rectangle(
        (int(size * 0.17), int(size * 0.52), int(size * 0.84), int(size * 0.78)),
        radius=max(2, int(size * 0.13)),
        fill=cloud,
    )

    rain = (46, 190, 181, 255)
    for x in (0.34, 0.50, 0.66):
        px = int(size * x)
        draw.rounded_rectangle(
            (px - max(1, size // 45), int(size * 0.80),
             px + max(1, size // 45), int(size * 0.91)),
            radius=max(1, size // 40),
            fill=rain,
        )
    return image

icons = [build_icon(s) for s in (16, 24, 32, 48, 64, 128, 256)]
icons[-1].save(
    OUTPUT,
    format="ICO",
    sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
)
print(f"Generated {OUTPUT}")
