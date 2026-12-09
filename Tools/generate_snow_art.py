"""Genera los sprites del tema de nieve (@theme snow) con el mismo estilo que generate_vector_art.py.

Uso:  python Tools/generate_snow_art.py
Escribe PNG en Assets/Art/Vector; no toca los sprites existentes.
Reutiliza el lienzo y la paleta de generate_vector_art.py. Requiere Pillow.

  Floor_Snow.png              suelo transitable: nieve con montoncitos y huellas
  Tile_Ice.png (+ 4 Diag)     pared: hielo azul con grietas, rocas y copos
  Tile_IceFloor.png           suelo resbaladizo (casillas I): hielo liso y brillante
  Obstacle_Snowman.png        obstáculo redondo (sustituye al barril, misma colisión)
  Decor_Pine.png              adorno grande (sustituye al arbusto)
  Decor_Crystal/SnowRock/Snowflake/Tuft.png   adornos pequeños (sustituyen a las flores)
"""
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_vector_art import Canvas, INK, WHITE, ORANGE, OUT, SS  # noqa: E402

# Paleta de nieve
SNOW = (238, 245, 252)
SNOW_SHADE = (214, 228, 242)
SNOW_DOT = (196, 214, 234)
ICE = (122, 188, 230)          # también es el color de fondo de la cámara (LevelBuilder)
ICE_DARK = (88, 154, 206)
ICE_LIGHT = (184, 226, 248)
ICE_FLOOR = (198, 234, 252)
ICE_SHINE = (236, 250, 255)
ROCK = (122, 130, 150)
ROCK_LIGHT = (160, 168, 186)
PINE = (54, 132, 96)
PINE_DARK = (38, 102, 76)
CRYSTAL = (150, 210, 255)
COAL = (52, 48, 56)
TUFT = (150, 176, 110)


# ------------------------------------------------------------------ suelo y paredes
def make_floor():
    # Baldosa de nieve de 1 u, sin costuras: los adornos no tocan los bordes.
    c = Canvas(1.0)
    c.rrect(0, 0, 128, 128, 0, SNOW)
    for (x, y, r) in [(30, 36, 16), (92, 88, 18), (84, 28, 10)]:
        c.circle(x, y + 3, r, SNOW_SHADE)
        c.circle(x, y, r, SNOW)
    for (x, y) in [(20, 84), (28, 96), (40, 108)]:  # huellitas
        c.circle(x, y, 3, SNOW_DOT)
    for (x, y) in [(60, 60), (110, 56), (64, 112), (14, 14)]:
        c.circle(x, y, 2, SNOW_DOT)
    c.save("Floor_Snow.png")


def ice_canvas():
    # Textura de 0,5 u sin costuras (los adornos no tocan los bordes).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, ICE)
    # Grietas y brillos del hielo
    c.line([(8, 20), (18, 26), (16, 36)], ICE_DARK, 2.5)
    c.line([(40, 8), (48, 14)], ICE_LIGHT, 3)
    c.line([(10, 50), (16, 46)], ICE_LIGHT, 3)
    # Roca con nieve encima
    c.circle(44, 42, 10, ICE_DARK)
    c.circle(44, 40, 10, ROCK)
    c.circle(42, 35, 6, WHITE)
    c.circle(40, 33, 3, ROCK_LIGHT)
    return c


def make_walls():
    ice_canvas().save("Tile_Ice.png")
    s = 64
    triangles = {  # esquina que ocupa la pared (igual que los setos)
        "NW": [(0, 0), (s, 0), (0, s)],
        "NE": [(0, 0), (s, 0), (s, s)],
        "SW": [(0, 0), (0, s), (s, s)],
        "SE": [(s, 0), (s, s), (0, s)],
    }
    for name, tri in triangles.items():
        c = ice_canvas()
        mask = Image.new("L", c.img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in tri], fill=255)
        c.img = Image.composite(c.img, Image.new("RGBA", c.img.size, (0, 0, 0, 0)), mask)
        c.save(f"Tile_Ice_Diag_{name}.png")


def make_ice_floor():
    # Hielo liso de 0,5 u, sin costuras (los brillos no tocan los bordes): se repite casilla a casilla.
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, ICE_FLOOR)
    c.line([(10, 30), (26, 14)], ICE_SHINE, 4)
    c.line([(18, 36), (30, 24)], ICE_SHINE, 2.5)
    c.line([(38, 54), (54, 38)], ICE_SHINE, 4)
    c.line([(44, 20), (50, 14)], ICE_LIGHT, 3)
    c.save("Tile_IceFloor.png")


# ------------------------------------------------------------------ obstáculo
def make_snowman():
    # Muñeco de nieve visto desde arriba (1,5 u). Misma silueta circular que el barril (radio 0,75 u).
    c = Canvas(1.5)
    w = c.w / 2
    c.circle(w, w, 90, WHITE, INK, 6)
    c.ring(w, w, 76, SNOW_SHADE, 8)
    c.circle(w, w, 52, SNOW, INK, 5)         # cabeza
    c.circle(w - 16, w - 12, 6, COAL)        # ojos
    c.circle(w + 16, w - 12, 6, COAL)
    c.poly([(w - 7, w + 2), (w + 7, w + 2), (w, w + 30)], ORANGE, INK, 2)  # zanahoria
    c.line([(w - 40, w + 34), (w - 20, w + 46), (w + 20, w + 46), (w + 40, w + 34)], (230, 70, 70), 10)  # bufanda
    c.save("Obstacle_Snowman.png")


# ------------------------------------------------------------------ decoración
def make_decor():
    # Pino nevado visto desde arriba (1 u): sustituye al arbusto.
    c = Canvas(1.0)
    w = 64
    for k, (r, col) in enumerate([(54, PINE_DARK), (40, PINE), (26, PINE_DARK)]):
        pts = []
        for i in range(16):
            a = i * math.pi / 8 + k * 0.2
            rr = r if i % 2 == 0 else r * 0.78
            pts.append((w + rr * math.cos(a), w + rr * math.sin(a)))
        c.poly(pts, col, INK if k == 0 else None, 3 if k == 0 else 0)
    for (x, y, r) in [(46, 44, 9), (82, 52, 8), (60, 82, 7), (76, 74, 5)]:
        c.circle(x, y, r, WHITE)
    c.circle(w, w, 6, (120, 80, 50))
    c.save("Decor_Pine.png")

    # Cristal de hielo (0,5 u)
    c = Canvas(0.5)
    c.poly([(32, 6), (46, 26), (32, 58), (18, 26)], CRYSTAL, INK, 2)
    c.poly([(32, 6), (38, 26), (32, 58)], ICE_LIGHT)
    c.save("Decor_Crystal.png")

    # Roca con nieve (0,5 u)
    c = Canvas(0.5)
    c.poly([(10, 44), (16, 22), (36, 14), (54, 26), (54, 46), (30, 54)], ROCK, INK, 2)
    c.poly([(18, 24), (36, 16), (52, 28), (36, 30)], WHITE)
    c.save("Decor_SnowRock.png")

    # Copo de nieve (0,5 u)
    c = Canvas(0.5)
    for k in range(3):
        a = k * math.pi / 3
        dx, dy = 22 * math.cos(a), 22 * math.sin(a)
        c.line([(32 - dx, 32 - dy), (32 + dx, 32 + dy)], INK, 7)
    for k in range(3):
        a = k * math.pi / 3
        dx, dy = 20 * math.cos(a), 20 * math.sin(a)
        c.line([(32 - dx, 32 - dy), (32 + dx, 32 + dy)], WHITE, 3.5)
    c.circle(32, 32, 4, WHITE, INK, 1.5)
    c.save("Decor_Snowflake.png")

    # Matojo de hierba asomando entre la nieve (0,5 u)
    c = Canvas(0.5)
    for (x, top) in [(22, 18), (32, 10), (42, 18)]:
        c.line([(x, 50), (x, top)], INK, 7)
        c.line([(x, 50), (x, top)], TUFT, 3.5)
    c.rrect(12, 44, 52, 56, 6, SNOW, INK, 2)
    c.save("Decor_Tuft.png")


if __name__ == "__main__":
    make_floor()
    make_walls()
    make_ice_floor()
    make_snowman()
    make_decor()
    print("Sprites de nieve generados en", os.path.normpath(OUT))
