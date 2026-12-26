"""Zerlegt otter-original.png in animierbare Ebenen und erzeugt Icon + Ton.
Aufruf: python tools/make_assets.py   (braucht pillow, numpy, opencv-python, cairocffi)"""
import math, struct, wave
from pathlib import Path
import cairocffi as cairo
import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "src" / "OtterBuddy" / "Assets"
OUT.mkdir(parents=True, exist_ok=True)
DARK = (66, 22, 3)
PAD = 30

src = np.array(Image.open(ROOT / "tools" / "otter-original.png").convert("RGBA"))
# Original-Transparenz nutzen; Streupixel neben der Figur und fast deckende Stellen bereinigen
cc, lb, st, _ = cv2.connectedComponentsWithStats((src[..., 3] > 20).astype(np.uint8))
keep = lb == 1 + st[1:, cv2.CC_STAT_AREA].argmax()
rgba = src.copy()
rgba[..., 3] = np.where(keep, np.clip(src[..., 3].astype(np.float32) / 245 * 255, 0, 255), 0).astype(np.uint8)
ys, xs = np.where(rgba[..., 3] > 0)
rgba = rgba[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
rgba = np.pad(rgba, ((PAD, 4), (PAD, PAD), (0, 0)))
PX, PY = PAD - 58, PAD   # Ursprung der unten gemessenen Koordinaten
H, W = rgba.shape[:2]

def P(pts):  # Koordinaten sind im beschnittenen Bild gemessen
    return [(x + PX, y + PY) for x, y in pts]

def mask_poly(pts):
    mk = np.zeros((H, W), np.uint8)
    cv2.fillPoly(mk, [np.array(P(pts), np.int32)], 255, cv2.LINE_AA)
    return mk

def draw(img, fn):
    """Zeichnet mit cairo (antialiased) auf ein RGBA-Array."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    c.translate(PX, PY)
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    fn(c)
    b = np.frombuffer(bytes(s.get_data()), np.uint8).reshape(H, s.get_stride() // 4, 4)[:, :W]
    a = b[..., 3:4].astype(np.float32) / 255
    col = np.divide(b[..., 2::-1], np.maximum(a, 1e-4))
    top = Image.fromarray(np.dstack([np.clip(col, 0, 255).astype(np.uint8), b[..., 3]]), "RGBA")
    base = Image.fromarray(img, "RGBA")
    base.alpha_composite(top)
    return np.array(base)

def rgb(c, col):
    c.set_source_rgb(*[v / 255 for v in col])

def at(x, y):
    return tuple(int(v) for v in np.median(rgba[y + PY - 4:y + PY + 5, x + PX - 4:x + PX + 5, :3], (0, 1)))

BROWN, CREAM, TAILB = at(200, 300), at(320, 420), at(830, 950)
BODY = at(720, 960)

# --- Schwanz
cut = [(759, 600), (759, 888), (761, 902), (764, 917), (774, 945), (779, 975), (780, 1000), (776, 1030),
       (767, 1060), (755, 1085), (741, 1104), (724, 1118), (716, 1135), (1040, 1200), (1040, 600)]
tm = mask_poly(cut)
tail_cut = rgba.copy(); tail_cut[..., 3] = (rgba[..., 3].astype(int) * tm // 255)
def under(c):  # verlaengert den Schwanz unter den Koerper, damit beim Wedeln keine Luecke entsteht
    c.move_to(800, 800); c.curve_to(795, 850, 778, 880, 755, 912); c.curve_to(735, 940, 720, 960, 715, 990)
    c.line_to(705, 1095); c.line_to(745, 1106); c.line_to(800, 1060); c.close_path()
    rgb(c, TAILB); c.fill()
    rgb(c, DARK); c.set_line_width(15)
    c.move_to(768, 893); c.curve_to(748, 922, 728, 950, 715, 985); c.stroke()
    c.move_to(740, 1106); c.line_to(705, 1112); c.stroke()
tail = draw(np.zeros_like(rgba), under)
t = Image.fromarray(tail, "RGBA"); t.alpha_composite(Image.fromarray(tail_cut, "RGBA")); tail = np.array(t)
body = rgba.copy(); body[..., 3] = (rgba[..., 3].astype(int) * (255 - tm) // 255)

# --- Augen
isdark = (rgba[..., :3].mean(2) < 75).astype(np.uint8)
n, lab = cv2.connectedComponents(isdark)
eyes_mask = np.zeros((H, W), np.uint8)
centers = []
for ex, ey in ((310, 340), (615, 340)):
    comp = (lab == lab[ey + PY, ex + PX]).astype(np.uint8)
    cnt = max(cv2.findContours(comp, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0], key=cv2.contourArea)
    hull = cv2.convexHull(cnt)
    cv2.fillPoly(eyes_mask, [hull], 255)
    x, y, ww, hh = cv2.boundingRect(hull)
    centers.append((x + ww / 2 - PX, y + hh / 2 - PY, ww, hh))
print("Augen", centers)
soft = cv2.GaussianBlur(cv2.dilate(eyes_mask, np.ones((3, 3))), (0, 0), 0.9)
eyes = rgba.copy(); eyes[..., 3] = soft
grow = cv2.dilate(eyes_mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (13, 13)))
MID = sum(c[0] for c in centers) / 2
def sockets(c, dy=0):
    for side in (-1, 1):
        c.save(); c.translate(MID, 0); c.scale(-side, 1); c.translate(-MID, 0)
        c.rectangle(205, 225, 158, 170); rgb(c, BROWN); c.fill()
        c.move_to(205, 347); c.curve_to(240, 356, 262, 372, 292, 371); c.curve_to(325, 370, 335, 346, 363, 337)
        c.line_to(363, 400); c.line_to(205, 400); c.close_path(); rgb(c, CREAM); c.fill()
        c.restore()
sock = draw(np.zeros_like(rgba), sockets)
sock[..., 3] = (sock[..., 3].astype(int) * cv2.GaussianBlur(grow, (0, 0), 1) // 255)
b = Image.fromarray(body, "RGBA"); b.alpha_composite(Image.fromarray(sock, "RGBA")); body = np.array(b)

def lids(curve):
    def fn(c):
        rgb(c, DARK); c.set_line_width(12)
        for cx, *_ in centers:
            c.move_to(cx - 46, 322); c.curve_to(cx - 26, 322 + curve, cx + 26, 322 + curve, cx + 46, 322); c.stroke()
    return draw(np.zeros_like(rgba), fn)

# --- Geschlossener Mund (wird beim Schlafen ueber den offenen gelegt)
def shut(c):
    rgb(c, CREAM)
    c.move_to(380, 408); c.line_to(461, 380); c.line_to(542, 408); c.line_to(545, 440)
    c.curve_to(525, 540, 398, 540, 377, 440); c.close_path(); c.fill()
    rgb(c, DARK); c.set_line_width(11)
    for s in (-1, 1):
        c.move_to(461, 374)
        c.curve_to(461 + s * 10, 418, 461 + s * 94, 428, 461 + s * 98, 385); c.stroke()
mouth = draw(np.zeros_like(rgba), shut)

SCALE = 0.5
def save(a, name):
    p = a.astype(np.float32); al = p[..., 3:] / 255
    p[..., :3] *= al
    p = cv2.resize(p, None, fx=SCALE, fy=SCALE, interpolation=cv2.INTER_AREA)
    al = np.maximum(p[..., 3:] / 255, 1e-4); p[..., :3] /= al
    Image.fromarray(np.clip(p + .5, 0, 255).astype(np.uint8), "RGBA").save(OUT / name)
for a, nme in ((body, "body"), (tail, "tail"), (eyes, "eyes"), (lids(38), "lids_closed"), (lids(-46), "lids_happy"), (mouth, "mouth_closed")):
    save(a, nme + ".png")
print("Leinwand", W * SCALE, H * SCALE)

# --- App-Icon: der Kopf
full = Image.fromarray(rgba, "RGBA").crop((PAD - 6, PAD - 110, PAD + 800, PAD + 696))
full.resize((256, 256), Image.LANCZOS).save(OUT / "otter.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])

full.resize((102, 102), Image.LANCZOS).save(OUT / "head.png")

# --- Zwei leise Glockentoene
sr = 44100; tt = np.arange(int(sr * .9)) / sr
def bell(f, start):
    x = np.clip(tt - start, 0, None)
    return (tt >= start) * np.exp(-x * 6) * np.minimum(x / .006, 1) * (np.sin(2 * math.pi * f * x) + .25 * np.sin(4 * math.pi * f * x))
sig = bell(784, 0) + bell(1175, .16); sig = sig / np.abs(sig).max() * .35
with wave.open(str(OUT / "chime.wav"), "wb") as f:
    f.setnchannels(1); f.setsampwidth(2); f.setframerate(sr)
    f.writeframes((sig * 32767).astype("<i2").tobytes())
