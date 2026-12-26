"""Bake the command deck: python deck.py /path/to/font-cache (Pillow, NumPy, SciPy)."""
import hashlib
import json
import math
import re
import struct
import sys
from pathlib import Path
from urllib.request import urlopen

import numpy as np
from PIL import Image, ImageColor, ImageDraw, ImageFilter, ImageFont
from scipy.ndimage import distance_transform_edt


ROOT = Path(__file__).resolve().parents[1] / "Assets/Skyrelay"
OUT = ROOT / "Resources"
INK, GOLD, LIGHT = "#10253e", "#ffce70", "#fff2ba"
ART = {}


def font(cache, name, path, sha, weight, size):
    base = f"https://raw.githubusercontent.com/google/fonts/main/ofl/{path}/"
    source = cache / (name + ".ttf")
    license_file = cache / (name + "-License.txt")
    if not source.exists():
        source.write_bytes(urlopen(base + ("NotoSansSC" if name == "SC" else name) + "%5Bwght%5D.ttf").read())
    if not license_file.exists():
        license_file.write_bytes(urlopen(base + "OFL.txt").read())
    if hashlib.sha256(source.read_bytes()).hexdigest() != sha:
        raise ValueError(f"Check upstream font and licence before updating {name}")
    face = ImageFont.truetype(source, size)
    face.set_variation_by_axes([weight])
    return face, license_file.read_text()


def letters(stream, cache):
    # A fixed grid leaves a five-texel distance ramp on all sides at native resolution.
    cell, em, scale = 56, 42, 4
    han, sc = font(cache, "SC", "notosanssc",
                   "a3041811a78c361b1de50f953c805e0244951c21c5bd412f7232ef0d899af0da", 575, em*scale)
    latin, nunito = font(cache, "Nunito", "nunito",
                         "bb55a5ca5c2042335b3991af27c4d0705d0ef41cac6164ac737fd8f2a1e85207", 810, round(em*scale*1.095))
    (OUT / "DeckLicences.txt").write_text("Noto Sans SC\n" + sc + "\nNunito\n" + nunito)
    strings = "".join(f.read_text() for f in (ROOT / "Scripts").glob("*.cs"))
    strings += "".join(m["title"] for m in json.loads((OUT / "Voyage.json").read_text())["maps"])
    chars = sorted(set(re.findall(r"[\u3000-\u9fff\uff00-\uffef]", strings) + list(" 0123456789.,:/-+·?AXShiftxs%−")))
    columns = 18
    rows = math.ceil(len(chars) / columns)
    pixels = Image.new("L", (columns*cell, rows*cell))
    stream.write(struct.pack("<HHHHH", len(chars), columns, rows, cell, em))
    for i, ch in enumerate(chars):
        face = han if ord(ch) > 255 else latin
        tile = Image.new("L", (cell*scale, cell*scale))
        x, y = cell*scale/2, cell*scale/2
        baseline = .38 if face is han else .397
        left, _, right, _ = face.getbbox(ch, anchor="ls")
        if ch != " ":
            ImageDraw.Draw(tile).text((x-(left+right)/2, y+baseline*em*scale), ch, 255, font=face, anchor="ls")
            mask = np.asarray(tile) > 127
            distance = distance_transform_edt(mask)-distance_transform_edt(~mask)
            tile = Image.fromarray(np.clip(128 + distance*25/scale, 0, 255).astype("uint8"))
            pixels.paste(tile.resize((cell, cell), Image.Resampling.BOX), (i % columns * cell, i // columns * cell))
        advance = face.getlength(ch)/(em*scale)
        stream.write(struct.pack("<Hf", ord(ch), .26 if ch == " " else advance))
    stream.write(pixels.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes())
    print(f"{len(chars)} glyphs, {pixels.size}")


def gradient(im, bbox, radius, top, bottom):
    x, y, r, b = bbox
    shape = Image.new("L", im.size)
    ImageDraw.Draw(shape).rounded_rectangle(bbox, radius, 255)
    ramp = Image.new("RGBA", (1, im.height))
    colors = [ImageColor.getcolor(c, "RGBA") for c in (top, bottom)]
    ramp.putdata([tuple(round(a+(z-a)*max(0, min(1, (j-y)/(b-y)))) for a, z in zip(*colors))
                  for j in range(im.height)])
    im.paste(ramp.resize(im.size), mask=shape)


def star(draw, x, y, r, color=LIGHT):
    draw.polygon([(x+math.cos(i*math.pi/4)*r*(.3 if i % 2 else 1),
                   y+math.sin(i*math.pi/4)*r*(.3 if i % 2 else 1)) for i in range(8)], color)


def plate(key, w, h, colors, edge=("#ffe49d", "#b47740"), radius=34, pin=False):
    im = Image.new("RGBA", (w, h))
    draw = ImageDraw.Draw(im)
    bottom = h - (24 if pin else 9)
    if pin:
        draw.polygon([(w/2-24, bottom-4), (w/2, h-3), (w/2+24, bottom-4)], INK)
        draw.polygon([(w/2-19, bottom-5), (w/2, h-8), (w/2+19, bottom-5)], edge[0])
    for margin, pair in [(3, ("#0d233b", "#071b32")), (6, edge), (10, colors)]:
        gradient(im, (margin, margin, w-margin, bottom-margin+3), radius-margin, *pair)
    draw.rounded_rectangle((11, 11, w-11, bottom-8), radius-11, outline="#ffffff42", width=2)
    ART[key] = im
    return draw


def instruments():
    ocean = ("#244566", "#112a46")
    steel = ("#92bdd1", "#355878")
    teal = ("#17a997", "#08626b")
    for key, colors, edge in (("button", ocean, steel), ("hover", ("#427ba0", "#254c74"), (LIGHT, GOLD)),
                              ("active", teal, ("#adffef", "#37beba")), ("mission", ("#355a74", "#183653"), steel),
                              ("special", ("#217975", "#10465a"), (LIGHT, "#cd9759"))):
        plate(key, 300, 128, colors, edge, 40)
    for key, wh in (("quiet", (300,128)), ("orderStrip", (980,100))):
        w,h=wh
        im = Image.new("RGBA",wh)
        gradient(im,(4,8,w-4,h-10),29,"#173b52ec","#10293ce3")
        ImageDraw.Draw(im).rounded_rectangle((4,8,w-4,h-10),29,outline="#b5ded68c",width=2)
        ART[key]=im
    plate("title", 720, 128, ocean, radius=58)
    d = ImageDraw.Draw(ART["title"])
    d.line((302, 34, 302, 88), "#b69768", width=2)
    star(d, 302, 61, 8)
    star(d, 665, 61, 10, GOLD)
    d.line((644, 61, 687, 61), GOLD, 2)
    d = plate("score", 674, 120, ocean, steel, 58)
    for x, sign, tint in ((215, -1, "#70d4ff"), (459, 1, "#ff967d")):
        d.line((x, 30, x, 80), "#698396", 2)
        star(d, x, 55, 6)
        x += sign*145
        d.polygon([(x-25, 78), (x-21, 46), (x-25, 43), (x-25, 30), (x-14, 30),
                   (x-14, 39), (x-6, 39), (x-6, 30), (x+6, 30), (x+6, 39), (x+14, 39),
                   (x+14, 30), (x+25, 30), (x+25, 43), (x+21, 46), (x+25, 78)], tint)
        d.rounded_rectangle((x-7, 57, x+7, 84), 6, INK)
        d.rectangle((x-24, 47, x+24, 50), INK)
    plate("objective", 860, 94, ("#244262", "#142941"), ("#f8d290", "#815c42"), 41)
    d = plate("order", 1200, 126, ("#fff6db", "#f2dfbc"), radius=53)
    for sign in (-1, 1):
        d.line((1147, 60, 1129, 60+sign*15, 1102, 60+sign*15), "#bc8b51", 3)
    star(d, 1147, 60, 10, "#b57a3a")
    for key, palette in (("action", teal), ("alert", ("#d5553d", "#983538")),
                         ("navy", ocean), ("objectivePin", ("#965e22", "#644021"))):
        plate(key, 320, 102, palette, radius=44)
    for i, palette in enumerate((("#fffbec", "#dfd5b9"), ("#268fe2", "#154aa2"),
                                 ("#ee6147", "#b02b36"), ("#e58c23", "#a94b15"), ("#18a788", "#06655e"))):
        key = f"pin{i}"
        d = plate(key, 182, 152, palette, steel if i == 0 else ("#fff4ce", "#ca8a4b"), 54, True)
        if i == 1:
            for x in (27, 95):
                d.rounded_rectangle((x, 95, x+60, 113), 8, "#0a2b56")
        plate(f"wing{i}", 128, 88, palette, steel, 41)
    for key, palette in (("charge", ("#fffdcd", "#ffb627")), ("progress", ("#bafff8", "#2fe1ce"))):
        im = Image.new("RGBA", (128, 24))
        gradient(im, (0, 0, 127, 23), 11, *palette)
        ART[key] = im
    im = Image.new("RGBA", (192, 192))
    d = ImageDraw.Draw(im)
    for r, c in ((92, INK), (87, GOLD), (80, "#ac6b37"), (76, "#0d3b56"), (65, "#237687")):
        d.ellipse((96-r, 96-r, 96+r, 96+r), c)
    for i in range(16):
        a = i*math.pi/8
        d.line([(96+math.cos(a)*r, 96+math.sin(a)*r) for r in (60 if i%2 else 53, 72)], LIGHT, 3)
    for i in range(8):
        angle = i*math.pi/4
        tip = 43 if i%2 else 84
        def pt(x, y):
            return 96+x*math.cos(angle)-y*math.sin(angle), 96+x*math.sin(angle)+y*math.cos(angle)
        d.polygon([pt(0, 0), pt(15, -14), pt(tip, 0)], LIGHT)
        d.polygon([pt(0, 0), pt(15, 14), pt(tip, 0)], "#db9345")
    d.ellipse((82, 82, 110, 110), "#26d5ca", INK, 5)
    ART["compass"] = im


def symbols():
    for key, colors in (("seal",("#224b60","#112c44")),("sealLit",("#206961","#154558"))):
        plate(key,220,144,colors,("#c3d3c7","#61869b"),30)
    # Nine enamel seals. The white silhouettes stay distinct without colour.
    for i in range(9):
        im=Image.new("RGBA",(94,94))
        d=ImageDraw.Draw(im)
        bright="#f6efd9"
        tone=["#72daba","#8ed1ed","#eab976","#faa582","#a2cefc","#deb2e8","#87e5dd","#9cc7ff","#ffdc92"][i]
        d.ellipse((2,2,92,92),fill="#0d2a42",outline=tone,width=4)
        if i==0:
            d.line((29,22,29,72),bright,7)
            d.polygon([(30,24),(72,24),(62,38),(72,52),(30,52)],tone)
        elif i==1:
            for x in (24,47):
                d.line([(x,24),(x+21,47),(x,70)],bright if x==24 else tone,10)
        elif i==2:
            d.polygon([(22,27),(47,18),(72,27),(68,56),(47,77),(26,56)],tone)
            d.line((47,27,47,65),INK,6)
        elif i==3:
            d.polygon([(20,58),(29,31),(37,45),(49,14),(72,52),(66,70),(44,76),(27,69)],tone)
            d.polygon([(33,63),(48,41),(60,63),(49,76)],bright)
        elif i==4:
            for a in range(0,360,60):
                x,y=math.cos(math.radians(a)),math.sin(math.radians(a))
                d.line((47,47,47+x*31,47+y*31),tone,6)
                d.ellipse((42+x*24,42+y*24,52+x*24,52+y*24),bright)
        elif i==5:
            d.polygon([(49,17),(27,51),(44,51),(37,79),(70,39),(51,39),(63,17)],tone)
        elif i==6:
            star(d,47,47,33,tone)
            d.ellipse((39,39,55,55),bright)
            star(d,68,25,9,bright)
        elif i==7:
            d.arc((18,33,76,82),180,360,tone,10)
            for x in (23,71):d.line((x,29,x,66),bright,6)
            d.line((18,68,76,68),tone,5)
        else:
            for x in (25,47,69):
                d.line((x,67,x,40),bright,6)
                d.polygon([(x-11,43),(x,21 if x==47 else 29),(x+11,43)],tone)
        ART["seal"+str(i)]=im

    for key in ("map", "return", "pause", "resume", "reset", "next", "group", "target", "difficulty", "rules", "music", "gather", "near"):
        im = Image.new("RGBA", (96, 96))
        d = ImageDraw.Draw(im)
        if key == "map":
            for x, dy in ((9, -10), (36, 10), (63, -10)):
                y = 21-dy/2
                d.polygon([(x, y), (x+22, y+dy), (x+22, y+52+dy), (x, y+52)], LIGHT if x != 36 else GOLD)
        if key == "near":
            for y,way in ((14,1),(82,-1)):
                d.polygon([(18,y),(48,y+way*17),(78,y),(78,y+way*15),(48,y+way*32),(18,y+way*15)],LIGHT)
        if key == "gather":
            for from_x in (14,48,82):
                d.line([(from_x,79),(from_x,57),(48,24)],LIGHT,9)
            d.polygon([(48,6),(25,34),(71,34)],GOLD)
        if key == "music":
            d.polygon([(26, 22), (78, 10), (78, 28), (26, 40)], GOLD)
            for x,y in [(26,68),(68,58)]:
                d.rectangle((x, 25, x+10, y), LIGHT)
                d.ellipse((x-19, y-10, x+10, y+12), LIGHT)
        if key == "pause":
            for x in (23, 56):
                d.rounded_rectangle((x, 17, x+16, 79), 5, LIGHT)
        if key in ("next", "resume", "return"):
            for x in ([14, 49] if key == "next" else [29]):
                d.polygon([(x, 16), (x+38, 48), (x, 80)], LIGHT)
            if key == "return":
                im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if key == "reset":
            d.arc((13, 13, 83, 83), -70, 210, LIGHT, 12)
            d.polygon([(4, 9), (5, 45), (40, 39)], LIGHT)
        if key in ("group", "rules"):
            for y in (60, 43, 26):
                d.polygon([(5, y), (48, y-20), (91, y), (48, y+20)], GOLD if y == 26 else LIGHT, INK, 3)
        if key == "target":
            d.ellipse((13, 13, 83, 83), outline=LIGHT, width=9)
            star(d, 48, 48, 24)
        if key == "difficulty":
            for y in (12, 39):
                d.polygon([(12, y+19), (48, y), (84, y+19), (84, y+35), (48, y+16), (12, y+35)], LIGHT)
        ART[key] = im


def pack(stream):
    atlas = Image.new("RGBA", (2048, 1024))
    x = y = row = 0
    stream.write(struct.pack("<H", len(ART)))
    for name, im in sorted(ART.items(), key=lambda item: -item[1].height):
        if x+im.width+12 > atlas.width:
            y += row
            row = x = 0
        assert y+im.height+12 <= atlas.height, name
        shadow = Image.new("RGBA", im.size, (5, 20, 40))
        shadow.putalpha(im.getchannel("A").filter(ImageFilter.GaussianBlur(3)).point(lambda a: a*.65))
        atlas.alpha_composite(shadow, (x+6, y+10))
        atlas.alpha_composite(im, (x+6, y+6))
        stream.write(bytes([len(name)]) + name.encode())
        stream.write(struct.pack("<4f", (x+6)/atlas.width, 1-(y+6+im.height)/atlas.height,
                                 im.width/atlas.width, im.height/atlas.height))
        row = max(row, im.height+12)
        x += im.width+12
    atlas.save(OUT / "DeckArt.png")


if __name__ == "__main__":
    instruments()
    symbols()
    with (OUT / "Deck.bytes").open("wb") as output:
        letters(output, Path(sys.argv[1]))
        pack(output)
