"""Genera los sprites del tema marino (@theme marine) con el mismo estilo que generate_vector_art.py.

Uso:  python Tools/generate_marine_art.py
Escribe PNG en Assets/Art/Vector con sufijo/prefijo marino; no toca los sprites existentes.
Reutiliza el lienzo y la paleta de generate_vector_art.py. Requiere Pillow.

  Floor_Sand.png              suelo transitable: arena clara (contrasta con el helicóptero azul)
  Tile_Reef.png (+ 4 Diag)    pared: agua turquesa de arrecife con corales y rocas
  Obstacle_Buoy.png           obstáculo redondo (sustituye al barril, misma colisión)
  Decor_Coral.png             adorno grande (sustituye al arbusto)
  Decor_Starfish/Shell/Seaweed/Bubbles.png   adornos pequeños (sustituyen a las flores)
"""
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_vector_art import Canvas, INK, WHITE, RED, YELLOW, OUT, SS  # noqa: E402

# Paleta marina
SAND = (247, 226, 168)
SAND_EDGE = (234, 206, 140)
SAND_DOT = (222, 190, 120)
SEA = (56, 184, 196)          # también es el color de fondo de la cámara (LevelBuilder)
SEA_DARK = (36, 150, 170)
SEA_LIGHT = (130, 222, 226)
CORAL_PINK = (245, 112, 140)
CORAL_ORANGE = (255, 150, 80)
ROCK = (92, 120, 140)
ROCK_LIGHT = (130, 158, 176)
WEED = (70, 170, 90)
WEED_LIGHT = (120, 205, 110)
SHELL = (255, 214, 190)
STAR = (255, 128, 70)


# ------------------------------------------------------------------ suelo y paredes
def make_floor():
    # Baldosa de arena de 1 u, sin costuras: ondas y granos no tocan los bordes.
    c = Canvas(1.0)
    c.rrect(0, 0, 128, 128, 0, SAND)
    for y in (30, 70, 108):
        c.line([(14, y), (34, y - 6), (54, y), (74, y - 6), (94, y), (114, y - 6)], SAND_EDGE, 4)
    for (x, y) in [(22, 50), (60, 18), (100, 46), (40, 92), (86, 86), (108, 118), (16, 118)]:
        c.circle(x, y, 2.5, SAND_DOT)
    c.save("Floor_Sand.png")


def reef_canvas():
    # Textura de 0,5 u sin costuras (los adornos no tocan los bordes).
    c = Canvas(0.5)
    c.rrect(0, 0, 64, 64, 0, SEA)
    # Destellos del agua
    c.line([(8, 12), (14, 9), (20, 12)], SEA_LIGHT, 3)
    c.line([(40, 54), (46, 51), (52, 54)], SEA_LIGHT, 3)
    # Roca y corales pequeños
    c.circle(44, 20, 9, SEA_DARK)
    c.circle(44, 18, 9, ROCK)
    c.circle(41, 15, 3.5, ROCK_LIGHT)
    for (x, y, r, col) in [(16, 40, 6, CORAL_PINK), (26, 48, 4, CORAL_ORANGE), (12, 52, 3.5, CORAL_ORANGE)]:
        c.circle(x, y + 2, r, SEA_DARK)
        c.circle(x, y, r, col)
    return c


def make_walls():
    reef_canvas().save("Tile_Reef.png")
    s = 64
    triangles = {  # esquina que ocupa la pared (igual que los setos)
        "NW": [(0, 0), (s, 0), (0, s)],
        "NE": [(0, 0), (s, 0), (s, s)],
        "SW": [(0, 0), (0, s), (s, s)],
        "SE": [(s, 0), (s, s), (0, s)],
    }
    for name, tri in triangles.items():
        c = reef_canvas()
        mask = Image.new("L", c.img.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in tri], fill=255)
        c.img = Image.composite(c.img, Image.new("RGBA", c.img.size, (0, 0, 0, 0)), mask)
        c.save(f"Tile_Reef_Diag_{name}.png")


# ------------------------------------------------------------------ obstáculo
def make_buoy():
    # Boya de 1,5 u vista desde arriba. Misma silueta circular que el barril (radio de colisión 0,75 u).
    c = Canvas(1.5)
    w = c.w / 2
    c.circle(w, w, 90, RED, INK, 6)
    # Franjas blancas en cruz
    for a in (0, 90):
        r = math.radians(a)
        dx, dy = math.cos(r), math.sin(r)
        c.line([(w - dx * 86, w - dy * 86), (w + dx * 86, w + dy * 86)], WHITE, 24)
    c.ring(w, w, 90, INK, 6)
    c.circle(w, w, 30, YELLOW, INK, 5)
    c.circle(w - 8, w - 8, 8, WHITE)
    c.save("Obstacle_Buoy.png")


# ------------------------------------------------------------------ decoración
def make_decor():
    # Coral grande (1 u): sustituye al arbusto con flores.
    c = Canvas(1.0)
    blobs = [(34, 52, 24), (64, 38, 26), (94, 52, 24), (48, 82, 22), (82, 82, 22)]
    for (x, y, r) in blobs:
        c.circle(x, y, r + 5, INK)
    for i, (x, y, r) in enumerate(blobs):
        c.circle(x, y, r, CORAL_PINK if i % 2 == 0 else CORAL_ORANGE)
    for (x, y) in [(40, 46), (66, 32), (90, 58), (56, 78), (78, 86)]:
        c.circle(x, y, 5, WHITE, INK, 1.5)
    c.save("Decor_Coral.png")

    # Estrella de mar (0,5 u)
    c = Canvas(0.5)
    w = 32
    pts = []
    for k in range(10):
        a = k * math.pi / 5 - math.pi / 2
        r = 24 if k % 2 == 0 else 10
        pts.append((w + r * math.cos(a), w + r * math.sin(a)))
    c.poly(pts, STAR, INK, 2)
    c.circle(w, w, 4, YELLOW)
    c.save("Decor_Starfish.png")

    # Concha (0,5 u)
    c = Canvas(0.5)
    c.poly([(32, 54), (8, 30), (14, 14), (32, 8), (50, 14), (56, 30)], SHELL, INK, 2)
    for x in (20, 32, 44):
        c.line([(32, 52), (x, 14)], CORAL_ORANGE, 2.5)
    c.save("Decor_Shell.png")

    # Algas (0,5 u)
    c = Canvas(0.5)
    for (x, col) in [(20, WEED), (34, WEED_LIGHT), (46, WEED)]:
        c.line([(x, 58), (x - 5, 44), (x + 5, 30), (x - 3, 14)], INK, 8)
        c.line([(x, 58), (x - 5, 44), (x + 5, 30), (x - 3, 14)], col, 4.5)
    c.save("Decor_Seaweed.png")

    # Burbujas (0,5 u)
    c = Canvas(0.5)
    for (x, y, r) in [(22, 38, 11), (42, 22, 8), (44, 46, 6)]:
        c.circle(x, y, r, SEA_LIGHT, WHITE, 2.5)
        c.circle(x - r * 0.35, y - r * 0.35, r * 0.3, WHITE)
    c.save("Decor_Bubbles.png")


if __name__ == "__main__":
    make_floor()
    make_walls()
    make_buoy()
    make_decor()
    print("Sprites marinos generados en", os.path.normpath(OUT))
