"""Rebuild the original seamless sky mattes with Python, NumPy and OpenCV."""
from math import cos, pi, sin, tau
from pathlib import Path
from random import Random

import cv2
import numpy as np


OUT = Path(__file__).resolve().parents[1] / 'models'
rng = Random(413)
rand = rng.uniform
W, H, PAD = 4096, 512, 360


def write(name, rgba):
    path = OUT / (name + '.webp')
    if not cv2.imwrite(str(path), cv2.cvtColor(rgba, cv2.COLOR_RGBA2BGRA),
                       [cv2.IMWRITE_WEBP_QUALITY, 101]):
        raise OSError(f'Cannot write {path}')


# R: atmospheric value, G: lit windows, B: whitewater. Wrap before filtering.
def shape(value, points):
    color = value if isinstance(value, tuple) else (int(value), 0, 0)
    pts = np.array(points)
    for shift in (0, -W, W):
        if -PAD <= pts[0, 0] + shift < W + PAD:
            cv2.fillPoly(canvas, [np.rint((pts + [PAD + shift, 0]) * 2).astype('int32')], (*color, 255))


def rect(c, x, y, w, h):
    shape(c, [(x, y), (x+w, y), (x+w, y+h), (x, y+h)])


def save_range(name):
    img = cv2.resize(canvas[:, PAD*2:-PAD*2], (W, H), interpolation=cv2.INTER_AREA)
    write(name, img)
    canvas.fill(0)


def peaks():
    for layer in range(3):
        for x in range(0, W, 62):
            x += rand(-31, 31)
            y = 145 + layer*40 + rand(-43, 46) + 33*cos(x*tau/1024+pi)
            w = rand(64, 138)
            val = 115 - layer*38
            # A broken snow line above three planes of folded rock.
            p = [(x, y)]
            for i in range(1, 13):
                p.append((x-w*i/12+rand(-6, 6), y+w*i/11+rand(-9, 9)))
            q = [(2*x-a+rand(-4, 4), b+rand(-6, 6)) for a, b in p]
            shape(val, p + [(x-w, H), (x+w, H)] + q[::-1])
            shape(val+43, p[:9]+[(x-14, y+45), (x-20, y+74), (x+4, y+21)])
            shape(val+19, [q[2], q[8], (x+39, y+92)])
            if layer != 2:
                shape(213, p[:4]+[(x-9, y+19), (x-13, y+38), (x, y+16),
                                  (x+9, y+26), (x+8, y+14)] + q[3::-1])
                shape(255, p[:4]+[(x-7, y+14), (x-12, y+30), (x, y+11)])
    save_range('summits')


def crag(x, y, w, value):
    shape(value, [(x-w, y+11), (x-w*.65, y), (x+w*.72, y), (x+w, y+9),
                  (x+w*1.4, H), (x-1.3*w, H)])
    for i in range(11):
        a = x+w*(i/5-1)
        b = y+rand(-6, 10)+abs(i-5)**2*.48
        v = value+rand(-17, 24)
        shape(v, [(a, b), (a+w*.12, b-6), (a+w*.25, b), (a, b+rand(68, 175))])
        shape(v+24, [(a, b), (a+w*.12, b-6), (a-3, b+49)])
        if i%3:
            h = rand(6, 24)
            shape(value-9, [(a-3, b+3), (a, b-h), (a+4, b+4)])


def falls(x, y):
    for a, w in [(0, 8), (10, 2), (15, 3)]:
        shape((133, 0, 225), [(x+a, y), (x+a+w, y), (x+a+w+2, y+75),
                              (x+a+w+6, y+161), (x+a-2, y+123)])


def tower(x, y, h):
    w = h*.104
    rect(73, x-w, y-h*.7, w*2, h*.74)
    rect(139, x-w, y-h*.7, w*.57, h*.72)
    rect(57, x-w*1.24, y-h*.67, 2.48*w, 3)
    shape(46, [(x-1.53*w, y-h*.7), (x, y-h), (x+1.53*w, y-h*.7)])
    rect(58, x-.6, y-1.11*h, 1.2, h*.19)
    for k in range(3):
        rect((176, 250, 0), x+.18*w, y-h*(.61-k*.16), w*.36, w*.56)


def bridge(x, y, n, w):
    for i in range(n):
        a = x+w*i
        arch = [(a+w*(.5+.415*cos(j*pi/12)), y+40-32*sin(j*pi/12)) for j in range(13)]
        shape(79, [(a, y), (a+w, y), (a+w, y+124), (a+w*.92, y+110),
                   *arch, (a+w*.08, y+110), (a, y+124)])
        rect(131, a, y, 2, 95)
        for k in range(4):
            rect(63, a+k*w/4, y-5, 1.4, 5)
    rect(163, x, y-1, n*w, 2)
    rect(47, x, y-5, n*w, 1.2)


def tramway(x, y):
    for j in range(36):
        a = x+7*j
        b = y+21*sin(j*pi/36)
        shape(48, [(a, b), (a+7, y+21*sin((j+1)*pi/36)), (a+7, b+1.6), (a, b+1.6)])
        if j in (6, 13, 26, 34):
            rect(41, a, b, 1, 7)
            rect(37, a-5, b+6, 11, 9)
            rect((143, 255, 0), a-3, b+8, 7, 3)


def grove(x, y, h):
    shape(41, [(x-11, y+4), (x-3, y-h*.44), (x-27, y-h*.74), (x+1, y-h*.54),
               (x+7, y-h), (x+10, y-h*.48), (x+39, y-h*.7), (x+6, y-h*.36), (x+12, y+4)])
    for dx, dy, r in [(-.3, .72, .29), (.36, .68, .26), (.17, .92, .28), (-.14, .96, .33)]:
        for i in range(14):
            a, b = (x+h*(dx+rand(-r, r)), y-h*(dy+i*.012))
            s = h*rand(.1, .2)
            shape(39+i*6, [(a+s*cos(f), b+s*.72*sin(f)) for f in np.arange(0, tau, tau/8)])


def landmarks():
    # Four sectors: the port's aqueduct, forest canopy, foundry and star gate.
    for x in range(0, W, 49):
        crag(x, 311+rand(-39, 37), rand(27, 66), 85)
    for x in (154, 912, 1136, 1925, 2162, 2982, 3192, 3988):
        west = x%1024 < 512
        if west:
            crag(x-74, 204, 32, 64)
            crag(x-38, 257, 26, 81)
        elif x < 1024:
            bridge(x-224, 214, 7, 32)
            crag(x-226, 210, 25, 94)
        elif x < 2048:
            grove(x-114, 241, 44)
            crag(x-110, 243, 32, 79)
        elif x < 3072:
            tramway(x-235, 181)
            crag(x-232, 178, 18, 51)
        else:
            bridge(x-126, 234, 3, 42)
            crag(x-123, 231, 21, 72)
        crag(x, 169, 45, 44)
        crag(x+31, 208, 32, 60)
        if x < 1024:
            for a, h in ([(-17, 34), (6, 77), (24, 45)] if west else [(3, 36)]):
                tower(x+a, 172, h)
            if not west:
                tower(x-226, 216, 31)
        elif x < 2048:
            grove(x, 170, 83 if west else 43)
            grove(x+36, 210, 41)
        elif x < 3072:
            for a in range(-30, 32, 17):
                h = rand(33, 88) if west else rand(21, 58)
                rect(65, x+a, 174-h, 9, h)
                rect(37, x+a-2, 170-h, 13, 6)
                for b in range(3):
                    rect(137, x+a, 180-h+b*7, 9, 3)
        elif west:
            for j in range(40):
                if j%10 in (0, 1):
                    continue
                shape(84, [(x+r*cos(t*tau/40), 128+r*sin(t*tau/40))
                           for r, t in [(42,j), (45,j), (45,j+1), (42,j+1)]])
            for a in (-28, -12, 0, 12, 28):
                h = 76-abs(a)*1.7
                shape(46, [(x+a-5, 170), (x+a, 170-h), (x+a+5, 170)])
        else:
            for a in (-24, -6, 14, 39):
                y = rand(122, 159)
                rect(42, x+a, y, 10, 196-y)
                rect(55, x+a-2, y, 14, 4)
        falls(x-23, 178)
        if west:
            falls(x+34, 221)
    save_range('skyways')


def cloud():
    # Model banks of sunlit cumulus once, not a full-screen noise shader per eye.
    y, x = np.mgrid[:512, :1024].astype('float32')
    noise = np.zeros_like(x)
    gen = np.random.default_rng(921)
    for n in (8, 16, 32, 64, 128):
        noise += cv2.resize(gen.normal(size=(n, n*2)), (1024, 512), interpolation=cv2.INTER_CUBIC)*65/n
    soft = np.zeros_like(x)
    value = np.zeros_like(x)
    for i in range(65):
        a = rand(-399, 399)
        r = rand(36, 95)*(1-.64*abs(a/400))
        b = 299-150*(1-abs(a/400))**2*rand(.22, 1)+.63*i
        dx, dy = (x-512-a)/1.35, (y-b)/(.68 if i>38 else 1)
        distance = np.hypot(dx, dy)+noise
        alpha = np.clip(.5+(r-distance)/23, 0, 1)
        lit = np.clip(.5-(dx*.28+dy*.72)/r, 0, 1)
        value += alpha*(lit-value)*.71
        soft = np.maximum(soft, alpha)
    soft *= np.clip((436-y)/84, 0, 1)*np.clip((492-abs(x-512))/48, 0, 1)
    value = np.clip(value*.54+np.clip((354-y)/207, 0, 1)*.46, 0, 1)
    write('cumulus', (np.stack([value]*3+[soft], axis=2)*255).astype('uint8'))


canvas = np.zeros((H*2, (W+PAD*2)*2, 4), 'uint8')
peaks()
landmarks()
cloud()
