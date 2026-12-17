"""Contact sheets for Varco review.

python -I sheets.py <pylib> concepts <dir> <prefix> <out.png>
    <dir>/<prefix>_0..3.png side by side, labeled #1..#4
python -I sheets.py <pylib> parts <dir> <out.png> NAME1,NAME2,...
    grid of <dir>/<NAME>_a.png + _b.png pairs, 3 pairs per row, labeled A/B
"""
import sys, os
sys.path.insert(0, sys.argv[1])
from PIL import Image, ImageDraw, ImageFont


def font(size):
    for f in ("arial.ttf", "C:/Windows/Fonts/arial.ttf"):
        try:
            return ImageFont.truetype(f, size)
        except OSError:
            pass
    return ImageFont.load_default()


def concepts(d, prefix, out, T=512):
    ims = [Image.open(os.path.join(d, f"{prefix}_{i}.png")).convert("RGB") for i in range(4)]
    s = Image.new("RGB", (T * 4, T), "white"); dr = ImageDraw.Draw(s); f = font(40)
    for i, im in enumerate(ims):
        im.thumbnail((T, T)); s.paste(im, (i * T + (T - im.width) // 2, (T - im.height) // 2))
        dr.text((i * T + 10, 10), f"#{i + 1}", fill="red", font=f)
    s.save(out)


def parts(d, out, names, T=300, cols=3, gap=20, head=30):
    rows = (len(names) + cols - 1) // cols
    W = cols * 2 * T + (cols - 1) * gap; H = rows * (T + head) + (rows - 1) * 4
    s = Image.new("RGB", (W, H), "white"); dr = ImageDraw.Draw(s); f = font(20); fl = font(22)
    for i, n in enumerate(names):
        r, c = divmod(i, cols); x = c * (2 * T + gap); y = r * (T + head + 4)
        dr.text((x + 6, y + 4), n, fill="black", font=f)
        for j, ab in enumerate("ab"):
            p = os.path.join(d, f"{n}_{ab}.png")
            if not os.path.exists(p):
                continue
            im = Image.open(p).convert("RGB"); im.thumbnail((T, T))
            bx = x + j * T; s.paste(im, (bx + (T - im.width) // 2, y + head + (T - im.height) // 2))
            dr.text((bx + T - 24, y + head + 6), ab.upper(), fill="red", font=fl)
    s.save(out)


mode = sys.argv[2]
if mode == "concepts":
    concepts(sys.argv[3], sys.argv[4], sys.argv[5])
elif mode == "parts":
    parts(sys.argv[3], sys.argv[4], sys.argv[5].split(","))
print("ok")
