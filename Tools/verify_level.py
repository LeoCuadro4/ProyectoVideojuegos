"""Comprueba que un nivel de Assets/Levels se puede completar.

Simula el helicóptero como en el juego: una barra (cápsula de 1,94 u x 0,24 u) que gira
siempre a 90 grados/s mientras el jugador la mueve a 4 u/s en 8 direcciones. Explora todas
las posiciones alcanzables en cada instante del giro y dice si se llega a la meta.

- Paredes, rombos y barriles no se pueden tocar.
- Los trampolines (T) sí: empujan 0,6 u hacia donde miran e invierten el giro.
- El helicóptero empieza girando en sentido horario, como en el juego.
- Las cintas (> < ^ v) empujan 2,75 u/s según la casilla donde está el centro del helicóptero.
- Las plataformas (M sobre un riel = o !) van y vienen como MovingPlatform: salen hacia la
  derecha o hacia abajo, a @platformspeed u/s, y esperan 0,4 s en cada extremo. Tocarlas es chocar.
- No se simulan las barras giratorias (R L) ni el deslizamiento del hielo (I).

Hace tres pruebas:
  1. exacta;
  2. con 0,25 u de margen de error alrededor de la barra (cómodo para una persona);
  3. con ese mismo margen sin tocar ningún trampolín: si así es imposible, los trampolines
     son necesarios para pasar con comodidad.

Uso:
    python Tools/verify_level.py Assets/Levels/Level02.txt [--png vista.png]

No necesita librerías externas (Pillow solo para --png).
"""
import math
import sys

CELL = 0.5          # tamaño de una casilla del mapa (u)
RES = 0.05          # resolución de la simulación (u)
SUB = round(CELL / RES)
SPEED = 4.0         # u/s  (PlayerMovement.moveSpeed)
TURN = 90.0         # grados/s (HelicopterRotation.rotationSpeed)
DT = 0.05           # s por paso -> 0,2 u y 4,5 grados por paso
HALF_SEGMENT = 0.85 # mitad del eje de la cápsula (1,94 / 2 - 0,12)
RADIUS = 0.12       # radio de la cápsula
MARGIN = 0.06       # holgura extra: cubre lo que pasa entre dos pasos de la simulación
BOUNCE = 0.6        # Trampoline.bounceDistance
COOLDOWN = 6        # pasos tras un rebote en los que los trampolines no actúan (0,3 s)
FLOOR = set(".SGDOTM=!IRL<>^v")  # las plataformas y las cintas se añaden aparte; hielo (I) y barras (R L) no se simulan
BELT_SPEED = 2.75   # ConveyorZone.speed (u/s)
BELTS = {">": (1, 0), "<": (-1, 0), "^": (0, -1), "v": (0, 1)}   # y hacia abajo
PLATFORM_PAUSE = 0.4
MAX_TIME = 90.0     # con piezas móviles no hay estado fijo: se explora hasta este tiempo
CLOCKWISE = -1      # en la simulación (y hacia abajo) +1 es antihorario en pantalla


# ------------------------------------------------------------------ lectura

def load_level(path):
    with open(path, encoding="utf-8") as f:
        lines = [l.rstrip("\n").rstrip() for l in f if l.strip() and not l.lstrip().startswith(";")]
    directives = [l.strip() for l in lines if l.lstrip().startswith("@")]
    rows = [l for l in lines if not l.lstrip().startswith("@")]
    cols = max(len(l) for l in rows)
    return [l.ljust(cols, "#") for l in rows], directives


def point(token):
    x, y = token.split(",")
    return float(x), float(y)


def polar(cx, cy, degrees, radius):
    a = math.radians(degrees)
    return cx + radius * math.cos(a), cy + radius * math.sin(a)


def circle(cx, cy, radius, segments=36):
    return [polar(cx, cy, i * 360 / segments, radius) for i in range(segments)]


def parse_shapes(directives):
    """Igual que LevelShapes.cs: polígonos de seto y trampolines (centro, hacia dónde mira, largo)."""
    walls, springs = [], []
    for line in directives:
        parts = line.split()
        kind = parts[0].lower()
        if kind == "@poly":
            walls.append([point(p) for p in parts[1:]])
        elif kind == "@pillar":
            x, y = point(parts[1])
            walls.append(circle(x, y, float(parts[2])))
        elif kind == "@curve":
            x, y = point(parts[1])
            r, w, a0, a1 = map(float, parts[2:6])
            t = float(parts[6]) if len(parts) > 6 else 1.5
            walls.append(circle(x, y, r - w / 2))
            steps = max(2, math.ceil(abs(a1 - a0) / 6))
            outer = [polar(x, y, a0 + (a1 - a0) * i / steps, r + w / 2 + t) for i in range(steps + 1)]
            inner = [polar(x, y, a0 + (a1 - a0) * i / steps, r + w / 2) for i in range(steps, -1, -1)]
            walls.append(outer + inner)
        elif kind == "@spring":
            (x1, y1), (x2, y2) = point(parts[1]), point(parts[2])
            length = math.hypot(x2 - x1, y2 - y1)
            dx, dy = (x2 - x1) / length, (y2 - y1) / length
            facing = (dy, -dx)   # izquierda en pantalla (y hacia abajo)
            center = ((x1 + x2) / 2 + facing[0] * 0.25, (y1 + y2) / 2 + facing[1] * 0.25)
            springs.append((center, facing, length))
        # Otras directivas (@theme, @barspeed, @platformspeed...) no cambian la geometría.
    return walls, springs


# ------------------------------------------------------------------ mapa de bits

def corner(grid, c, r):
    rows, cols = len(grid), len(grid[0])

    def floor(cc, rr):
        return 0 <= rr < rows and 0 <= cc < cols and grid[rr][cc] in FLOOR

    n, s, e, w = floor(c, r - 1), floor(c, r + 1), floor(c + 1, r), floor(c - 1, r)
    if e and s and not n and not w and floor(c + 1, r + 1): return "NW"
    if w and s and not n and not e and floor(c - 1, r + 1): return "NE"
    if e and n and not s and not w and floor(c + 1, r - 1): return "SW"
    if w and n and not s and not e and floor(c - 1, r - 1): return "SE"
    return None


def raster_polygon(occ, poly, W, H):
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    for iy in range(max(0, int(min(ys) / RES)), min(H, int(max(ys) / RES) + 2)):
        y = (iy + 0.5) * RES
        # cortes de la fila con los lados (regla par-impar)
        cuts = []
        for (x1, y1), (x2, y2) in zip(poly, poly[1:] + poly[:1]):
            if (y1 <= y) != (y2 <= y):
                cuts.append(x1 + (y - y1) * (x2 - x1) / (y2 - y1))
        cuts.sort()
        for a, b in zip(cuts[0::2], cuts[1::2]):
            for ix in range(max(0, math.ceil(a / RES - 0.5)), min(W, math.floor(b / RES - 0.5) + 1)):
                occ[iy] |= 1 << ix


def build_occupancy(grid, directives):
    rows, cols = len(grid), len(grid[0])
    H, W = rows * SUB, cols * SUB
    occ = [0] * H
    springs = []   # (mapa de bits, empuje en celdas de simulación)

    for r in range(rows):
        for c in range(cols):
            ch = grid[r][c]
            if ch in FLOOR:
                continue
            kind = corner(grid, c, r)
            for sy in range(SUB):
                for sx in range(SUB):
                    u, v = (sx + 0.5) / SUB, (sy + 0.5) / SUB   # v crece hacia abajo
                    if kind == "NW" and u + v > 1: continue
                    if kind == "NE" and u < v: continue
                    if kind == "SW" and u > v: continue
                    if kind == "SE" and u + v < 1: continue
                    occ[r * SUB + sy] |= 1 << (c * SUB + sx)

    def floor(cc, rr):
        return 0 <= rr < rows and 0 <= cc < cols and grid[rr][cc] in FLOOR

    for r in range(rows):
        for c in range(cols):
            ch = grid[r][c]
            cx, cy = (c + 0.5) * CELL, (r + 0.5) * CELL
            if ch in "DO":
                shape = [(cx, cy - 0.92), (cx + 0.92, cy), (cx, cy + 0.92), (cx - 0.92, cy)] if ch == "D" \
                    else circle(cx, cy, 0.75)
                raster_polygon(occ, shape, W, H)
            elif ch == "T":
                # Mira hacia el lado contrario a la pared, como en LevelBuilder.
                for wx, wy in ((0, 1), (0, -1), (-1, 0), (1, 0)):
                    if not floor(c + wx, r + wy):
                        bits = [0] * H
                        raster_polygon(bits, [(c * CELL, r * CELL), ((c + 1) * CELL, r * CELL),
                                              ((c + 1) * CELL, (r + 1) * CELL), (c * CELL, (r + 1) * CELL)], W, H)
                        springs.append((bits, (-wx, -wy)))
                        break

    walls, free_springs = parse_shapes(directives)
    for poly in walls:
        raster_polygon(occ, poly, W, H)
    for (cx, cy), (fx, fy), length in free_springs:
        tx, ty = -fy, fx   # a lo largo del trampolín
        hl, ht = length / 2, 0.25
        corners = [(cx + tx * a * hl + fx * b * ht, cy + ty * a * hl + fy * b * ht)
                   for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        bits = [0] * H
        raster_polygon(bits, corners, W, H)
        springs.append((bits, (fx, fy)))

    springs = [(bits, (round(fx * BOUNCE / RES), round(fy * BOUNCE / RES))) for bits, (fx, fy) in springs]
    return occ, springs, W, H


def shift(rows, dx, dy, W, mask):
    """Desplaza el mapa de bits dx columnas y dy filas (lo que sale se pierde)."""
    H = len(rows)
    out = [0] * H
    for y in range(H):
        sy = y - dy
        if 0 <= sy < H and rows[sy]:
            v = rows[sy]
            out[y] = ((v << dx) if dx >= 0 else (v >> -dx)) & mask
    return out


def orr(a, b):
    return [x | y for x, y in zip(a, b)]


def dilate(rows, radius_cells, W, mask):
    out = list(rows)
    rc = int(math.ceil(radius_cells))
    for dy in range(-rc, rc + 1):
        for dx in range(-rc, rc + 1):
            if (dx, dy) != (0, 0) and dx * dx + dy * dy <= radius_cells * radius_cells:
                out = orr(out, shift(rows, dx, dy, W, mask))
    return out


def blocked_by_phase(occ, W, H, phases, margin, border=True):
    """Para cada ángulo del giro, las posiciones del centro en las que la barra toca 'occ'."""
    mask = (1 << W) - 1
    if border:   # fuera del mapa también es pared
        occ = orr(occ, [mask if y in (0, H - 1) else (1 | (1 << (W - 1))) for y in range(H)])
    inflated = dilate(occ, (RADIUS + margin) / RES, W, mask)
    samples = int(math.ceil(2 * HALF_SEGMENT / RES))
    result = []
    for k in range(phases):
        angle = math.radians(k * TURN * DT)
        bx, by = math.sin(angle), math.cos(angle)   # empieza vertical, como el prefab
        offsets = {(round((-HALF_SEGMENT + 2 * HALF_SEGMENT * j / samples) * bx / RES),
                    round((-HALF_SEGMENT + 2 * HALF_SEGMENT * j / samples) * by / RES)) for j in range(samples + 1)}
        blocked = [0] * H
        for ox, oy in offsets:
            blocked = orr(blocked, shift(inflated, -ox, -oy, W, mask))
        result.append(blocked)
    return result


# ------------------------------------------------------------------ piezas móviles

def directive(directives, name, default):
    for line in directives:
        parts = line.split()
        if parts[0].lower() == "@" + name and len(parts) > 1:
            return float(parts[1])
    return default


def build_belts(grid, H):
    """Mapa de bits de cada dirección de cinta."""
    belts = {}
    full = (1 << SUB) - 1
    for r, line in enumerate(grid):
        for c, ch in enumerate(line):
            if ch in BELTS:
                rows = belts.setdefault(BELTS[ch], [0] * H)
                for sy in range(SUB):
                    rows[r * SUB + sy] |= full << (c * SUB)
    return belts


def build_platforms(grid, H, speed):
    """Como LevelBuilder.BuildPlatforms: (mapa de bits en su sitio inicial, eje, desplazamiento por paso)."""
    rows, cols = len(grid), len(grid[0])
    at = lambda c, r: grid[r][c] if 0 <= r < rows and 0 <= c < cols else "#"
    used, result = set(), []
    for row in range(rows):
        for col in range(cols):
            if at(col, row) != "M" or (col, row) in used:
                continue
            c1 = col
            while at(c1 + 1, row) == "M": c1 += 1
            r1 = row
            while all(at(c, r1 + 1) == "M" for c in range(col, c1 + 1)): r1 += 1
            used |= {(c, r) for r in range(row, r1 + 1) for c in range(col, c1 + 1)}
            def run(c, r, dc, dr, ch):
                n = 0
                while at(c + dc * (n + 1), r + dr * (n + 1)) == ch: n += 1
                return n
            left = max(run(col, r, -1, 0, "=") for r in range(row, r1 + 1))
            right = max(run(c1, r, 1, 0, "=") for r in range(row, r1 + 1))
            up = max(run(c, row, 0, -1, "!") for c in range(col, c1 + 1))
            down = max(run(c, r1, 0, 1, "!") for c in range(col, c1 + 1))
            horizontal = left + right > 0
            lo, hi = (-left, right) if horizontal else (-up, down)
            # MovingPlatform: sale del centro hacia B (derecha / abajo), con FixedUpdate de 0,02 s
            pos, towards, pause, offsets = 0.0, 1, 0.0, []
            fixed = 0.02
            for i in range(int(MAX_TIME / fixed) + 1):
                if i % round(DT / fixed) == 0:
                    offsets.append(round(pos / RES))
                if pause > 0:
                    pause -= fixed
                    continue
                target = (hi if towards > 0 else lo) * CELL
                step = speed * fixed
                pos = target if abs(target - pos) <= step else pos + step * (1 if target > pos else -1)
                if abs(target - pos) < 0.01:
                    towards, pause = -towards, PLATFORM_PAUSE
            bits = [0] * H
            for r in range(row * SUB, (r1 + 1) * SUB):
                bits[r] = ((1 << ((c1 - col + 1) * SUB)) - 1) << (col * SUB)
            result.append((bits, horizontal, offsets))
    return result


# ------------------------------------------------------------------ búsqueda

def find(grid, ch):
    for r, line in enumerate(grid):
        c = line.find(ch)
        if c >= 0:
            return c, r
    return None


def solve(grid, walls, springs, W, H, platforms=(), belts=None):
    """walls[k]: posiciones prohibidas; springs: [(bloqueo por fase, empuje)];
    platforms: [(bloqueo por fase, horizontal, desplazamientos)]; belts: {empuje: mapa}. Devuelve segundos o None."""
    mask = (1 << W) - 1
    belts = belts or {}
    moving = bool(platforms or belts)
    no_belt = [mask] * H
    for rows in belts.values():
        no_belt = [a & ~b for a, b in zip(no_belt, rows)]
    phases = len(walls)
    step = round(SPEED * DT / RES)
    diag = round(SPEED * DT / RES / math.sqrt(2))
    moves = [(0, 0)] + [(dx * (step if dy == 0 else diag), dy * (step if dx == 0 else diag))
                        for dx in (-1, 0, 1) for dy in (-1, 0, 1) if (dx, dy) != (0, 0)]

    sc, sr = find(grid, "S")
    gc, gr = find(grid, "G")
    sx, sy = int((sc + 0.5) * SUB), int((sr + 0.5) * SUB)
    goal = [0] * H
    half = int(1.2 / RES)   # el disparador de la meta mide 2,4 u
    gx, gy = int((gc + 0.5) * SUB), int((gr + 0.5) * SUB)
    for y in range(gy - half, gy + half):
        if 0 <= y < H:
            goal[y] = (((1 << (2 * half)) - 1) << max(0, gx - half)) & mask

    any_spring = [[0] * H for _ in range(phases)]
    for blocked, _ in springs:
        for k in range(phases):
            any_spring[k] = orr(any_spring[k], blocked[k])

    if walls[0][sy] >> sx & 1:
        return None
    current = {(0, CLOCKWISE, 0): [0] * H}
    current[(0, CLOCKWISE, 0)][sy] = 1 << sx
    seen = {}
    quiet, t = 0, 0
    limit = int(MAX_TIME / DT) if moving else 20000
    while (moving or quiet < 2 * phases) and t < limit and current:
        t += 1
        push = math.floor(BELT_SPEED / RES * DT * t) - math.floor(BELT_SPEED / RES * DT * (t - 1))
        nxt = {}
        for (k, d, cd), rows in current.items():
            nk = (k + d) % phases
            solid = walls[nk]
            for pb, horizontal, offsets in platforms:
                o = offsets[min(t, len(offsets) - 1)]
                solid = orr(solid, shift(pb[nk], o if horizontal else 0, 0 if horizontal else o, W, mask))
            parts = [((0, 0), [a & b for a, b in zip(rows, no_belt)] if belts else rows)]
            parts += [((bx * push, by * push), [a & b for a, b in zip(rows, bm)]) for (bx, by), bm in belts.items()]
            reach = [0] * H
            for (px, py), part in parts:
                if any(part):
                    for dx, dy in moves:
                        reach = orr(reach, shift(part, dx + px, dy + py, W, mask))
            reach = [a & ~b for a, b in zip(reach, solid)]
            if cd > 0:   # recién rebotado: el trampolín no vuelve a actuar todavía
                nxt[(nk, d, cd - 1)] = orr(nxt.get((nk, d, cd - 1), [0] * H), reach)
                continue
            free = [a & ~b for a, b in zip(reach, any_spring[nk])]
            nxt[(nk, d, 0)] = orr(nxt.get((nk, d, 0), [0] * H), free)
            for blocked, (px, py) in springs:
                hit = [a & b for a, b in zip(reach, blocked[nk])]
                if any(hit):
                    pushed = shift(hit, px, py, W, mask)
                    pushed = [a & ~b for a, b in zip(pushed, solid)]
                    key = (nk, -d, COOLDOWN)
                    nxt[key] = orr(nxt.get(key, [0] * H), pushed)
        grew = False
        for key, rows in nxt.items():
            if any(a & b for a, b in zip(rows, goal)):
                return t * DT
            old = seen.get(key, [0] * H)
            if any(a & ~b for a, b in zip(rows, old)):
                grew = True
            seen[key] = orr(old, rows)
        current = {key: rows for key, rows in nxt.items() if any(rows)}
        quiet = 0 if grew else quiet + 1
    return None


def save_png(grid, directives, path):
    from PIL import Image, ImageDraw
    scale = 16
    colors = {"#": (118, 196, 74), ".": (255, 242, 214), "S": (70, 140, 230), "G": (255, 140, 60),
              "T": (235, 70, 60), "D": (74, 46, 32), "O": (214, 150, 90)}
    rows, cols = len(grid), len(grid[0])
    img = Image.new("RGB", (cols * scale, rows * scale))
    draw = ImageDraw.Draw(img)
    for r in range(rows):
        for c in range(cols):
            draw.rectangle([c * scale, r * scale, (c + 1) * scale - 1, (r + 1) * scale - 1],
                           fill=colors.get(grid[r][c], (255, 0, 255)))
    walls, springs = parse_shapes(directives)
    k = scale / CELL
    for poly in walls:
        draw.polygon([(x * k, y * k) for x, y in poly], fill=(98, 170, 60), outline=(74, 46, 32))
    for (cx, cy), (fx, fy), length in springs:
        tx, ty = -fy, fx
        draw.line([((cx - tx * length / 2) * k, (cy - ty * length / 2) * k),
                   ((cx + tx * length / 2) * k, (cy + ty * length / 2) * k)], fill=(235, 70, 60), width=int(k / 2))
    img.save(path)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    grid, directives = load_level(sys.argv[1])
    if "--png" in sys.argv:
        save_png(grid, directives, sys.argv[sys.argv.index("--png") + 1])
    occ, springs, W, H = build_occupancy(grid, directives)
    phases = round(180 / (TURN * DT))
    belts = build_belts(grid, H)
    platforms = build_platforms(grid, H, directive(directives, "platformspeed", 2.0))
    if belts or platforms:
        print(f"  (simula {len(platforms)} plataformas y {sum(1 for l in grid for ch in l if ch in BELTS)} casillas de cinta)")

    ok = True
    for label, margin in (("exacto", MARGIN), ("con margen de error 0,25 u", 0.25)):
        walls = blocked_by_phase(occ, W, H, phases, margin)
        spring_maps = [(blocked_by_phase(bits, W, H, phases, margin, border=False), push) for bits, push in springs]
        plat_maps = [(blocked_by_phase(bits, W, H, phases, margin, border=False), hz, offs) for bits, hz, offs in platforms]
        time = solve(grid, walls, spring_maps, W, H, plat_maps, belts)
        if time is None:
            ok = False
            print(f"  [{label}] IMPOSIBLE: no se llega a la meta")
        else:
            print(f"  [{label}] se puede completar (recorrido perfecto: {time:.1f} s)")

    if springs:
        all_walls = list(occ)
        for bits, _ in springs:
            all_walls = orr(all_walls, bits)
        plat_maps = [(blocked_by_phase(bits, W, H, phases, 0.25, border=False), hz, offs) for bits, hz, offs in platforms]
        time = solve(grid, blocked_by_phase(all_walls, W, H, phases, 0.25), [], W, H, plat_maps, belts)
        if time is None:
            print("  [sin tocar trampolines, margen 0,25 u] imposible: los trampolines son necesarios")
        else:
            print(f"  [sin tocar trampolines, margen 0,25 u] también se puede ({time:.1f} s): los trampolines no son necesarios")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
