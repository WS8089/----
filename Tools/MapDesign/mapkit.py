"""Rendering and validation helpers for the BearPi Tilt Maze co-op level pack.

The kit mirrors the scene builder conventions:
  * 1.75 m grid, walls are single cells, the ball occupies one cell.
  * A level is an ASCII grid plus a small gadget table.
  * 'S' spawn, 'G' goal, '#' wall, '.' floor, ' ' drop, I/W/P terrain,
    M movable wall, m its pocket, C crate home, B pressure plate,
    E panel door, D timed lift gate, T sweeper.

The renderer is deliberately schematic: it explains the puzzle, it is not a
screenshot of the Unity scene. Colours are sampled from Assets/Art/Materials.
"""

from __future__ import annotations

import os

from PIL import Image, ImageDraw, ImageFont

FONT_DIR = r"C:\Windows\Fonts"
CELL = 84
DOT = "\u00b7"
BULLET = "\u25cf"
HOLLOW = "\u25cb"

COLORS = {
    "bg": "#0D1724",
    "panel": "#101F2E",
    "floor": "#5B7883",
    "floor2": "#607D89",
    "wall": "#1F333F",
    "cap": "#3E5A69",
    "wall_edge": "#0F1B23",
    "amber": "#FFAF51",
    "amber_dim": "#8A5C2C",
    "mint": "#64F4BB",
    "mint_dim": "#2C6E58",
    "coral": "#FA6F53",
    "ice": "#78D8EC",
    "water": "#277DCA",
    "wet": "#906CBC",
    "ink": "#E8F1F6",
    "muted": "#8FA6B2",
    "line": "#2E4959",
    "void": "#060D16",
}


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    name = "msyhbd.ttc" if bold else "msyh.ttc"
    return ImageFont.truetype(os.path.join(FONT_DIR, name), size)


class Grid:
    def __init__(self, width: int, height: int):
        self.w = width
        self.h = height
        self.c = [
            ["#" if x in (0, width - 1) or y in (0, height - 1) else "." for x in range(width)]
            for y in range(height)
        ]

    def set(self, x: int, y: int, ch: str) -> None:
        self.c[y][x] = ch

    def wall(self, x: int, y: int) -> None:
        self.set(x, y, "#")

    def floor(self, x: int, y: int) -> None:
        self.set(x, y, ".")

    def void(self, x: int, y: int) -> None:
        self.set(x, y, " ")

    def get(self, x: int, y: int) -> str:
        return self.c[y][x]

    def rows(self) -> list[str]:
        return ["".join(row) for row in self.c]

    def text(self) -> str:
        return "\n".join(self.rows())


def reachable(rows: list[str], blockers: set[tuple[int, int]], start: tuple[int, int]) -> set[tuple[int, int]]:
    h = len(rows)
    w = len(rows[0])
    seen = {start}
    queue = [start]
    while queue:
        x, y = queue.pop(0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if not (0 <= nx < w and 0 <= ny < h):
                continue
            if (nx, ny) in seen or (nx, ny) in blockers:
                continue
            if rows[ny][nx] in "# ":
                continue
            seen.add((nx, ny))
            queue.append((nx, ny))
    return seen


class Level:
    def __init__(self, ident: str, title: str, cn: str, tagline: str, difficulty: int):
        self.id = ident
        self.title = title
        self.cn = cn
        self.tagline = tagline
        self.difficulty = difficulty
        self.grid: Grid | None = None
        self.route: list[tuple[int, int]] = []
        self.beats: list[tuple[tuple[int, int], str]] = []
        self.walls: list[dict] = []
        self.crates: list[dict] = []
        self.doors: list[dict] = []

    @property
    def rows(self) -> list[str]:
        assert self.grid is not None
        return self.grid.rows()

    def start(self) -> tuple[int, int]:
        for y, row in enumerate(self.rows):
            for x, ch in enumerate(row):
                if ch == "S":
                    return x, y
        raise ValueError(f"{self.id}: no spawn")

    def goal(self) -> tuple[int, int]:
        for y, row in enumerate(self.rows):
            for x, ch in enumerate(row):
                if ch == "G":
                    return x, y
        raise ValueError(f"{self.id}: no goal")

    def wall(self, x: int, y: int, mx: int, my: int, axis: str, spring: bool,
             rail: bool = False) -> None:
        self.walls.append({"cell": (x, y), "moved": (mx, my), "axis": axis,
                           "spring": spring, "rail": rail})
        self.grid.set(x, y, "M")
        if self.grid.get(mx, my) == ".":
            self.grid.set(mx, my, "m")

    def crate(self, hx: int, hy: int, bx: int, by: int, axis: str, link: int = 0) -> None:
        self.crates.append({"home": (hx, hy), "plate": (bx, by), "axis": axis, "link": link})
        self.grid.set(hx, hy, "C")
        self.grid.set(bx, by, "B")

    def door(self, x: int, y: int, link: int, along_z: bool = False) -> None:
        self.doors.append({"cell": (x, y), "link": link, "along_z": along_z})
        self.grid.set(x, y, "E")

    def blocked(self, solved: bool) -> set[tuple[int, int]]:
        cells: set[tuple[int, int]] = set()
        for wall in self.walls:
            cells.add(wall["moved"] if solved else wall["cell"])
        for crate in self.crates:
            cells.add(crate["plate"] if solved else crate["home"])
        if not solved:
            cells.update(door["cell"] for door in self.doors)
        return cells

    def validate(self) -> list[str]:
        errors: list[str] = []
        rows = self.rows
        if len({len(row) for row in rows}) != 1:
            errors.append("rows have different widths")
        if any(ch != "#" for ch in rows[0] + rows[-1]):
            errors.append("top/bottom border is not solid")
        if any(row[0] != "#" or row[-1] != "#" for row in rows):
            errors.append("left/right border is not solid")
        if sum(row.count("S") for row in rows) != 1:
            errors.append("expected exactly one spawn")
        if sum(row.count("G") for row in rows) != 1:
            errors.append("expected exactly one goal")
        for wall in self.walls:
            (x, y), (mx, my) = wall["cell"], wall["moved"]
            if rows[y][x] not in "Mm":
                errors.append(f"wall home {x},{y} has no marker")
            if not (0 <= mx < self.grid.w and 0 <= my < self.grid.h):
                errors.append(f"wall {x},{y} pocket out of bounds")
            elif not wall.get("rail", False) and rows[my][mx] not in ".m":
                errors.append(f"wall {x},{y} pocket {mx},{my} is not floor: {rows[my][mx]!r}")
        for crate in self.crates:
            (hx, hy), (bx, by) = crate["home"], crate["plate"]
            if rows[hy][hx] != "C":
                errors.append("crate home is not marked")
            if rows[by][bx] != "B":
                errors.append("plate is not marked")
            if crate["axis"] == "z" and hx != bx:
                errors.append("crate axis z but home/plate columns differ")
            if crate["axis"] == "x" and hy != by:
                errors.append("crate axis x but home/plate rows differ")
            if abs(hx - bx) + abs(hy - by) != 1:
                errors.append("crate rail must be exactly two adjacent cells")
            for x, y in _line(hx, hy, bx, by):
                if rows[y][x] in "# ":
                    errors.append(f"crate rail crosses {rows[y][x]!r} at {x},{y}")
        for door in self.doors:
            x, y = door["cell"]
            if rows[y][x] != "E":
                errors.append("door cell is not marked")
        if errors:
            return errors

        start = self.start()
        goal = self.goal()
        closed = self.blocked(False)
        opened = self.blocked(True)
        if goal in reachable(rows, closed, start):
            errors.append("goal is reachable without using any gadget")
        if goal not in reachable(rows, opened, start):
            errors.append("goal is not reachable even with every gadget solved")
        if start in closed or goal in closed:
            errors.append("gadget sits on the spawn or goal")
        return errors


def _line(x0: int, y0: int, x1: int, y1: int):
    dx = (x1 > x0) - (x1 < x0)
    dy = (y1 > y0) - (y1 < y0)
    x, y = x0, y0
    while True:
        yield x, y
        if x == x1 and y == y1:
            return
        if x != x1:
            x += dx
        if y != y1:
            y += dy


def _arrow(draw: ImageDraw.ImageDraw, p0, p1, color, width=4, size=11):
    draw.line([p0, p1], fill=color, width=width)
    vx, vy = p1[0] - p0[0], p1[1] - p0[1]
    length = max((vx * vx + vy * vy) ** 0.5, 1)
    ux, uy = vx / length, vy / length
    left = (p1[0] - ux * size - uy * size * 0.55, p1[1] - uy * size + ux * size * 0.55)
    right = (p1[0] - ux * size + uy * size * 0.55, p1[1] - uy * size - ux * size * 0.55)
    draw.polygon([p1, left, right], fill=color)


def _dashed_polyline(draw, points, color, width=4, dash=12, gap=8):
    for p0, p1 in zip(points, points[1:]):
        vx, vy = p1[0] - p0[0], p1[1] - p0[1]
        length = max((vx * vx + vy * vy) ** 0.5, 1)
        ux, uy = vx / length, vy / length
        t = 0.0
        while t < length - 1:
            end = min(t + dash, length)
            draw.line(
                [(p0[0] + ux * t, p0[1] + uy * t), (p0[0] + ux * end, p0[1] + uy * end)],
                fill=color,
                width=width,
            )
            t = end + gap


def _tile(draw, x, y, ox, oy, ch, level: Level):
    px = ox + x * CELL
    py = oy + y * CELL
    box = (px + 2, py + 2, px + CELL - 2, py + CELL - 2)
    if ch == "#":
        draw.rectangle(box, fill=COLORS["wall_edge"])
        draw.rectangle((px + 3, py + 3, px + CELL - 3, py + CELL - 7), fill=COLORS["wall"])
        draw.rectangle((px + 7, py + 7, px + CELL - 7, py + CELL - 11), fill="#27404F")
        draw.rectangle((px + 3, py + 3, px + CELL - 3, py + 13), fill=COLORS["cap"])
        draw.line((px + 3, py + CELL - 3, px + CELL - 3, py + CELL - 3), fill="#0C161D", width=2)
        return
    if ch == " ":
        draw.rectangle(box, fill=COLORS["void"])
        for i in range(-CELL, CELL, 18):
            draw.line([(px + i, py + CELL), (px + i + CELL, py)], fill="#0A1520", width=2)
        draw.rectangle(box, outline=COLORS["amber_dim"], width=2)
        return

    if ch == "I":
        fill = COLORS["ice"]
    elif ch == "W":
        fill = COLORS["water"]
    elif ch == "P":
        fill = COLORS["wet"]
    else:
        fill = COLORS["floor"] if (x + y) % 2 == 0 else COLORS["floor2"]
    draw.rectangle(box, fill=fill)
    draw.rectangle(box, outline="#33505F", width=1)

    cx, cy = px + CELL // 2, py + CELL // 2

    if ch == "I":
        for dx, dy, r in ((-18, -14, 5), (12, 8, 4), (4, -24, 3)):
            draw.ellipse((cx + dx - r, cy + dy - r, cx + dx + r, cy + dy + r),
                         outline="#E8FBFF", width=2)
    elif ch == "W":
        for dy in (-16, 2, 20):
            draw.arc((cx - 22, cy + dy - 9, cx + 22, cy + dy + 9), 200, 340,
                     fill="#A8D8FF", width=2)
    elif ch == "P":
        for dx, dy in ((-16, -14), (14, -4), (-6, 16)):
            draw.ellipse((cx + dx - 3, cy + dy - 3, cx + dx + 3, cy + dy + 3),
                         fill="#D4C0F0")


def _pockets(draw, level: Level, ox, oy):
    for wall in level.walls:
        x, y = wall["moved"]
        px = ox + x * CELL
        py = oy + y * CELL
        _dash_rect(draw, (px + 10, py + 10, px + CELL - 10, py + CELL - 10), COLORS["mint"], 3)
        _arrow(draw, (ox + wall["cell"][0] * CELL + CELL // 2, oy + wall["cell"][1] * CELL + CELL // 2),
               (px + CELL // 2, py + CELL // 2), COLORS["mint"], width=3, size=9)


def _dash_rect(draw, box, color, width=3, dash=8, gap=6):
    x0, y0, x1, y1 = box
    for (ax, ay, bx, by) in ((x0, y0, x1, y0), (x0, y1, x1, y1), (x0, y0, x0, y1), (x1, y0, x1, y1)):
        length = max(abs(bx - ax), abs(by - ay))
        ux = (bx - ax) / max(length, 1)
        uy = (by - ay) / max(length, 1)
        t = 0
        while t < length:
            e = min(t + dash, length)
            draw.line((ax + ux * t, ay + uy * t, ax + ux * e, ay + uy * e), fill=color, width=width)
            t = e + gap


def _gadget(draw, level: Level, ox, oy):
    _pockets(draw, level, ox, oy)

    for wall in level.walls:
        x, y = wall["cell"]
        cx = ox + x * CELL + CELL // 2
        cy = oy + y * CELL + CELL // 2
        r = int(CELL * 0.30)
        draw.rounded_rectangle((cx - r, cy - r, cx + r, cy + r), radius=10,
                               fill="#334E5D", outline=COLORS["amber"], width=3)
        draw.rounded_rectangle((cx - r + 6, cy - r + 6, cx + r - 6, cy + r - 6), radius=6,
                               fill=COLORS["amber_dim"], outline=None)
        if wall["spring"]:
            draw.text((cx, cy), "R", font=font(16, True), fill=COLORS["ink"], anchor="mm")

    for crate in level.crates:
        hx, hy = crate["home"]
        cx = ox + hx * CELL + CELL // 2
        cy = oy + hy * CELL + CELL // 2
        r = int(CELL * 0.31)
        draw.rounded_rectangle((cx - r, cy - r, cx + r, cy + r), radius=10,
                               fill="#172832", outline=COLORS["amber"], width=3)
        draw.line((cx - r + 11, cy - r + 11, cx + r - 11, cy + r - 11), fill=COLORS["amber"], width=3)
        draw.line((cx + r - 11, cy - r + 11, cx - r + 11, cy + r - 11), fill=COLORS["amber"], width=3)

    for crate in level.crates:
        bx, by = crate["plate"]
        cx = ox + bx * CELL + CELL // 2
        cy = oy + by * CELL + CELL // 2
        r = int(CELL * 0.31)
        draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill="#14242F",
                     outline=COLORS["mint"], width=3)
        draw.ellipse((cx - r + 7, cy - r + 7, cx + r - 7, cy + r - 7),
                     outline=COLORS["mint_dim"], width=2)

    for door in level.doors:
        x, y = door["cell"]
        px = ox + x * CELL
        py = oy + y * CELL
        draw.rectangle((px + 7, py + 7, px + CELL - 7, py + CELL - 7),
                       fill="#1B303C", outline=COLORS["amber"], width=3)
        for i in range(4):
            xx = px + 16 + i * 14
            draw.line((xx, py + 14, xx, py + CELL - 14), fill=COLORS["amber_dim"], width=3)
        draw.text((px + CELL // 2, py + 16), "E", font=font(15, True),
                  fill=COLORS["amber"], anchor="mm")


def _markers(draw, level: Level, ox, oy):
    for y, row in enumerate(level.rows):
        for x, ch in enumerate(row):
            cx = ox + x * CELL + CELL // 2
            cy = oy + y * CELL + CELL // 2
            if ch == "S":
                r = 24
                draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=COLORS["amber"],
                             outline="#FFD9A8", width=3)
                draw.text((cx, cy - 1), "S", font=font(22, True), fill="#172832", anchor="mm")
            elif ch == "G":
                for r, w in ((30, 3), (20, 3), (10, 0)):
                    if w:
                        draw.ellipse((cx - r, cy - r, cx + r, cy + r),
                                     outline=COLORS["mint"], width=w)
                    else:
                        draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=COLORS["mint"])
            elif ch in ("D", "d"):
                draw.rectangle((cx - 26, cy - 6, cx + 26, cy + 22), fill=COLORS["amber_dim"])
                draw.line((cx - 26, cy - 8, cx + 26, cy - 8), fill=COLORS["amber"], width=5)
                draw.line((cx - 18, cy - 34, cx - 18, cy - 8), fill=COLORS["amber"], width=3)
                draw.line((cx + 18, cy - 34, cx + 18, cy - 8), fill=COLORS["amber"], width=3)
            elif ch == "T":
                draw.ellipse((cx - 24, cy - 24, cx + 24, cy + 24),
                             outline=COLORS["coral"], width=3)
                draw.line((cx - 30, cy, cx + 30, cy), fill=COLORS["coral"], width=5)
                draw.line((cx, cy - 12, cx, cy + 14), fill=COLORS["coral"], width=5)


def _route(draw, level: Level, ox, oy):
    if not level.route:
        return
    points = [(ox + x * CELL + CELL // 2, oy + y * CELL + CELL // 2) for x, y in level.route]
    _dashed_polyline(draw, points, "#E4F4FF", width=3, dash=10, gap=7)
    for p0, p1 in zip(points, points[1:]):
        _arrow(draw, p0, p1, "#E4F4FF", width=3, size=9)


def _beats(draw, level: Level, ox, oy):
    for (x, y), label in level.beats:
        cx = ox + x * CELL + CELL - 18
        cy = oy + y * CELL + 18
        r = 13
        draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=COLORS["bg"],
                     outline=COLORS["amber"], width=2)
        draw.text((cx, cy - 1), label, font=font(12, True), fill=COLORS["amber"], anchor="mm")


def _legend(draw, ox, oy, width):
    items = [
        ("#1F333F", "WALL"),
        (COLORS["floor"], "FLOOR"),
        (COLORS["ice"], "ICE"),
        (COLORS["water"], "WATER"),
        (COLORS["wet"], "WET"),
        ("#060D16", "DROP"),
        (COLORS["amber"], "SPAWN"),
        (COLORS["mint"], "GOAL"),
        (COLORS["amber_dim"], "SLIDE WALL"),
        (COLORS["mint_dim"], "POCKET"),
        ("#172832", "CRATE"),
        (COLORS["mint"], "PLATE"),
        (COLORS["amber"], "DOOR"),
        (COLORS["amber"], "TIMED GATE"),
        (COLORS["coral"], "SWEEPER"),
    ]
    per_row = 8
    col_w = width // per_row
    row_h = 30
    for i, (color, label) in enumerate(items):
        row, col = divmod(i, per_row)
        x = ox + col * col_w
        y = oy + row * row_h
        draw.rounded_rectangle((x, y, x + 18, y + 18), radius=4, fill=color,
                               outline=COLORS["line"], width=1)
        draw.text((x + 25, y + 9), label, font=font(11), fill=COLORS["muted"], anchor="lm")


def render(level: Level, path: str) -> None:
    rows = level.rows
    h, w = len(rows), len(rows[0])
    margin_x = 76
    top = 148
    board_w = w * CELL
    board_h = h * CELL
    width = board_w + margin_x * 2
    height = top + board_h + 190
    image = Image.new("RGB", (width, height), COLORS["bg"])
    draw = ImageDraw.Draw(image)

    draw.rectangle((0, 0, width, 118), fill=COLORS["panel"])
    draw.text((margin_x, 30), f"MAP {level.id}  {DOT}  {level.title}", font=font(34, True),
              fill=COLORS["ink"])
    draw.text((margin_x, 76), level.tagline, font=font(17), fill=COLORS["muted"])

    dots = BULLET * level.difficulty + HOLLOW * (5 - level.difficulty)
    draw.text((width - margin_x, 40), dots, font=font(20), fill=COLORS["amber"], anchor="ra")
    draw.text((width - margin_x, 74), level.cn, font=font(17), fill=COLORS["mint"], anchor="ra")

    ox = margin_x
    oy = top
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            _tile(draw, x, y, ox, oy, ch, level)

    _route(draw, level, ox, oy)
    _gadget(draw, level, ox, oy)
    _markers(draw, level, ox, oy)
    _beats(draw, level, ox, oy)

    _legend(draw, margin_x, oy + board_h + 26, board_w)
    draw.text((margin_x, height - 42),
              f"BearPi Tilt Maze {DOT} co-op level pack {DOT} 1 cell = 1.75 m {DOT} tilt 13 deg",
              font=font(12), fill="#5C7280")
    draw.text((margin_x, height - 24),
              "R = spring return (hold the tilt)   "
              f"{DOT}   mint dashes = travel pocket   {DOT}   numbered dots = co-op beats",
              font=font(12), fill="#5C7280")
    image.save(path)
