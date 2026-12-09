#!/usr/bin/env python3
"""Procedural textures for Sling Puck 3D — warm wood board top with printed
rink lines and centre logo (like the moopok board in Harry's photo), plus a
darker frame-wood texture. No external assets. Run: python3 generate_textures.py
Outputs: board_top.png (2048x1208), frame_wood.png (512x512) in this folder.
"""
import math, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

random.seed(7)
OUT = "/home/hatch/workspace/unity-games/SlingPuck3D/Assets/Textures"

def wood_base(w, h, base, streak_dark, streak_light, planks=6):
    img = Image.new("RGB", (w, h), base)
    px = img.load()
    # horizontal plank grain: slow sine bands + fine noise
    for y in range(h):
        plank = y // (h // planks)
        for x in range(w):
            n = random.randint(-8, 8)
            wave = int(10 * math.sin(x * 0.004 + plank * 2.1 + math.sin(y * 0.02) * 2))
            v = n + wave
            r, g, b = px[x, y]
            px[x, y] = (max(0, min(255, r + v)), max(0, min(255, g + v)),
                        max(0, min(255, b + v)))
    d = ImageDraw.Draw(img, "RGBA")
    # plank seams
    for i in range(1, planks):
        y = i * h // planks
        d.line([(0, y), (w, y)], fill=(120, 85, 45, 90), width=3)
    # long grain streaks
    for _ in range(90):
        y = random.randint(0, h - 1)
        x0 = random.randint(0, w // 2)
        length = random.randint(200, w - x0)
        col = streak_dark if random.random() < 0.6 else streak_light
        d.line([(x0, y), (x0 + length, y + random.randint(-3, 3))], fill=col + (70,), width=random.randint(1, 3))
    return img

def board_top():
    W, H = 2048, 1208
    img = wood_base(W, H, (232, 196, 138), (150, 105, 55), (245, 220, 175), planks=5)
    d = ImageDraw.Draw(img, "RGBA")
    black = (20, 18, 16, 255)
    red = (178, 34, 34, 255)
    # printed rink lines: two long lines across each half (like the photo)
    for frac in (0.16, 0.24, 0.76, 0.84):
        y = int(H * frac)
        d.line([(int(W * 0.03), y), (int(W * 0.97), y)], fill=black, width=10)
    # tick marks on the outer lines
    for frac in (0.16, 0.84):
        y = int(H * frac)
        for i in range(9):
            x = int(W * (0.08 + i * 0.105))
            d.line([(x, y - 16), (x, y + 16)], fill=black, width=6)
    # centre circle + logo (like the moopok print). Drawn on a separate
    # layer, then rotated 90 deg counter-clockwise: the Surface cube's top
    # face maps +U to world -X and +V to world -Z, and the v2 portrait
    # camera looks from the P1 end (-X) with screen-right = world -Z, so
    # unrotated text reads upside-down from that camera (as it did in v1
    # from the -Z camera). A counter-clockwise rotation puts the reading
    # direction along world -Z (screen right) and the glyph tops toward
    # world +X (screen up, the far end) — upright from the P1 camera.
    # (rotate(-90) was tried first and rendered 180 deg off; rotate(90)
    # is the correct direction — verified in the 1080x1920 screenshots.)
    logo = Image.new("RGBA", (720, 720), (0, 0, 0, 0))
    ld = ImageDraw.Draw(logo)
    cx = cy = 360
    R = 210
    ld.ellipse([cx - R, cy - R, cx + R, cy + R], outline=red, width=8)
    try:
        f_script = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf", 130)
        f_bold = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 56)
    except Exception as e:
        print("font load failed:", e)
        f_script = f_bold = ImageFont.load_default()
    ld.text((cx, cy - 78), "moopok", font=f_script, fill=red, anchor="mm")
    # black banner with SLING PUCK
    bw, bh = 460, 84
    ld.rounded_rectangle([cx - bw // 2, cy + 6, cx + bw // 2, cy + 6 + bh], radius=18, fill=(24, 22, 20, 255))
    ld.text((cx, cy + 6 + bh // 2), "SLING PUCK", font=f_bold, fill=(245, 240, 230), anchor="mm")
    logo = logo.rotate(90, resample=Image.BICUBIC)  # 90 deg counter-clockwise
    img.paste(logo, (W // 2 - 360, H // 2 - 360), logo)
    # small red triangle markers at centre of each half (aim markers)
    for fx in (0.25, 0.75):
        x = int(W * fx)
        d.polygon([(x, cy - 26), (x - 22, cy + 14), (x + 22, cy + 14)], fill=red)
    img = img.filter(ImageFilter.GaussianBlur(0.4))
    img.save(f"{OUT}/board_top.png")
    print("board_top.png", img.size)

def frame_wood():
    W = H = 512
    img = wood_base(W, H, (198, 148, 88), (130, 88, 40), (225, 185, 130), planks=3)
    img.save(f"{OUT}/frame_wood.png")
    print("frame_wood.png", img.size)

def vignette():
    # Subtle dark vignette overlay for the portrait frame (no post-processing
    # in the mobile URP setup): transparent centre, darkened edges/corners.
    W, H = 270, 480
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    for y in range(H):
        ny = (y / (H - 1) - 0.5) * 2
        for x in range(W):
            nx = (x / (W - 1) - 0.5) * 2
            dist = math.sqrt(nx * nx + ny * ny)  # 0 centre, ~1.41 corner
            t = max(0.0, min(1.0, (dist - 0.62) / 0.75))
            px[x, y] = (0, 0, 0, int(96 * t * t))
    img = img.resize((540, 960), Image.BICUBIC)
    img.save(f"{OUT}/vignette.png")
    print("vignette.png", img.size)

if __name__ == "__main__":
    import os
    os.makedirs(OUT, exist_ok=True)
    board_top()
    frame_wood()
    vignette()
