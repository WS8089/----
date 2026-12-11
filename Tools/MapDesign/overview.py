"""Build a one-page contact sheet for the five level diagrams."""

import os

from PIL import Image, ImageDraw, ImageFont

from mapkit import COLORS, font

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Docs", "LevelPack")
OUT = os.path.join(SRC, "overview.png")


def main() -> None:
    names = [f"level-{i:02d}.png" for i in range(1, 6)]
    thumbs = []
    for name in names:
        image = Image.open(os.path.join(SRC, name)).convert("RGB")
        width = 560
        height = round(image.height * width / image.width)
        thumbs.append(image.resize((width, height), Image.LANCZOS))

    gap = 24
    cols, rows = 3, 2
    col_w = max(t.width for t in thumbs)
    row_h = max(t.height for t in thumbs)
    margin = 48
    header = 120
    width = margin * 2 + cols * col_w + (cols - 1) * gap
    height = margin * 2 + header + rows * row_h + (rows - 1) * gap
    canvas = Image.new("RGB", (width, height), COLORS["bg"])
    draw = ImageDraw.Draw(canvas)

    draw.text((margin, 40), "BEARPI TILT MAZE  \u00b7  CO-OP LEVEL PACK", font=font(34, True),
              fill=COLORS["ink"])
    draw.text((margin, 86), "one maze board + one ball board  \u00b7  five maps  \u00b7  "
                            "three new gadgets", font=font(17), fill=COLORS["muted"])

    for index, thumb in enumerate(thumbs):
        row, col = divmod(index, cols)
        x = margin + col * (col_w + gap)
        y = margin + header + row * (row_h + gap)
        canvas.paste(thumb, (x, y))

    canvas.save(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
