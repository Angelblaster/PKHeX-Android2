"""앱 아이콘 세트(24x24 선 아이콘) → Theme/Icons.axaml. 모두 직접 그린 원본 도형이에요."""
import math, sys

def f(v): return ("%.2f" % v).rstrip("0").rstrip(".")
def P(*pts): return " ".join(f(x) + "," + f(y) for x, y in pts)
def rrect(x1, y1, x2, y2, r):
    return (f"M{P((x1 + r, y1))} H{f(x2 - r)} A{f(r)},{f(r)} 0 0 1 {P((x2, y1 + r))} V{f(y2 - r)} "
            f"A{f(r)},{f(r)} 0 0 1 {P((x2 - r, y2))} H{f(x1 + r)} A{f(r)},{f(r)} 0 0 1 {P((x1, y2 - r))} "
            f"V{f(y1 + r)} A{f(r)},{f(r)} 0 0 1 {P((x1 + r, y1))} Z")
def circle(cx, cy, r):
    return f"M{P((cx - r, cy))} A{f(r)},{f(r)} 0 1 0 {P((cx + r, cy))} A{f(r)},{f(r)} 0 1 0 {P((cx - r, cy))} Z"
def arc(cx, cy, r, a1, a2):
    x1, y1 = cx + r * math.cos(math.radians(a1)), cy + r * math.sin(math.radians(a1))
    x2, y2 = cx + r * math.cos(math.radians(a2)), cy + r * math.sin(math.radians(a2))
    large = 1 if abs(a2 - a1) > 180 else 0
    return f"M{P((x1, y1))} A{f(r)},{f(r)} 0 {large} 1 {P((x2, y2))}"
def star(cx, cy, R, r, n=5, rot=-90):
    pts = []
    for i in range(n * 2):
        ang = math.radians(rot + 180 / n * i)
        rad = R if i % 2 == 0 else r
        pts.append((cx + rad * math.cos(ang), cy + rad * math.sin(ang)))
    return "M" + " L".join(P(p) for p in pts) + " Z"
def sparkle(cx, cy, R, k=0.22):
    # 네 갈래 반짝임 (곡선)
    r = R * k
    return (f"M{P((cx, cy - R))} Q{P((cx + r, cy - r))} {P((cx + R, cy))} Q{P((cx + r, cy + r))} {P((cx, cy + R))} "
            f"Q{P((cx - r, cy + r))} {P((cx - R, cy))} Q{P((cx - r, cy - r))} {P((cx, cy - R))} Z")

icons = {
    "IconHome": "M3.5,11 L12,4 L20.5,11 M6,9.2 V19 A1,1 0 0 0 7,20 H17 A1,1 0 0 0 18,19 V9.2 M10,20 V14.5 H14 V20",
    "IconBox": " ".join([rrect(4, 4, 10.5, 10.5, 1.8), rrect(13.5, 4, 20, 10.5, 1.8), rrect(4, 13.5, 10.5, 20, 1.8), rrect(13.5, 13.5, 20, 20, 1.8)]),
    "IconEdit": "M4.5,19.5 L5.3,15.8 L15.4,5.7 A1.9,1.9 0 0 1 18.1,5.7 L18.3,5.9 A1.9,1.9 0 0 1 18.3,8.6 L8.2,18.7 Z M13.6,7.5 L16.5,10.4",
    "IconBag": rrect(4, 8.5, 20, 20, 2.5) + " M8.5,8.5 V7 A3.5,3.5 0 0 1 15.5,7 V8.5 M4,13 H20 M11,13 V15 H13 V13",
    "IconDex": "M6,4.5 H17.5 A1.5,1.5 0 0 1 19,6 V20 H7.5 A2,2 0 0 1 5.5,18 V5 A0.5,0.5 0 0 1 6,4.5 Z M5.5,18 A2,2 0 0 1 7.5,16 H19 M9.5,8.5 H15 M9.5,11.5 H13",
    "IconTrainer": rrect(3, 5, 21, 19, 2.5) + " " + circle(8.5, 10.5, 2.1) + " M5.6,16 A3,3 0 0 1 11.4,16 M14,10 H18 M14,13.5 H17",
    "IconGift": rrect(4.5, 10.5, 19.5, 20, 1.5) + " " + rrect(3, 7, 21, 10.5, 1.2) + " M12,7 V20 M12,7 C10.2,3.2 6.2,4.4 8.4,7 M12,7 C13.8,3.2 17.8,4.4 15.6,7",
    "IconSearch": circle(10.5, 10.5, 6) + " M15,15 L20,20",
    "IconSparkle": sparkle(10.5, 11, 7) + " " + sparkle(18.5, 17.5, 2.8) + " " + sparkle(18, 5.5, 2),
    "IconLive": " ".join([arc(12, 19, 3.2, 225, 315), arc(12, 19, 7.4, 225, 315), arc(12, 19, 11.6, 225, 315)]) + " " + circle(12, 19, 0.7),
    "IconSettings": "M4,7 H11 M15,7 H20 M4,17 H8 M12,17 H20 " + circle(13, 7, 2) + " " + circle(10, 17, 2),
    "IconSave": rrect(4, 4, 20, 20, 2.5) + " M8,4 V8.5 A0.5,0.5 0 0 0 8.5,9 H15 A0.5,0.5 0 0 0 15.5,8.5 V4 M7.5,20 V14.5 A0.5,0.5 0 0 1 8,14 H16 A0.5,0.5 0 0 1 16.5,14.5 V20",
    "IconOpen": "M3.5,17 V7 A2,2 0 0 1 5.5,5 H9.2 L11.2,7.5 H18.5 A2,2 0 0 1 20.5,9.5 V17 A2,2 0 0 1 18.5,19 H5.5 A2,2 0 0 1 3.5,17 Z M3.5,11 H20.5",
    "IconPlus": "M12,5 V19 M5,12 H19",
    "IconMinus": "M5,12 H19",
    "IconBack": "M14.5,5.5 L8,12 L14.5,18.5",
    "IconChevronRight": "M9.5,5.5 L16,12 L9.5,18.5",
    "IconChevronLeft": "M14.5,5.5 L8,12 L14.5,18.5",
    "IconChevronDown": "M6,9.5 L12,15.5 L18,9.5",
    "IconClose": "M6.5,6.5 L17.5,17.5 M17.5,6.5 L6.5,17.5",
    "IconMore": " ".join([circle(12, 5.5, 0.9), circle(12, 12, 0.9), circle(12, 18.5, 0.9)]),
    "IconCheck": "M5,12.5 L10,17.5 L19,7",
    "IconSwap": "M7.5,4 L4,7.5 L7.5,11 M4,7.5 H17 M16.5,13 L20,16.5 L16.5,20 M20,16.5 H7",
    "IconTrash": "M4.5,7 H19.5 M9.5,7 V5.5 A1,1 0 0 1 10.5,4.5 H13.5 A1,1 0 0 1 14.5,5.5 V7 M6.5,7 L7.4,19 A1,1 0 0 0 8.4,20 H15.6 A1,1 0 0 0 16.6,19 L17.5,7 M10.3,11 V16 M13.7,11 V16",
    "IconCopy": rrect(8.5, 8.5, 20, 20, 2) + " M15.5,8.5 V5.5 A1.5,1.5 0 0 0 14,4 H5.5 A1.5,1.5 0 0 0 4,5.5 V14 A1.5,1.5 0 0 0 5.5,15.5 H8.5",
    "IconUpload": "M12,15 V4.5 M7.5,9 L12,4.5 L16.5,9 M4.5,14.5 V18.5 A1.5,1.5 0 0 0 6,20 H18 A1.5,1.5 0 0 0 19.5,18.5 V14.5",
    "IconDownload": "M12,4.5 V15 M7.5,10.5 L12,15 L16.5,10.5 M4.5,14.5 V18.5 A1.5,1.5 0 0 0 6,20 H18 A1.5,1.5 0 0 0 19.5,18.5 V14.5",
    "IconStar": star(12, 12.5, 8.6, 3.9),
    "IconShield": "M12,3.5 L19,6.3 V11.5 C19,16 16,19.2 12,20.5 C8,19.2 5,16 5,11.5 V6.3 Z M8.8,12 L11.1,14.3 L15.4,9.8",
    "IconAlert": "M12,4.2 L20.8,19.5 H3.2 Z M12,10 V14.2 " + circle(12, 16.9, 0.55),
    "IconWand": "M4.5,19.5 L14.5,9.5 M13,8 L16,11 " + sparkle(18, 5.5, 2.6) + " " + sparkle(19.5, 14.5, 1.8) + " " + sparkle(9, 4.5, 1.8),
    "IconPaste": rrect(5, 5.5, 19, 20.5, 2) + " " + rrect(9, 3.5, 15, 7, 1) + " M8.5,12 H15.5 M8.5,15.5 H13",
    "IconRefresh": arc(12, 12, 7, -40, 270) + " M19.2,4.6 V9 H14.8",
    "IconMoon": "M19.5,14.6 A7.8,7.8 0 1 1 9.4,4.5 A6.2,6.2 0 0 0 19.5,14.6 Z",
    "IconSun": circle(12, 12, 3.6) + " M12,3 V5 M12,19 V21 M3,12 H5 M19,12 H21 M5.6,5.6 L7,7 M17,17 L18.4,18.4 M5.6,18.4 L7,17 M17,7 L18.4,5.6",
    "IconInfo": circle(12, 12, 8.5) + " M12,11 V16.5 " + circle(12, 7.9, 0.55),
    "IconFilter": "M4,6.5 H20 M7,12 H17 M10,17.5 H14",
    "IconDice": rrect(4, 4, 20, 20, 3.5) + " " + " ".join(circle(x, y, 0.8) for x, y in [(8.5, 8.5), (15.5, 8.5), (12, 12), (8.5, 15.5), (15.5, 15.5)]),
    "IconMale": circle(10, 14, 5.2) + " M13.8,10.2 L19.5,4.5 M14.6,4.5 H19.5 V9.4",
    "IconFemale": circle(12, 9, 5.2) + " M12,14.2 V21 M8.8,17.8 H15.2",
    "IconGenderless": circle(12, 12, 6) + " M8.5,12 H15.5",
    "IconSort": "M7,4.5 V19.5 M4,16.5 L7,19.5 L10,16.5 M13.5,6.5 H20 M13.5,12 H18.5 M13.5,17.5 H16.5",
    "IconPower": "M12,3.5 V11 " + arc(12, 12.5, 7.6, -48, 228),
    "IconUnplug": "M12,3.5 V11 " + arc(12, 12.5, 7.6, -48, 228) + " M4,4 L20,20",
    "IconLayers": "M12,4 L20.5,8.5 L12,13 L3.5,8.5 Z M3.5,12.5 L12,17 L20.5,12.5 M3.5,16.2 L12,20.7 L20.5,16.2",
    "IconParty": circle(8, 9, 2.6) + " " + circle(16, 9, 2.6) + " M3.5,18.5 A4.5,4.5 0 0 1 12.5,18.5 M11.5,18.5 A4.5,4.5 0 0 1 20.5,18.5",
    "IconRibbon": circle(12, 9, 5) + " M9,13.2 L7.5,21 L12,18.5 L16.5,21 L15,13.2",
    "IconHeart": "M12,19.5 C6,15.5 3.5,12.5 3.5,9.2 A4.2,4.2 0 0 1 12,7.2 A4.2,4.2 0 0 1 20.5,9.2 C20.5,12.5 18,15.5 12,19.5 Z",
    "IconBolt": "M13,3.5 L5.5,13.5 H11.5 L10.5,20.5 L18.5,10 H12.5 Z",
    "IconCalendar": rrect(4, 5.5, 20, 20, 2) + " M4,10 H20 M8.5,3.5 V7.5 M15.5,3.5 V7.5",
    "IconFile": "M6.5,3.5 H13.5 L18.5,8.5 V19 A1.5,1.5 0 0 1 17,20.5 H6.5 A1.5,1.5 0 0 1 5,19 V5 A1.5,1.5 0 0 1 6.5,3.5 Z M13.5,3.5 V8.5 H18.5",
    "IconEgg": "M12,3.5 C8,3.5 5.5,9.5 5.5,13.5 A6.5,6.5 0 0 0 18.5,13.5 C18.5,9.5 16,3.5 12,3.5 Z",
    "IconTarget": circle(12, 12, 8) + " " + circle(12, 12, 4) + " " + circle(12, 12, 0.6),
}

out = sys.argv[1]
with open(out, "w", encoding="utf-8") as fp:
    fp.write('<ResourceDictionary xmlns="https://github.com/avaloniaui"\n                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">\n')
    fp.write('  <!-- tools/art/make_icons.py 로 만든 24x24 선 아이콘 (원본 도형). 직접 고치지 말고 스크립트를 고쳐 주세요. -->\n')
    for k, v in icons.items():
        fp.write(f'  <StreamGeometry x:Key="{k}">{v}</StreamGeometry>\n')
    fp.write('</ResourceDictionary>\n')
print(len(icons), "icons ->", out)
