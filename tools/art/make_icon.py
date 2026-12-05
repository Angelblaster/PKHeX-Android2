"""PKHeX Mobile 2 앱 아이콘 (원본 그래픽: 육각형 + 반짝임). 사용법: python3 make_icon.py <출력.png> [크기]"""
import math, sys
from PIL import Image, ImageDraw, ImageFilter

out = sys.argv[1] if len(sys.argv) > 1 else "Icon.png"
S = int(sys.argv[2]) if len(sys.argv) > 2 else 512
SS = 4  # 슈퍼샘플링
W = S * SS

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))

# 배경: 대각선 그라데이션 (딥 틸 → 인디고)
bg = Image.new("RGB", (W, W))
top, bottom = (14, 116, 110), (40, 48, 120)
px = bg.load()
for y in range(W):
    for x in range(0, W, 1):
        t = (x * 0.35 + y * 0.65) / W
        px[x, y] = lerp(top, bottom, min(1, max(0, t)))
mask = Image.new("L", (W, W), 0)
ImageDraw.Draw(mask).rounded_rectangle([0, 0, W - 1, W - 1], radius=int(W * 0.23), fill=255)
img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
img.paste(bg, (0, 0), mask)

d = ImageDraw.Draw(img)
cx, cy, r = W * 0.5, W * 0.53, W * 0.30

def hexagon(cx, cy, r, rot=90):
    return [(cx + r * math.cos(math.radians(rot + 60 * i)), cy + r * math.sin(math.radians(rot + 60 * i))) for i in range(6)]

# 은은한 그림자
shadow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
ImageDraw.Draw(shadow).polygon(hexagon(cx, cy + W * 0.025, r), fill=(0, 0, 0, 90))
img = Image.alpha_composite(img, shadow.filter(ImageFilter.GaussianBlur(W * 0.02)))
d = ImageDraw.Draw(img)

# 흰 육각형 판 + 안쪽 육각형 테두리
d.polygon(hexagon(cx, cy, r), fill=(246, 250, 249, 255))
inner = hexagon(cx, cy, r * 0.70)
d.polygon(inner, outline=(20, 140, 130, 255), width=int(W * 0.035))

# 가운데 반짝임 (네 갈래 별, 코랄)
def sparkle(cx, cy, R, rr, color):
    pts = []
    for i in range(8):
        ang = math.radians(-90 + 45 * i)
        rad = R if i % 2 == 0 else rr
        pts.append((cx + rad * math.cos(ang), cy + rad * math.sin(ang)))
    d.polygon(pts, fill=color)

sparkle(cx, cy, r * 0.42, r * 0.11, (242, 96, 96, 255))
sparkle(cx + r * 0.95, cy - r * 1.05, r * 0.20, r * 0.055, (255, 214, 102, 255))

img = img.resize((S, S), Image.LANCZOS)
img.save(out)
print("saved", out)
