"""Genera los sprites de los peligros comunes a todos los temas, con el estilo de generate_vector_art.py.

Uso:  python Tools/generate_hazard_art.py
Escribe PNG en Assets/Art/Vector; no toca los sprites existentes. Requiere Pillow.

  RotatingBar.png   barra giratoria (casillas R y L): 3 x 0,5 u, barrera de rayas con eje central.
                    La colisión (LevelBuilder) mide 2,9 x 0,3 u: la parte visible es la que choca.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from generate_vector_art import Canvas, INK, WHITE, RED, YELLOW, OUT  # noqa: E402

STEEL = (150, 158, 176)
STEEL_LIGHT = (196, 204, 220)


def make_rotating_bar():
    c = Canvas(3.0, 0.5)              # 384 x 64 px
    cx, cy = c.w / 2, c.h / 2
    half_len, half_w = 186, 19        # 2,9 x 0,3 u con el contorno incluido
    outline = 4
    c.rrect(cx - half_len + outline, cy - half_w + outline, cx + half_len - outline, cy + half_w - outline,
            half_w - outline, WHITE, INK, outline)
    # Rayas rojas en diagonal (dentro del cuerpo, sin tocar el contorno)
    x0, x1 = cx - half_len + outline + 6, cx + half_len - outline - 6
    y0, y1 = cy - half_w + outline, cy + half_w - outline
    x = x0
    while x < x1:
        pts = [(x, y1), (x + 14, y0), (min(x + 30, x1), y0), (min(x + 16, x1), y1)]
        c.poly(pts, RED)
        x += 34
    # Puntas amarillas
    for sign in (-1, 1):
        tip = cx + sign * (half_len - outline - 14)
        c.circle(tip, cy, half_w - outline - 2, YELLOW)
    # Eje central
    c.circle(cx, cy, 24, STEEL, INK, 4)
    c.circle(cx, cy, 12, STEEL_LIGHT, INK, 3)
    c.circle(cx - 4, cy - 4, 4, WHITE)
    c.save("RotatingBar.png")


if __name__ == "__main__":
    make_rotating_bar()
    print("Sprites de peligros generados en", os.path.normpath(OUT))
