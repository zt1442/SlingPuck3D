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
    # horizontal plank grain: slow sine bands + fine noise, with a
    # per-plank tint so the planks read as separate boards (varnish depth).
    plank_tint = [random.randint(-14, 14) for _ in range(planks)]
    for y in range(h):
        plank = min(y // (h // planks), planks - 1)
        for x in range(w):
            n = random.randint(-8, 8)
            wave = int(10 * math.sin(x * 0.004 + plank * 2.1 + math.sin(y * 0.02) * 2))
            v = n + wave + plank_tint[plank]
            r, g, b = px[x, y]
            px[x, y] = (max(0, min(255, r + v)), max(0, min(255, g + v)),
                        max(0, min(255, b + v)))
    d = ImageDraw.Draw(img, "RGBA")
    # plank seams
    for i in range(1, planks):
        y = i * h // planks
        d.line([(0, y), (w, y)], fill=(120, 85, 45, 110), width=3)
    # long grain streaks
    for _ in range(150):
        y = random.randint(0, h - 1)
        x0 = random.randint(0, w // 2)
        length = random.randint(200, w - x0)
        col = streak_dark if random.random() < 0.6 else streak_light
        d.line([(x0, y), (x0 + length, y + random.randint(-3, 3))], fill=col + (80,), width=random.randint(1, 3))
    return img

def board_top():
    W, H = 2048, 1208
    # Richer, deeper wood than the v2 pale base (232,196,138): the board
    # read washed out under the warm light. Matte varnish depth comes from
    # grain contrast, not gloss (material smoothness stays 0.3).
    img = wood_base(W, H, (216, 172, 112), (135, 90, 45), (240, 205, 155), planks=5)
    d = ImageDraw.Draw(img, "RGBA")
    black = (20, 18, 16, 255)
    red = (178, 34, 34, 255)
    # printed rink lines: two long lines across each half (like the photo)
    for frac in (0.16, 0.24, 0.76, 0.84):
        y = int(H * frac)
        d.line([(int(W * 0.03), y), (int(W * 0.97), y)], fill=black, width=12)
    # tick marks on the outer lines
    for frac in (0.16, 0.84):
        y = int(H * frac)
        for i in range(9):
            x = int(W * (0.08 + i * 0.105))
            d.line([(x, y - 16), (x, y + 16)], fill=black, width=6)
    # centre logo (like the moopok print). Drawn on a separate layer, then
    # rotated 90 deg counter-clockwise: the Surface cube's top face maps +U
    # to world -X and +V to world -Z, and the v2 portrait camera looks from
    # the P1 end (-X) with screen-right = world -Z, so unrotated text reads
    # upside-down from that camera (as it did in v1 from the -Z camera). A
    # counter-clockwise rotation puts the reading direction along world -Z
    # (screen right) and the glyph tops toward world +X (screen up, the far
    # end) — upright from the P1 camera. (rotate(-90) was tried first and
    # rendered 180 deg off; rotate(90) is the correct direction — verified
    # in the 1080x1920 screenshots.)
    #
    # PRODUCTION POLISH (2026-12-09): the logo used to be pasted at the
    # texture centre (W/2, H/2), and the 3D centre divider crosses world
    # X=0 = texture centre, so it bisected "moopok" (read "oopok") and cut
    # the red circle. The full logo now lives wholly in the P1 half
    # (world -X = texture u > 0.5, centre u=1536, x=-1.8), clear of the
    # divider by 0.44 world units, and a smaller circle+wordmark sits in
    # the P2 half (centre u=512, x=+1.8) so both halves stay branded.
    # Both layers get the same 90 deg CCW rotation, so both read upright
    # from the P1 camera.
    try:
        f_script = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf", 130)
        f_bold = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 56)
        f_small = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf", 58)
    except Exception as e:
        print("font load failed:", e)
        f_script = f_bold = f_small = ImageFont.load_default()
    logo = Image.new("RGBA", (720, 720), (0, 0, 0, 0))
    ld = ImageDraw.Draw(logo)
    cx = cy = 360
    R = 210
    ld.ellipse([cx - R, cy - R, cx + R, cy + R], outline=red, width=8)
    ld.text((cx, cy - 78), "moopok", font=f_script, fill=red, anchor="mm")
    # black banner with SLING PUCK
    bw, bh = 460, 84
    ld.rounded_rectangle([cx - bw // 2, cy + 6, cx + bw // 2, cy + 6 + bh], radius=18, fill=(24, 22, 20, 255))
    ld.text((cx, cy + 6 + bh // 2), "SLING PUCK", font=f_bold, fill=(245, 240, 230), anchor="mm")
    logo = logo.rotate(90, resample=Image.BICUBIC)  # 90 deg counter-clockwise
    img.paste(logo, (1536 - 360, H // 2 - 360), logo)
    # small mark for the P2 half: circle + wordmark, no banner.
    small = Image.new("RGBA", (396, 396), (0, 0, 0, 0))
    sd = ImageDraw.Draw(small)
    sc = 198
    sd.ellipse([sc - 132, sc - 132, sc + 132, sc + 132], outline=red, width=6)
    sd.text((sc, sc), "moopok", font=f_small, fill=red, anchor="mm")
    small = small.rotate(90, resample=Image.BICUBIC)
    img.paste(small, (512 - 198, H // 2 - 198), small)
    # small red triangle markers at centre of each half (aim markers)
    for fx in (0.25, 0.75):
        x = int(W * fx)
        d.polygon([(x, cy - 26), (x - 22, cy + 14), (x + 22, cy + 14)], fill=red)
    img = img.filter(ImageFilter.GaussianBlur(0.4))
    img.save(f"{OUT}/board_top.png")
    print("board_top.png", img.size)

def frame_wood():
    W = H = 512
    # Deeper than the v2 base (198,148,88): the frame read flat and pale.
    img = wood_base(W, H, (176, 124, 70), (118, 78, 36), (215, 172, 118), planks=3)
    img.save(f"{OUT}/frame_wood.png")
    print("frame_wood.png", img.size)

def puck_top():
    # Radial top-face textures for the puck materials: a flat disc reads
    # featureless, so the top face gets a lighter rim ring (black puck) or
    # a darker warm rim ring (white puck) for at-a-glance edge definition.
    # Radial design is rotation-safe: the cylinder cap UVs map the cap to
    # a circle inscribed in UV space, and the side samples the texture's
    # middle band (the rim colour — a light edge on the black puck's side
    # is exactly the bevel highlight wanted).
    # Black puck: dark centre, light rim ring, dark outer edge.
    S = 512
    img = Image.new("RGB", (S, S), (30, 30, 33))
    px = img.load()
    for y in range(S):
        for x in range(S):
            r = math.sqrt((x - S / 2) ** 2 + (y - S / 2) ** 2) / (S / 2)
            if r > 1: continue
            if 0.42 <= r <= 0.47:
                v = (150, 150, 158)
            elif r < 0.40:
                t = r / 0.40
                v = tuple(int(30 + (55 - 30) * t) for _ in range(3))
                v = (v[0], v[0], v[0] + 3)
            elif r < 0.50:
                v = (40, 40, 44)
            else:
                v = (30, 30, 33)
            px[x, y] = v
    # soft top-left highlight arc (light catching the bevel)
    d = ImageDraw.Draw(img, "RGBA")
    d.arc([S * 0.06, S * 0.06, S * 0.94, S * 0.94], start=150, end=330, fill=(200, 200, 210, 90), width=10)
    img.save(f"{OUT}/puck_top_black.png")
    # White puck: warm white centre, darker warm rim ring, pale edge.
    img = Image.new("RGB", (S, S), (242, 238, 230))
    px = img.load()
    for y in range(S):
        for x in range(S):
            r = math.sqrt((x - S / 2) ** 2 + (y - S / 2) ** 2) / (S / 2)
            if r > 1: continue
            if 0.42 <= r <= 0.47:
                v = (150, 142, 128)
            elif r < 0.40:
                t = r / 0.40
                v = (int(242 - 27 * t), int(238 - 28 * t), int(230 - 30 * t))
            elif r < 0.50:
                v = (200, 195, 185)
            else:
                v = (242, 238, 230)
            px[x, y] = v
    d = ImageDraw.Draw(img, "RGBA")
    d.arc([S * 0.06, S * 0.06, S * 0.94, S * 0.94], start=150, end=330, fill=(255, 255, 255, 110), width=10)
    img.save(f"{OUT}/puck_top_white.png")
    print("puck_top_black.png / puck_top_white.png", (S, S))

def ui_sprites():
    # button_rounded.png: plain white rounded rect (128x128, radius 26) for
    # 9-sliced buttons. Depth comes from a dark shadow sibling behind the
    # button (SceneBuilder.MakeButton), not from the sprite, so the sprite
    # stays uniformly white and tints cleanly to ButtonDark / Gold.
    S = 128
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([2, 2, S - 3, S - 3], radius=26, fill=(255, 255, 255, 255))
    img.save(f"{OUT}/button_rounded.png")
    # circle.png: plain white disc for the circular pause button.
    S = 256
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse([3, 3, S - 4, S - 4], fill=(255, 255, 255, 255))
    img.save(f"{OUT}/circle.png")
    # Menu puck motif: shaded discs echoing the 3D pucks (radial gradient
    # + rim ring + top-left highlight), used as decoration on the menu.
    for name, centre, mid, edge, rim in (
        ("puck_black", (74, 74, 78), (40, 40, 44), (16, 16, 18), (150, 150, 158)),
        ("puck_white", (250, 248, 242), (228, 224, 214), (200, 194, 182), (150, 142, 128)),
    ):
        S = 256
        img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        px = img.load()
        for y in range(S):
            for x in range(S):
                r = math.sqrt((x - S / 2) ** 2 + (y - S / 2) ** 2) / (S / 2)
                if r > 0.98: continue
                if 0.86 <= r <= 0.94:
                    v = rim
                elif r < 0.86:
                    t = r / 0.86
                    v = tuple(int(centre[i] + (edge[i] - centre[i]) * t) for i in range(3))
                else:
                    v = edge
                px[x, y] = v + (255,)
        d = ImageDraw.Draw(img, "RGBA")
        d.ellipse([S * 0.20, S * 0.12, S * 0.46, S * 0.30], fill=(255, 255, 255, 20))
        img.save(f"{OUT}/{name}.png")
    print("button_rounded.png, circle.png, puck_black.png, puck_white.png")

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
    puck_top()
    ui_sprites()
    vignette()
