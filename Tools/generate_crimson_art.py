"""Genera los sprites del tema carmesí (@theme crimson) con el mismo estilo que generate_vector_art.py.

Uso:  python Tools/generate_crimson_art.py
Escribe PNG en Assets/Art/Vector; no toca los sprites existentes.
Reutiliza el lienzo y la paleta de generate_vector_art.py. Requiere Pillow.

  Floor_Garnet.png              suelo transitable: losas granate claro
  Tile_Ruby.png (+ 4 Diag)      pared: roca roja facetada (rubí)
  Tile_RedGlass.png             suelo resbaladizo (casillas I): cristal rojo pulido
  Obstacle_Orb.png              obstáculo redondo (sustituye al barril, misma colisión)
  Decor_RubyCluster.png         adorno grande (sustituye al arbusto)
  Decor_Mushroom/Gem/Pebble/Spark.png   adornos pequeños (sustituyen a las flores)
  Tile_Conveyor_{Right,Left,Up,Down}_{0..3}.png   cinta transportadora (casillas > < ^ v),
                                4 fotogramas por dirección: las flechas avanzan 8 px en cada uno
"""
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_vector_art import Canvas, INK, WHITE, OUT, SS  # noqa: E402

# Paleta carmesí
GARNET = (236, 196, 188)       # suelo: claro para que se vea bien el helicóptero
GARNET_DARK = (214, 168, 160)
GARNET_LIGHT = (248, 220, 212)
RUBY = (204, 44, 58)
RUBY_DARK = (150, 24, 44)
RUBY_LIGHT = (240, 96, 100)
RUBY_SHINE = (255, 170, 164)
BACKGROUND = (120, 18, 34)     # color de fondo de la cámara (LevelBuilder)
GLASS = (176, 36, 64)
GLASS_LIGHT = (226, 92, 120)
STONE = (120, 92, 96)
STONE_LIGHT = (156, 128, 130)
CREAM = (255, 242, 214)


# ------------------------------------------------------------------ suelo y paredes
def make_floor():
    # Losas de 1 u (cuatro de 0,5 u), sin costuras: las juntas caen dentro de la baldosa.
    c = Canvas(1.0)
    c.rrect(0, 0, 128, 128, 0, GARNET)
    for x0, y0 in [(0, 0), (64, 0), (0, 64), (64, 64)]:
        c.rrect(x0 + 4, y0 + 4, x0 + 60, y0 + 60, 6, GARNET_LIGHT)
        c.rrect(x0 + 8, y0 + 10, x0 + 60, y0 + 60, 6, GARNET)
    for (x, y, r) in [(24, 40, 3), (96, 24, 3), (84, 100, 4)]:
        c.circle(x, y, r, GARNET_DARK)
    c.save("Floor_Garnet.png")


def ruby_canvas():
    # Roca roja facetada de 0,5 u, sin costuras (las facetas no tocan los bordes).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, RUBY)
    c.poly([(10, 10), (30, 6), (26, 26)], RUBY_LIGHT)
    c.poly([(30, 6), (26, 26), (44, 22)], RUBY_SHINE)
    c.poly([(36, 34), (56, 40), (44, 56), (30, 50)], RUBY_DARK)
    c.poly([(8, 38), (22, 34), (18, 54)], RUBY_DARK)
    c.line([(44, 10), (52, 16)], RUBY_SHINE, 2.5)
    return c


def make_walls():
    ruby_canvas().save("Tile_Ruby.png")
    s = 64
    triangles = {  # esquina que ocupa la pared (igual que los setos)
        "NW": [(0, 0), (s, 0), (0, s)],
        "NE": [(0, 0), (s, 0), (s, s)],
        "SW": [(0, 0), (0, s), (s, s)],
        "SE": [(s, 0), (s, s), (0, s)],
    }
    for name, tri in triangles.items():
        c = ruby_canvas()
        mask = Image.new("L", c.img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in tri], fill=255)
        c.img = Image.composite(c.img, Image.new("RGBA", c.img.size, (0, 0, 0, 0)), mask)
        c.save(f"Tile_Ruby_Diag_{name}.png")


def make_glass():
    # Cristal rojo pulido de 0,5 u, sin costuras: suelo resbaladizo (mismo efecto que el hielo).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, GLASS)
    c.poly([(6, 40), (24, 22), (30, 28), (12, 46)], GLASS_LIGHT)
    c.line([(12, 30), (24, 18)], RUBY_SHINE, 3)
    c.line([(36, 56), (54, 38)], GLASS_LIGHT, 4)
    c.line([(44, 16), (50, 10)], RUBY_SHINE, 2.5)
    c.save("Tile_RedGlass.png")


# ------------------------------------------------------------------ cintas transportadoras
BELT = (70, 52, 60)
BELT_LIGHT = (98, 78, 86)
RAIL = (176, 160, 166)


def make_conveyor():
    # Casilla de 0,5 u que empuja hacia la derecha. Las flechas se repiten cada 32 px, así que
    # 4 fotogramas desplazados 8 px forman un bucle sin saltos y las casillas encajan entre sí.
    frames = []
    for f in range(4):
        c = Canvas(0.5)
        c.rrect(0, 0, 64, 64, 0, BELT)
        for x in range(0, 64, 16):                 # listones de la banda
            c.d.rectangle([*c.p(x, 10), *c.p(x + 7, 54)], fill=BELT_LIGHT)
        for base in (-32, 0, 32, 64):              # flechas (las que se salen se recortan)
            x = base + f * 8
            c.poly([(x + 4, 20), (x + 16, 32), (x + 4, 44), (x - 4, 44), (x + 8, 32), (x - 4, 20)], RUBY_LIGHT)
        for y in (0, 58):                          # bordes metálicos arriba y abajo
            c.d.rectangle([*c.p(0, y), *c.p(64, y + 6)], fill=RAIL)
        frames.append(c)
    for f, c in enumerate(frames):
        img = c.img.resize((c.w, c.h), Image.LANCZOS)
        for name, angle in (("Right", 0), ("Up", 90), ("Left", 180), ("Down", 270)):
            img.rotate(angle).save(os.path.join(OUT, f"Tile_Conveyor_{name}_{f}.png"))


# ------------------------------------------------------------------ obstáculo
def make_orb():
    # Esfera de cristal rojo de 1,5 u. Misma silueta circular que el barril (radio 0,75 u).
    c = Canvas(1.5)
    w = c.w / 2
    c.circle(w, w, 90, RUBY_DARK, INK, 6)
    c.circle(w - 6, w - 6, 78, RUBY)
    c.circle(w - 18, w - 20, 50, RUBY_LIGHT)
    c.circle(w - 34, w - 38, 16, RUBY_SHINE)
    c.circle(w - 40, w - 44, 7, WHITE)
    c.save("Obstacle_Orb.png")


# ------------------------------------------------------------------ decoración
def gem(c, cx, cy, h, w):
    c.poly([(cx, cy - h), (cx + w, cy - h * 0.3), (cx + w * 0.7, cy + h), (cx - w * 0.7, cy + h),
            (cx - w, cy - h * 0.3)], RUBY, INK, 2.5)
    c.poly([(cx, cy - h), (cx + w, cy - h * 0.3), (cx, cy)], RUBY_LIGHT)
    c.poly([(cx, cy - h), (cx - w * 0.4, cy - h * 0.4), (cx, cy - h * 0.1)], RUBY_SHINE)


def make_decor():
    # Grupo de cristales de rubí (1 u): sustituye al arbusto.
    c = Canvas(1.0)
    pts = []
    for i in range(10):
        a = i * math.pi / 5
        r = 46 if i % 2 == 0 else 38
        pts.append((64 + r * math.cos(a), 70 + r * 0.7 * math.sin(a)))
    c.poly(pts, STONE, INK, 3)
    gem(c, 44, 60, 26, 14)
    gem(c, 80, 54, 34, 16)
    gem(c, 64, 80, 20, 12)
    c.save("Decor_RubyCluster.png")

    # Seta roja (0,5 u)
    c = Canvas(0.5)
    c.rrect(26, 30, 38, 54, 4, CREAM, INK, 2)
    c.d.pieslice([*c.p(10, 12), *c.p(54, 48)], 180, 360, fill=INK)
    c.d.pieslice([*c.p(13, 15), *c.p(51, 45)], 180, 360, fill=RUBY)
    for (x, y, r) in [(24, 24, 3.5), (38, 21, 3), (44, 28, 2.5)]:
        c.circle(x, y, r, CREAM)
    c.save("Decor_Mushroom.png")

    # Gema suelta (0,5 u)
    c = Canvas(0.5)
    gem(c, 32, 32, 20, 14)
    c.save("Decor_Gem.png")

    # Piedras (0,5 u)
    c = Canvas(0.5)
    c.circle(24, 38, 11, STONE, INK, 2)
    c.circle(42, 30, 8, STONE, INK, 2)
    c.circle(21, 34, 4, STONE_LIGHT)
    c.circle(40, 27, 3, STONE_LIGHT)
    c.save("Decor_Pebble.png")

    # Destello (0,5 u)
    c = Canvas(0.5)
    c.poly([(32, 8), (37, 27), (56, 32), (37, 37), (32, 56), (27, 37), (8, 32), (27, 27)], RUBY_LIGHT, INK, 2)
    c.circle(32, 32, 5, WHITE)
    c.save("Decor_Spark.png")


if __name__ == "__main__":
    make_floor()
    make_walls()
    make_glass()
    make_orb()
    make_decor()
    make_conveyor()
    print("Sprites carmesí generados en", os.path.normpath(OUT))
