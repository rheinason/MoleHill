"""Compose and convert manual screenshots to WebP.

    python compose.py single.png out.webp
    python compose.py panel.png view.png out.webp     # side by side, panel left, equal height

Needs Pillow (pip install pillow).
"""
import sys
from pathlib import Path

from PIL import Image

GAP = 16
QUALITY = 85


def main(args: list[str]) -> None:
    if len(args) not in (2, 3):
        sys.exit(__doc__)
    *sources, out = args
    images = [Image.open(p).convert("RGB") for p in sources]
    if len(images) == 2:
        panel, view = images
        height = max(panel.height, view.height)
        view = view.resize((round(view.width * height / view.height), height), Image.LANCZOS)
        if panel.height != height:
            canvas_panel = Image.new("RGB", (panel.width, height), panel.getpixel((0, panel.height - 1)))
            canvas_panel.paste(panel, (0, 0))
            panel = canvas_panel
        result = Image.new("RGB", (panel.width + GAP + view.width, height), (255, 255, 255))
        result.paste(panel, (0, 0))
        result.paste(view, (panel.width + GAP, 0))
    else:
        result = images[0]
    Path(out).parent.mkdir(parents=True, exist_ok=True)
    result.save(out, "WEBP", quality=QUALITY, method=6)
    print(f"{out} {result.width}x{result.height}")


if __name__ == "__main__":
    main(sys.argv[1:])
