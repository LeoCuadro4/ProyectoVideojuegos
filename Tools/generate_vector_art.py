"""Genera los sprites del estilo cartoon del juego (contornos gruesos, formas simples).

Uso:  python Tools/generate_vector_art.py
Escribe PNG en Assets/Art/Vector. Se dibuja con formas vectoriales (supermuestreo x4
y reducción) para obtener bordes suaves. 128 px = 1 unidad de Unity.
Requiere Pillow (pip install pillow).
"""
import math
import os
from PIL import Image, ImageDraw, ImageFont

PPU = 128
SS = 4  # supermuestreo
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
OUT = os.path.join(ROOT, "Assets", "Art", "Vector")
FONT = os.path.join(ROOT, "Assets", "Art", "Menu", "Fonts", "Silkscreen-Regular.ttf")

# Paleta
INK = (74, 46, 32)
CREAM = (255, 242, 214)
TILE = (214, 236, 140)
TILE_EDGE = (196, 224, 118)
HEDGE = (118, 196, 74)
HEDGE_DARK = (92, 166, 58)
HEDGE_LIGHT = (160, 222, 110)
WHITE = (255, 255, 255)
BLUE = (70, 140, 230)
BLUE_LIGHT = (110, 170, 245)
ORANGE = (255, 140, 60)
ORANGE_LIGHT = (255, 180, 90)
RED = (235, 70, 60)
YELLOW = (255, 200, 70)
WOOD = (214, 150, 90)
WOOD_DARK = (176, 112, 62)
HELI_BLUE = (61, 139, 224)
HELI_BLUE_LIGHT = (140, 194, 245)
HELI_INK = (24, 55, 94)
HELI_RED = (242, 85, 75)
HELI_YELLOW = (255, 201, 74)
WINDOW = (217, 241, 255)


class Canvas:
    def __init__(self, w_units, h_units=None):
        h_units = w_units if h_units is None else h_units
        self.w = round(w_units * PPU)
        self.h = round(h_units * PPU)
        self.img = Image.new("RGBA", (self.w * SS, self.h * SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    @staticmethod
    def p(x, y):
        return (x * SS, y * SS)

    def poly(self, pts, fill, outline=None, width=0):
        pts = [self.p(x, y) for x, y in pts]
        if outline and width:
            self.d.polygon(pts, fill=outline)
            self.d.line(pts + [pts[0]], fill=outline, width=int(width * SS * 2), joint="curve")
        self.d.polygon(pts, fill=fill)

    def rrect(self, x0, y0, x1, y1, r, fill, outline=None, width=0):
        if outline and width:
            self.d.rounded_rectangle([*self.p(x0 - width, y0 - width), *self.p(x1 + width, y1 + width)],
                                     radius=(r + width) * SS, fill=outline)
        self.d.rounded_rectangle([*self.p(x0, y0), *self.p(x1, y1)], radius=r * SS, fill=fill)

    def circle(self, cx, cy, r, fill, outline=None, width=0):
        if outline and width:
            self.d.ellipse([*self.p(cx - r - width, cy - r - width), *self.p(cx + r + width, cy + r + width)], fill=outline)
        self.d.ellipse([*self.p(cx - r, cy - r), *self.p(cx + r, cy + r)], fill=fill)

    def ring(self, cx, cy, r, color, width):
        self.d.ellipse([*self.p(cx - r, cy - r), *self.p(cx + r, cy + r)], outline=color, width=int(width * SS))

    def line(self, pts, color, width):
        self.d.line([self.p(x, y) for x, y in pts], fill=color, width=int(width * SS), joint="curve")

    def text(self, cx, cy, text, size, color):
        font = ImageFont.truetype(FONT, size * SS)
        box = self.d.textbbox((0, 0), text, font=font)
        tw, th = box[2] - box[0], box[3] - box[1]
        self.d.text((cx * SS - tw / 2 - box[0], cy * SS - th / 2 - box[1]), text, font=font, fill=color)

    def save(self, name):
        os.makedirs(OUT, exist_ok=True)
        self.img.resize((self.w, self.h), Image.LANCZOS).save(os.path.join(OUT, name))


# ------------------------------------------------------------------ suelo y paredes
def make_floor():
    # Baldosa de 1 u: se repite en todo el nivel como fondo.
    c = Canvas(1.0)
    c.rrect(0, 0, 128, 128, 0, CREAM)
    c.rrect(6, 6, 122, 122, 22, TILE_EDGE)
    c.rrect(6, 6, 122, 116, 22, TILE)
    for x in (40, 84):
        c.line([(x - 8, 88), (x, 80), (x + 8, 88)], TILE_EDGE, 4)
    c.save("Floor_Tile.png")


def hedge_canvas():
    # Textura de seto de 0,5 u sin costuras (los adornos no tocan los bordes).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, HEDGE)
    for (x, y, r) in [(16, 18, 7), (46, 14, 6), (32, 40, 8), (12, 50, 5), (52, 48, 6)]:
        c.circle(x, y + 2, r, HEDGE_DARK)
        c.circle(x, y, r, HEDGE_LIGHT if (x + y) % 3 == 0 else HEDGE)
    return c


def make_walls():
    hedge_canvas().save("Tile_Hedge.png")
    s = 64
    triangles = {  # esquina que ocupa el seto
        "NW": [(0, 0), (s, 0), (0, s)],
        "NE": [(0, 0), (s, 0), (s, s)],
        "SW": [(0, 0), (0, s), (s, s)],
        "SE": [(s, 0), (s, s), (0, s)],
    }
    for name, tri in triangles.items():
        c = hedge_canvas()
        mask = Image.new("L", c.img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in tri], fill=255)
        c.img = Image.composite(c.img, Image.new("RGBA", c.img.size, (0, 0, 0, 0)), mask)
        c.save(f"Tile_Hedge_Diag_{name}.png")


# ------------------------------------------------------------------ inicio y meta
def make_pads():
    def grid_pad(fill, lines, name, goal):
        c = Canvas(3.0)
        c.rrect(10, 10, 374, 374, 40, fill, INK, 8)
        for i in range(1, 6):
            p = 10 + i * 60.7
            c.line([(p, 18), (p, 366)], lines, 5)
            c.line([(18, p), (366, p)], lines, 5)
        if goal:
            for r, col in [(120, RED), (90, YELLOW), (60, RED), (30, YELLOW)]:
                c.circle(192, 192, r, col, INK, 4)
        else:
            c.ring(192, 192, 110, WHITE, 12)
            c.text(192, 192, "H", 120, WHITE)
        c.save(name)

    grid_pad(BLUE, BLUE_LIGHT, "Pad_Start.png", goal=False)
    grid_pad(ORANGE, ORANGE_LIGHT, "Pad_Goal.png", goal=True)

    for name, label, color in [("Sign_Start.png", "INICIO", BLUE), ("Sign_Goal.png", "META", RED)]:
        c = Canvas(2.0, 1.25)
        c.rrect(c.w / 2 - 8, 70, c.w / 2 + 8, c.h - 6, 4, WOOD_DARK, INK, 4)
        c.rrect(14, 10, c.w - 14, 96, 14, WOOD, INK, 6)
        c.rrect(24, 18, c.w - 24, 88, 10, color)
        c.text(c.w / 2, 53, label, 34, WHITE)
        c.save(name)


# ------------------------------------------------------------------ helicóptero
def make_helicopter():
    c = Canvas(2.0)
    cx, cy = c.w / 2, c.h / 2
    half_len, half_w = 124, 15
    c.rrect(cx - half_w, cy - half_len, cx + half_w, cy + half_len, half_w, HELI_BLUE, HELI_INK, 5)
    c.rrect(cx - half_w + 6, cy - half_len + 10, cx - half_w + 12, cy + half_len - 10, 3, HELI_BLUE_LIGHT)
    for sign in (-1, 1):
        y0, y1 = cy + sign * (half_len - 26), cy + sign * half_len
        c.rrect(cx - half_w, min(y0, y1), cx + half_w, max(y0, y1), half_w, HELI_RED)
    c.circle(cx, cy, 34, HELI_YELLOW, HELI_INK, 6)
    c.circle(cx + 8, cy - 8, 15, WINDOW, HELI_INK, 3)
    c.circle(cx + 3, cy - 13, 5, WHITE)
    c.save("Helicopter.png")


# ------------------------------------------------------------------ obstáculos
def make_obstacles():
    c = Canvas(2.0)  # señal en rombo
    w, r = c.w / 2, 118
    c.poly([(w, w - r), (w + r, w), (w, w + r), (w - r, w)], INK)
    r2 = r - 14
    c.poly([(w, w - r2), (w + r2, w), (w, w + r2), (w - r2, w)], YELLOW)
    c.rrect(w - 11, w - 58, w + 11, w + 20, 10, INK)
    c.circle(w, w + 46, 13, INK)
    c.save("Obstacle_Diamond.png")

    c = Canvas(1.5)  # barril redondo
    w = c.w / 2
    c.circle(w, w, 90, ORANGE, INK, 6)
    c.ring(w, w, 62, WHITE, 18)
    c.circle(w, w, 26, (210, 90, 40))
    c.save("Obstacle_Barrel.png")


# ------------------------------------------------------------------ decoración
def make_decor():
    for name, petal in {"White": WHITE, "Pink": (245, 110, 160), "Blue": (70, 160, 235), "Orange": (255, 150, 40)}.items():
        c = Canvas(0.5)
        w = 32
        c.poly([(w - 14, 56), (w, 46), (w + 14, 56)], (140, 205, 80), INK, 1.5)
        for k in range(5):
            a = k * 2 * math.pi / 5 - math.pi / 2
            c.circle(w + 11 * math.cos(a), 28 + 11 * math.sin(a), 9, petal, INK, 2)
        c.circle(w, 28, 7, YELLOW, INK, 2)
        c.save(f"Flower_{name}.png")

    c = Canvas(1.0)
    blobs = [(30, 50), (64, 40), (98, 50), (46, 76), (82, 76)]
    for (x, y) in blobs:
        c.circle(x, y, 30, INK)
    for (x, y) in blobs:
        c.circle(x, y, 25, HEDGE)
    for (x, y) in [(40, 40), (84, 48), (62, 70)]:
        c.circle(x, y, 7, WHITE, INK, 1.5)
    c.save("Bush_Flowers.png")


# ------------------------------------------------------------------ trampolín
def make_trampoline():
    """Trampolín de 1,5 x 0,5 u. Abajo la base (contra la pared), arriba la almohadilla.

    Se usa en modo Tiled con bordes de 24 px a izquierda y derecha: el tramo central
    (144 px) se repite sin cortes porque las rayas (24 px) y los muelles (48 px) encajan.
    """
    c = Canvas(1.5, 0.5)
    # Base
    c.rrect(3, 50, 189, 60, 4, WOOD_DARK, INK, 3)
    # Muelles en zigzag
    for cx in (48, 96, 144):
        pts = [(cx, 50)]
        for k, y in enumerate(range(46, 29, -4)):
            pts.append((cx + (7 if k % 2 == 0 else -7), y))
        pts.append((cx, 30))
        c.line(pts, INK, 4)
    # Almohadilla amarilla con rayas rojas
    c.rrect(4, 11, 188, 29, 8, YELLOW, INK, 3)
    for x in range(24, 168, 24):
        c.d.rectangle([*c.p(x, 11), *c.p(x + 12, 29)], fill=RED)
    # Flechas blancas que indican hacia dónde rebota
    for cx in (48, 96, 144):
        c.line([(cx - 7, 24), (cx, 16), (cx + 7, 24)], WHITE, 3.5)
    c.save("Trampoline.png")


def make_platform():
    """Plataforma móvil: caja de madera de 1 x 1 u. Se estira en modo Sliced (bordes de 32 px)."""
    c = Canvas(1.0)
    c.rrect(5, 5, 123, 123, 12, WOOD_DARK, INK, 4)
    c.rrect(17, 17, 111, 111, 6, WOOD, INK, 2.5)
    # Juntas de las tablas (horizontales: se estiran bien a lo ancho)
    for y in (48, 80):
        c.line([(22, y), (106, y)], WOOD_DARK, 3)
    # Tornillos en las esquinas
    for x, y in ((11, 11), (117, 11), (11, 117), (117, 117)):
        c.circle(x, y, 3.5, YELLOW, INK, 1.5)
    c.save("Platform.png")


def make_rail():
    """Riel por el que se mueve la plataforma: 1 x 0,5 u, se repite a lo largo (modo Tiled)."""
    c = Canvas(1.0, 0.5)
    for x in (16, 48, 80, 112):           # traviesas cada 0,25 u
        c.rrect(x - 6, 8, x + 6, 56, 3, WOOD_DARK)
    for y in (20, 44):                     # dos carriles
        c.d.rectangle([*c.p(0, y - 3), *c.p(128, y + 3)], fill=INK)
    c.save("Rail.png")

    end = Canvas(0.5)                      # tope en cada extremo del riel
    end.circle(32, 32, 20, YELLOW, INK, 4)
    end.circle(32, 32, 7, INK)
    end.save("Rail_End.png")


if __name__ == "__main__":
    make_floor()
    make_walls()
    make_pads()
    make_helicopter()
    make_obstacles()
    make_decor()
    make_trampoline()
    make_platform()
    make_rail()
    print("Sprites generados en", os.path.normpath(OUT))
