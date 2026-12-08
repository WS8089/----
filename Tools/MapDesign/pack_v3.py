"""Co-op level pack v3: five distinct layouts on a 17x13 service-band board.

The playable maze is the inner 13x9. The 1-cell ring between the outer wall
and the maze is a service band for sealed machine rooms (crates/plates) and
wall pockets, so a crate never opens a side path around a door.

Run `python Tools/MapDesign/pack.py` to validate and redraw Docs/LevelPack.
"""

from __future__ import annotations

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from mapkit import Grid, Level, render
from strict import validate as strict_validate

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Docs", "LevelPack")


def blank() -> Grid:
    g = Grid(17, 13)
    for y in range(1, 12):
        for x in range(1, 16):
            g.wall(x, y)
    return g


def carve_h(g: Grid, x0: int, x1: int, y: int) -> None:
    for x in range(min(x0, x1), max(x0, x1) + 1):
        g.floor(x, y)


def carve_v(g: Grid, y0: int, y1: int, x: int) -> None:
    for y in range(min(y0, y1), max(y0, y1) + 1):
        g.floor(x, y)


def room(g: Grid, x0: int, y0: int, x1: int, y1: int) -> None:
    for y in range(min(y0, y1), max(y0, y1) + 1):
        for x in range(min(x0, x1), max(x0, x1) + 1):
            g.floor(x, y)


def level_one() -> Level:
    """Serpentine: four switchbacks across the board."""
    lv = Level("01", "SWITCHBACK", "折返", "四条横向长廊折返；门、墙、限时门分在三个折角上。", 3)
    g = blank()
    lv.grid = g

    carve_h(g, 2, 14, 10)
    carve_v(g, 8, 10, 14)
    carve_h(g, 2, 14, 8)
    carve_v(g, 6, 8, 2)
    carve_h(g, 2, 14, 6)
    carve_v(g, 4, 6, 14)
    carve_h(g, 2, 14, 4)
    carve_v(g, 2, 4, 2)
    carve_h(g, 2, 14, 2)

    g.set(2, 10, "S")
    g.set(14, 2, "G")
    g.set(2, 3, "D")
    g.set(8, 6, "T")
    g.set(6, 4, "I")
    g.floor(10, 5)
    g.void(10, 5)

    # Service-band machine rooms (sealed or dead-end, never a bypass).
    g.floor(1, 5)
    g.floor(1, 6)
    g.floor(15, 7)
    g.floor(15, 8)
    # Wall pocket on the left service band.
    g.floor(1, 8)

    lv.door(14, 9, 0)
    lv.door(2, 7, 1)
    lv.crate(15, 7, 15, 8, "z", 0)
    lv.crate(1, 6, 1, 5, "z", 1)
    lv.wall(2, 8, 1, 8, "x", False)

    lv.route = [(2, 10), (14, 10), (14, 8), (2, 8), (2, 6), (14, 6), (14, 4), (2, 4), (2, 2), (14, 2)]
    lv.beats = [((14, 9), "1"), ((2, 8), "2"), ((2, 7), "3"), ((2, 3), "4")]
    return lv


def level_two() -> Level:
    """Ring: loop around a central goal, two doors in the entrance."""
    lv = Level("02", "RING", "回环", "外圈是回环，终点在中心；两道门串在同一条入口里，绕圈没有用。", 3)
    g = blank()
    lv.grid = g

    carve_h(g, 2, 14, 2)
    carve_h(g, 2, 14, 10)
    carve_v(g, 2, 10, 2)
    carve_v(g, 2, 10, 14)
    room(g, 6, 5, 10, 7)
    carve_v(g, 3, 5, 8)

    g.set(2, 2, "S")
    g.set(8, 6, "G")
    g.set(2, 8, "D")
    g.set(12, 2, "T")
    g.set(11, 10, "I")

    g.floor(1, 5)
    g.floor(1, 6)
    g.floor(15, 5)
    g.floor(15, 6)

    lv.door(8, 3, 0)
    lv.door(8, 4, 1)
    lv.crate(1, 5, 1, 6, "z", 0)
    lv.crate(15, 6, 15, 5, "z", 1)

    lv.route = [(2, 2), (8, 2), (8, 6)]
    lv.beats = [((8, 3), "1"), ((8, 4), "2"), ((2, 8), "3")]
    return lv


def level_three() -> Level:
    """Cross: one vertical spine, two dead-end side arms, a wall and doors."""
    lv = Level("03", "CROSS", "十字", "一条竖井从下到上；左右横臂都是死路，墙和门都压在竖井上。", 4)
    g = blank()
    lv.grid = g

    carve_v(g, 2, 10, 8)
    carve_h(g, 2, 14, 6)

    g.set(8, 10, "S")
    g.set(8, 2, "G")
    g.set(8, 3, "D")
    g.set(4, 6, "T")
    g.set(12, 6, "I")
    g.set(3, 6, "W")
    g.set(13, 6, "W")

    g.floor(1, 3)
    g.floor(1, 4)
    g.floor(15, 3)
    g.floor(15, 4)
    # Sealed pocket for the wall, inside the solid quadrant.
    g.floor(7, 9)

    lv.door(8, 8, 0)
    lv.door(8, 4, 1)
    lv.crate(1, 3, 1, 4, "z", 0)
    lv.crate(15, 4, 15, 3, "z", 1)
    lv.wall(8, 9, 7, 9, "x", False)

    lv.route = [(8, 10), (8, 2)]
    lv.beats = [((8, 9), "1"), ((8, 8), "2"), ((8, 4), "3"), ((8, 3), "4")]
    return lv


def level_four() -> Level:
    """Rooms: three wide halls joined by two doorways."""
    lv = Level("04", "HALLS", "厅堂", "三个大厅，只有两条竖向门洞相连；大厅里可以随便走，但没有绕路。", 4)
    g = blank()
    lv.grid = g

    room(g, 2, 8, 14, 10)
    room(g, 2, 5, 14, 6)
    room(g, 2, 2, 14, 3)
    g.floor(8, 7)
    g.floor(8, 4)

    g.set(2, 10, "S")
    g.set(14, 2, "G")
    g.set(4, 9, "T")
    g.set(12, 5, "I")
    g.set(3, 5, "W")
    g.set(13, 2, "P")

    g.floor(1, 8)
    g.floor(1, 9)
    g.floor(15, 8)
    g.floor(15, 9)

    lv.door(8, 7, 0)
    lv.door(8, 4, 1)
    lv.crate(1, 8, 1, 9, "z", 0)
    lv.crate(15, 9, 15, 8, "z", 1)

    lv.route = [(2, 10), (8, 10), (8, 8), (8, 6), (8, 5), (8, 3), (14, 3), (14, 2)]
    lv.beats = [((8, 7), "1"), ((8, 4), "2"), ((4, 9), "3")]
    return lv


def level_five() -> Level:
    """Spiral: one winding path into the centre; wall, two doors, gate."""
    lv = Level("05", "SPIRAL", "螺旋", "一条螺旋收进中心；墙、两门、限时门依次压在同一条路上。", 5)
    g = blank()
    lv.grid = g

    carve_h(g, 2, 14, 10)
    carve_v(g, 2, 10, 14)
    carve_h(g, 4, 14, 2)
    carve_v(g, 2, 8, 4)
    carve_h(g, 4, 12, 8)
    carve_v(g, 4, 8, 12)
    carve_h(g, 6, 12, 4)
    carve_v(g, 4, 6, 6)
    carve_h(g, 6, 10, 6)

    g.set(2, 10, "S")
    g.set(10, 6, "G")
    g.set(14, 4, "D")
    g.set(8, 10, "T")
    g.set(10, 2, "I")
    g.floor(8, 7)
    g.void(8, 7)

    g.floor(1, 5)
    g.floor(1, 6)
    g.floor(15, 7)
    g.floor(15, 8)
    # Wall pocket in the right service band.
    g.floor(15, 10)

    lv.door(14, 6, 0)
    lv.door(4, 6, 1)
    lv.crate(1, 5, 1, 6, "z", 1)
    lv.crate(15, 8, 15, 7, "z", 0)
    lv.wall(14, 10, 15, 10, "x", False)

    lv.route = [(2, 10), (14, 10), (14, 2), (4, 2), (4, 8), (12, 8), (12, 4), (6, 4), (6, 6), (10, 6)]
    lv.beats = [((14, 10), "1"), ((14, 6), "2"), ((4, 6), "3"), ((14, 4), "4")]
    return lv


LEVELS = [level_one(), level_two(), level_three(), level_four(), level_five()]


def main() -> int:
    os.makedirs(OUT, exist_ok=True)
    failed = False
    for lv in LEVELS:
        errors = strict_validate(lv)
        print(f"=== MAP {lv.id} {lv.title} ({lv.grid.w}x{lv.grid.h}) ===")
        print(lv.grid.text())
        for error in errors:
            failed = True
            print(f"  !! {error}")
        if not errors:
            print("  ok: every gadget is a chokepoint")
        render(lv, os.path.join(OUT, f"level-{lv.id}.png"))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
