"""Génère Assets/TechnUSB-Windows.png (512 px) et Assets/TechnUSB-Windows.ico (16 → 256 px).

Charte TN v2 : tuile Bleu TN arrondie (rayon 22 %) + pictogramme « clé USB » blanc plein,
grand (≈ 78 % de la hauteur), contacts du connecteur découpés dans la couleur de la tuile.
"""
from pathlib import Path

from PIL import Image, ImageDraw

TILE = (15, 98, 254, 255)  # Bleu TN #0F62FE
WHITE = (255, 255, 255, 255)
SS = 8
HERE = Path(__file__).resolve().parent


def draw(size: int) -> Image.Image:
    s = size * SS
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    margin = round(s * (0.02 if size <= 48 else 0.0))
    d.rounded_rectangle([margin, margin, s - 1 - margin, s - 1 - margin], radius=s * 0.22, fill=TILE)

    total_h = s * 0.78
    top = (s - total_h) / 2
    # Connecteur (haut)
    cw, ch = s * 0.34, total_h * 0.30
    cx0 = (s - cw) / 2
    d.rounded_rectangle([cx0, top, cx0 + cw, top + ch + s * 0.04], radius=s * 0.035, fill=WHITE)
    # Contacts découpés dans la couleur de la tuile
    hw, hh = cw * 0.24, ch * 0.30
    hy = top + ch * 0.36
    for hx in (cx0 + cw * 0.17, cx0 + cw * 0.83 - hw):
        d.rounded_rectangle([hx, hy, hx + hw, hy + hh], radius=hw * 0.18, fill=TILE)
    # Corps de la clé
    bw = s * 0.54
    bx0 = (s - bw) / 2
    by0 = top + ch
    d.rounded_rectangle([bx0, by0, bx0 + bw, top + total_h], radius=bw * 0.24, fill=WHITE)
    return img.resize((size, size), Image.LANCZOS)


def main():
    draw(512).save(HERE / "TechnUSB-Windows.png")
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = [draw(n) for n in sizes]
    frames[-1].save(HERE / "TechnUSB-Windows.ico", sizes=[(n, n) for n in sizes], append_images=frames[:-1])
    frames[-1].save(HERE / "TechnUSB.ico", sizes=[(n, n) for n in sizes], append_images=frames[:-1])
    preview = Image.new("RGBA", (sum(sizes) + 10 * len(sizes), 256), (238, 241, 245, 255))
    x = 0
    for f in frames:
        preview.paste(f, (x, 0), f)
        x += f.width + 10
    return preview


if __name__ == "__main__":
    import sys

    p = main()
    if len(sys.argv) > 1:
        p.save(sys.argv[1])
