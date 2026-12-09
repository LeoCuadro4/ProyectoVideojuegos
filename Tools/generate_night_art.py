"""Genera los sprites del tema de noche (@theme night) con el mismo estilo que generate_vector_art.py.

Uso:  python Tools/generate_night_art.py
Escribe PNG en Assets/Art/Vector; no toca los sprites existentes. Requiere Pillow.

  Floor_Dusk.png                suelo transitable: losas azul pizarra
  Tile_Night.png (+ 4 Diag)     pared: cielo nocturno con estrellas
  Tile_Moonglass.png            suelo resbaladizo (casillas I): cristal lunar
  Obstacle_Moon.png             obstáculo redondo (luna llena, misma colisión que el barril)
  Decor_Lantern.png             adorno grande (farolillo)
  Decor_Star/Firefly/Crescent/Pebble_Night.png   adornos pequeños
"""
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_vector_art import Canvas, INK, WHITE, OUT, SS  # noqa: E402

DUSK = (78, 90, 150)          # suelo: medio, para que el helicóptero se vea bien
DUSK_LIGHT = (98, 112, 172)
DUSK_DARK = (64, 74, 128)
NIGHT = (30, 34, 82)          # pared
NIGHT_DARK = (20, 22, 58)
NIGHT_LIGHT = (52, 60, 120)
STAR = (255, 236, 150)
MOON = (240, 236, 200)
MOON_DARK = (196, 190, 150)
MOON_SHADE = (214, 208, 170)
GLASS = (120, 170, 220)
GLASS_LIGHT = (180, 220, 250)
LANTERN = (255, 176, 70)
STONE = (90, 96, 130)
STONE_LIGHT = (124, 130, 168)


def make_floor():
    c = Canvas(1.0)
    c.rrect(0, 0, 128, 128, 0, DUSK)
    for x0, y0 in [(0, 0), (64, 0), (0, 64), (64, 64)]:
        c.rrect(x0 + 4, y0 + 4, x0 + 60, y0 + 60, 6, DUSK_LIGHT)
        c.rrect(x0 + 8, y0 + 10, x0 + 60, y0 + 60, 6, DUSK)
    for (x, y, r) in [(24, 40, 3), (96, 24, 3), (84, 100, 4)]:
        c.circle(x, y, r, DUSK_DARK)
    c.save("Floor_Dusk.png")


def night_canvas():
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, NIGHT)
    c.poly([(6, 44), (22, 36), (34, 50), (18, 58)], NIGHT_DARK)
    c.poly([(36, 8), (54, 14), (48, 26)], NIGHT_LIGHT)
    for (x, y, r) in [(14, 16, 2.5), (44, 40, 2), (28, 28, 1.5), (54, 54, 1.5)]:
        c.circle(x, y, r, STAR)
    return c


def make_walls():
    night_canvas().save("Tile_Night.png")
    s = 64
    triangles = {
        "NW": [(0, 0), (s, 0), (0, s)],
        "NE": [(0, 0), (s, 0), (s, s)],
        "SW": [(0, 0), (0, s), (s, s)],
        "SE": [(s, 0), (s, s), (0, s)],
    }
    for name, tri in triangles.items():
        c = night_canvas()
        mask = Image.new("L", c.img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in tri], fill=255)
        c.img = Image.composite(c.img, Image.new("RGBA", c.img.size, (0, 0, 0, 0)), mask)
        c.save(f"Tile_Night_Diag_{name}.png")


def make_glass():
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, GLASS)
    c.poly([(6, 40), (24, 22), (30, 28), (12, 46)], GLASS_LIGHT)
    c.line([(12, 30), (24, 18)], WHITE, 3)
    c.line([(36, 56), (54, 38)], GLASS_LIGHT, 4)
    c.line([(44, 16), (50, 10)], WHITE, 2.5)
    c.save("Tile_Moonglass.png")


def make_moon():
    c = Canvas(1.5)
    w = c.w / 2
    c.circle(w, w, 90, MOON_DARK, INK, 6)
    c.circle(w - 4, w - 4, 80, MOON)
    for (x, y, r) in [(w + 24, w + 18, 18), (w - 30, w + 30, 12), (w + 10, w - 36, 10), (w - 20, w - 6, 7)]:
        c.circle(x, y, r, MOON_SHADE)
    c.circle(w - 40, w - 44, 7, WHITE)
    c.save("Obstacle_Moon.png")


def star(c, cx, cy, r, fill):
    c.poly([(cx, cy - r), (cx + r * .3, cy - r * .3), (cx + r, cy), (cx + r * .3, cy + r * .3),
            (cx, cy + r), (cx - r * .3, cy + r * .3), (cx - r, cy), (cx - r * .3, cy - r * .3)], fill, INK, 2)


def make_decor():
    # Farolillo (1 u)
    c = Canvas(1.0)
    c.circle(64, 66, 46, (255, 196, 96, 90))
    c.rrect(58, 14, 70, 30, 3, STONE, INK, 2)
    c.rrect(40, 28, 88, 98, 14, LANTERN, INK, 3)
    c.rrect(50, 38, 78, 88, 10, (255, 226, 150))
    c.line([(64, 30), (64, 96)], INK, 2.5)
    c.rrect(46, 96, 82, 108, 4, STONE, INK, 2)
    c.save("Decor_Lantern.png")

    c = Canvas(0.5)
    star(c, 32, 32, 22, STAR)
    c.save("Decor_Star.png")

    c = Canvas(0.5)
    c.circle(32, 32, 16, (220, 255, 140, 80))
    c.circle(32, 32, 7, (230, 255, 150), INK, 2)
    c.circle(30, 30, 2.5, WHITE)
    c.save("Decor_Firefly.png")

    c = Canvas(0.5)
    c.circle(30, 32, 22, MOON, INK, 2.5)
    c.circle(42, 26, 20, DUSK)
    c.save("Decor_Crescent.png")

    c = Canvas(0.5)
    c.circle(24, 38, 11, STONE, INK, 2)
    c.circle(42, 30, 8, STONE, INK, 2)
    c.circle(21, 34, 4, STONE_LIGHT)
    c.circle(40, 27, 3, STONE_LIGHT)
    c.save("Decor_Pebble_Night.png")


if __name__ == "__main__":
    make_floor()
    make_walls()
    make_glass()
    make_moon()
    make_decor()
    print("Sprites de noche generados en", os.path.normpath(OUT))
