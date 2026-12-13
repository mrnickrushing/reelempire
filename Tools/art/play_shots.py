"""Google Play phone screenshots for Reel Empire: each App Store shot (docs/appstore/screens/iphone_N.jpg) under a
bright harbour-water banner with a scalloped foam edge, in the game's own type (Lilita One headline with a deep-sea
outline, Fredoka SemiBold line under it).

    python3 Tools/art/play_shots.py    -> docs/play/screens/phone_1..6.jpg
    play-publish images com.rushingtech.reel docs/play/screens
"""
import os
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
SHOTS_IN = os.path.join(REPO, "docs", "appstore", "screens")
SHOTS_OUT = os.path.join(REPO, "docs", "play", "screens")
LILITA = os.path.join(REPO, "Assets", "Resources", "Fonts", "LilitaOne-Regular.ttf")
FREDOKA = os.path.join(REPO, "Assets", "Resources", "Fonts", "Fredoka-SemiBold.ttf")

CATCH = [   # (App Store shot, headline, the line under it)
    (1, "BUILD A FISHING EMPIRE", "Boats, dock, hall and market, all at work in one bright harbour"),
    (3, "96 SPECIES TO CATCH", "Some only bite at night, in the rain, in a storm or in one season"),
    (6, "SIX WATERS TO OPEN", "From Stillwater Lake to the Arctic, each with its own fish"),
    (2, "UPGRADE EVERY BOAT", "Levels 10, 25, 50 and 100 double a berth"),
    (4, "SIGN ON A CREW", "Twelve hands, each with a boost. Put your best on duty"),
    (5, "A DERBY EVERY WEEKEND", "Land fish, hit the goals and climb the prize table"),
]

W, H, TOP = 1920, 1080, 210
SHALLOW, DEEP = (40, 182, 238), (14, 104, 178)
FOAM, NAVY, SUN = (255, 255, 255), (8, 44, 92), (255, 226, 92)


def font(path, text, size, room):
    while size > 20 and ImageFont.truetype(path, size).getlength(text) > room:
        size -= 2
    return ImageFont.truetype(path, size)


def water(page):
    d = ImageDraw.Draw(page)
    for y in range(TOP):
        t = y / TOP
        d.line([(0, y), (W, y)], fill=tuple(int(SHALLOW[i] * (1 - t) + DEEP[i] * t) for i in range(3)))
    for x in range(-30, W + 60, 60):   # sparkles on the water
        d.ellipse([x + 20, 18 + (x // 60 % 3) * 8, x + 26, 24 + (x // 60 % 3) * 8], fill=(150, 225, 255))
    r = 26                             # foam scallops hanging over the top of the shot
    for x in range(-r, W + r, int(r * 1.6)):
        d.ellipse([x - r, TOP - r, x + r, TOP + r // 2], fill=FOAM)
    d.rectangle([0, TOP - 10, W, TOP - 4], fill=FOAM)


def make(n, head, sub, index):
    shot = Image.open(os.path.join(SHOTS_IN, "iphone_%d.jpg" % n)).convert("RGB")
    h = round(shot.height * W / shot.width)
    shot = shot.resize((W, h), Image.LANCZOS)
    view = H - TOP
    page = Image.new("RGB", (W, H), DEEP)
    page.paste(shot.crop((0, (h - view) // 2, W, (h - view) // 2 + view)), (0, TOP))
    water(page)
    d = ImageDraw.Draw(page)
    f = font(LILITA, head, 96, W - 200)
    d.text((W // 2, 78), head, font=f, fill=FOAM, anchor="mm", stroke_width=7, stroke_fill=NAVY)
    s = font(FREDOKA, sub, 40, W - 220)
    d.text((W // 2, 150), sub, font=s, fill=SUN, anchor="mm", stroke_width=3, stroke_fill=NAVY)
    os.makedirs(SHOTS_OUT, exist_ok=True)
    out = os.path.join(SHOTS_OUT, "phone_%d.jpg" % index)
    page.save(out, quality=92)
    return out


if __name__ == "__main__":
    for i, row in enumerate(CATCH, 1):
        print(make(*row, i))
