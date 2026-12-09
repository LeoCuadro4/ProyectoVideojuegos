"""Genera los sprites del tema de volcán (@theme volcano) con el mismo estilo que generate_vector_art.py.

Uso:  python Tools/generate_volcano_art.py
Escribe PNG en Assets/Art/Vector; no toca los sprites existentes.
Reutiliza el lienzo y la paleta de generate_vector_art.py. Requiere Pillow.

  Floor_Ash.png               suelo transitable: roca de ceniza con grietas
  Tile_Lava.png (+ 4 Diag)    pared: lava con burbujas y costra
  Tile_Obsidian.png           suelo resbaladizo (casillas I): obsidiana pulida
  Obstacle_Boulder.png        obstáculo redondo (sustituye al barril, misma colisión)
  Decor_LavaRock.png          adorno grande (sustituye al arbusto)
  Decor_Ember/Smoke/ObsidianShard/Bubble.png   adornos pequeños (sustituyen a las flores)
"""
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_vector_art import Canvas, INK, WHITE, OUT, SS  # noqa: E402

# Paleta de volcán
ASH = (150, 128, 116)
ASH_DARK = (122, 102, 92)
ASH_LIGHT = (176, 156, 144)
LAVA = (246, 112, 38)          # también es el color de fondo de la cámara (LevelBuilder)
LAVA_DARK = (206, 64, 30)
LAVA_LIGHT = (255, 184, 70)
CRUST = (92, 58, 48)
OBSIDIAN = (58, 46, 72)
OBSIDIAN_LIGHT = (110, 94, 140)
OBSIDIAN_SHINE = (176, 164, 214)
ROCK = (96, 80, 76)
ROCK_LIGHT = (130, 112, 106)
SMOKE = (196, 188, 186)


# ------------------------------------------------------------------ suelo y paredes
def make_floor():
    # Baldosa de ceniza de 1 u, sin costuras: las grietas no tocan los bordes.
    c = Canvas(1.0)
    c.rrect(0, 0, 128, 128, 0, ASH)
    c.line([(18, 30), (34, 40), (30, 58), (46, 70)], ASH_DARK, 4)
    c.line([(84, 20), (96, 36), (112, 38)], ASH_DARK, 4)
    c.line([(70, 92), (84, 104), (100, 100)], ASH_DARK, 4)
    for (x, y, r) in [(60, 26, 4), (104, 70, 5), (24, 100, 4), (50, 112, 3)]:
        c.circle(x, y + 1, r, ASH_DARK)
        c.circle(x, y, r, ASH_LIGHT)
    c.save("Floor_Ash.png")


def lava_canvas():
    # Textura de 0,5 u sin costuras (los adornos no tocan los bordes).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, LAVA)
    c.line([(8, 14), (20, 10), (30, 16)], LAVA_LIGHT, 3)
    c.line([(36, 50), (48, 46), (56, 52)], LAVA_LIGHT, 3)
    # Costra flotando y burbujas
    c.circle(44, 22, 10, LAVA_DARK)
    c.circle(44, 20, 10, CRUST)
    c.circle(41, 17, 3, ROCK_LIGHT)
    for (x, y, r) in [(16, 40, 5), (26, 48, 3)]:
        c.circle(x, y, r, LAVA_LIGHT, LAVA_DARK, 1.5)
    return c


def make_walls():
    lava_canvas().save("Tile_Lava.png")
    s = 64
    triangles = {  # esquina que ocupa la pared (igual que los setos)
        "NW": [(0, 0), (s, 0), (0, s)],
        "NE": [(0, 0), (s, 0), (s, s)],
        "SW": [(0, 0), (0, s), (s, s)],
        "SE": [(s, 0), (s, s), (0, s)],
    }
    for name, tri in triangles.items():
        c = lava_canvas()
        mask = Image.new("L", c.img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in tri], fill=255)
        c.img = Image.composite(c.img, Image.new("RGBA", c.img.size, (0, 0, 0, 0)), mask)
        c.save(f"Tile_Lava_Diag_{name}.png")


def make_obsidian():
    # Obsidiana pulida de 0,5 u, sin costuras: suelo resbaladizo (mismo efecto que el hielo).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, OBSIDIAN)
    c.poly([(6, 40), (24, 22), (30, 28), (12, 46)], OBSIDIAN_LIGHT)
    c.line([(12, 30), (24, 18)], OBSIDIAN_SHINE, 3)
    c.line([(36, 56), (54, 38)], OBSIDIAN_LIGHT, 4)
    c.line([(44, 16), (50, 10)], OBSIDIAN_SHINE, 2.5)
    c.save("Tile_Obsidian.png")


# ------------------------------------------------------------------ obstáculo
def make_boulder():
    # Roca volcánica de 1,5 u con grietas de lava. Misma silueta circular que el barril (radio 0,75 u).
    c = Canvas(1.5)
    w = c.w / 2
    c.circle(w, w, 90, ROCK, INK, 6)
    c.circle(w - 18, w - 20, 40, ROCK_LIGHT)
    c.circle(w - 6, w - 8, 44, ROCK)
    for pts in ([(w - 60, w + 10), (w - 30, w + 20), (w - 10, w + 50)],
                [(w + 10, w - 60), (w + 24, w - 24), (w + 60, w - 10)],
                [(w + 20, w + 30), (w + 50, w + 46)]):
        c.line(pts, LAVA_DARK, 10)
        c.line(pts, LAVA_LIGHT, 4)
    c.save("Obstacle_Boulder.png")


# ------------------------------------------------------------------ decoración
def make_decor():
    # Isla de roca sobre la lava (1 u): sustituye al arbusto.
    c = Canvas(1.0)
    pts = []
    for i in range(12):
        a = i * math.pi / 6
        r = 50 if i % 2 == 0 else 40
        pts.append((64 + r * math.cos(a), 64 + r * math.sin(a)))
    c.poly(pts, CRUST, INK, 3)
    c.circle(56, 56, 22, ROCK)
    c.circle(50, 50, 9, ROCK_LIGHT)
    c.circle(84, 80, 10, LAVA_LIGHT, LAVA_DARK, 2)
    c.save("Decor_LavaRock.png")

    # Brasa (0,5 u)
    c = Canvas(0.5)
    c.poly([(32, 8), (46, 30), (40, 52), (24, 52), (18, 30)], LAVA, INK, 2)
    c.poly([(32, 20), (38, 34), (32, 46), (26, 34)], LAVA_LIGHT)
    c.save("Decor_Ember.png")

    # Humo (0,5 u)
    c = Canvas(0.5)
    for (x, y, r) in [(22, 40, 12), (36, 30, 14), (44, 44, 9)]:
        c.circle(x, y, r, SMOKE, INK, 2)
    for (x, y, r) in [(22, 40, 9), (36, 30, 11), (44, 44, 6)]:
        c.circle(x, y, r, SMOKE)
    c.circle(32, 26, 4, WHITE)
    c.save("Decor_Smoke.png")

    # Esquirla de obsidiana (0,5 u)
    c = Canvas(0.5)
    c.poly([(30, 6), (44, 30), (36, 58), (20, 34)], OBSIDIAN, INK, 2)
    c.poly([(30, 10), (36, 30), (26, 32)], OBSIDIAN_SHINE)
    c.save("Decor_ObsidianShard.png")

    # Burbuja de lava (0,5 u)
    c = Canvas(0.5)
    c.circle(32, 34, 16, LAVA_LIGHT, LAVA_DARK, 3)
    c.circle(26, 28, 5, WHITE)
    c.circle(48, 16, 5, LAVA_LIGHT, LAVA_DARK, 1.5)
    c.save("Decor_Bubble.png")


if __name__ == "__main__":
    make_floor()
    make_walls()
    make_obsidian()
    make_boulder()
    make_decor()
    print("Sprites de volcán generados en", os.path.normpath(OUT))
