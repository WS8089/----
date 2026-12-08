"""Co-op level pack data for BearPi Tilt Maze.

Every map is authored on the same 1.75 m cell grid the scene builder uses.
Run this file to validate the layouts and render the diagrams:

    python pack.py

The geometry check is intentionally conservative: a level must be impossible
while every gadget sits in its start state, and solvable once every gadget is
actuated. Physics still has to be play-tested in Unity.
"""

from __future__ import annotations

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from mapkit import Grid, Level, render

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Docs", "LevelPack")


def level_one() -> Level:
    lv = Level("01", "HAND-OFF", "交接", "先停球，再让路：倾斜把墙推进壁龛，然后把球送过缺口。", 1)
    g = Grid(13, 9)
    lv.grid = g

    # Divider between the west room and the east room, with one slot at row 4.
    for y in range(1, 8):
        g.wall(5, y)
        g.wall(6, y)
    g.floor(5, 4)
    g.floor(6, 4)
    g.floor(7, 4)

    # Slot pocket, north of the gap; enclosed on three sides.
    g.floor(6, 3)
    g.wall(7, 3)

    # A two-cell drop north-west of the slot punishes an early north tilt.
    g.void(4, 2)
    g.void(4, 3)

    # Ball berth in the south wall: open to the north, closed to the south.
    g.wall(1, 7)
    g.wall(3, 7)

    g.set(2, 6, "S")
    g.set(10, 2, "G")

    # East room dressing.
    g.set(9, 5, "T")
    g.set(8, 3, "I")
    g.set(9, 3, "I")

    lv.wall(6, 4, 6, 3, "z", False)
    lv.route = [(2, 6), (2, 7), (2, 4), (4, 4), (8, 4), (10, 4), (10, 2)]
    lv.beats = [((2, 7), "1"), ((6, 3), "2"), ((8, 4), "3")]
    return lv


def level_two() -> Level:
    lv = Level("02", "KEYSTONE", "基石", "箱子压住按钮的每一秒，球都要逆着坡度往上爬。", 2)
    g = Grid(13, 9)
    lv.grid = g

    # The crate chamber occupies the west side; the ball corridor is column 6.
    for y in range(1, 8):
        g.wall(5, y)
    g.floor(5, 1)  # service doorway from the north room into the crate chamber

    # A water court south-east of the goal room; only reachable after the door.
    for y in range(5, 8):
        g.wall(7, y)
    g.set(9, 5, "I")
    g.set(9, 6, "W")
    g.set(10, 6, "W")

    g.set(6, 7, "S")
    g.set(10, 1, "G")
    g.set(6, 6, "I")

    lv.crate(3, 3, 3, 4, "z")
    lv.door(6, 4, 0)

    lv.route = [(6, 7), (6, 5), (6, 2), (10, 2), (10, 1)]
    lv.beats = [((3, 4), "1"), ((6, 4), "2"), ((6, 2), "3")]
    return lv


def level_three() -> Level:
    lv = Level("03", "CROSSWIND", "侧风", "带弹簧的墙必须一直顶住；倾斜的侧向力会把球推离窄缝。", 3)
    g = Grid(13, 9)
    lv.grid = g

    for y in range(1, 8):
        g.wall(6, y)
    g.floor(6, 4)
    g.floor(6, 5)
    g.wall(5, 5)
    g.wall(7, 5)
    g.wall(6, 6)

    g.set(2, 4, "S")
    g.set(10, 4, "G")
    g.set(3, 4, "I")
    g.set(4, 4, "I")
    g.set(9, 5, "T")

    lv.wall(6, 4, 6, 5, "z", True)

    lv.route = [(2, 4), (5, 4), (8, 4), (10, 4)]
    lv.beats = [((4, 4), "1"), ((6, 5), "2"), ((9, 4), "3")]
    return lv


def level_four() -> Level:
    lv = Level("04", "COUNTERWEIGHT", "配重", "两次南倾：先把墙顶进凹槽，再把箱子压上按钮；球被水拖住。", 4)
    g = Grid(13, 9)
    lv.grid = g

    # Stage 1: wall in the north corridor, pocket south.
    g.wall(4, 2)
    g.wall(6, 2)
    g.wall(5, 3)

    # The east wing turns back to the door.
    for y in range(2, 5):
        g.wall(10, y)
        g.wall(11, y)

    # Row 3 is the south wall of the north corridor.
    for x in range(4, 9):
        if x != 7:
            g.wall(x, 3)

    # Crate alcove on the east: column 9, rows 1-3.
    g.wall(9, 4)
    g.wall(10, 4)
    g.wall(11, 4)
    g.wall(9, 7)

    g.wall(3, 4)
    g.wall(3, 5)
    g.wall(3, 6)
    g.wall(3, 7)
    g.wall(4, 7)
    g.wall(8, 7)

    g.set(1, 1, "S")
    g.set(5, 7, "G")
    g.set(7, 5, "W")
    g.set(7, 6, "W")
    g.set(6, 5, "W")
    g.set(6, 6, "I")
    g.set(9, 5, "W")
    g.set(10, 5, "W")
    g.set(10, 6, "W")

    lv.wall(5, 1, 5, 2, "z", True)
    lv.crate(9, 1, 9, 2, "z")
    lv.door(7, 3, 0)

    lv.route = [(1, 1), (4, 1), (8, 1), (8, 2), (7, 2), (7, 4), (7, 5), (5, 7)]
    lv.beats = [((5, 2), "1"), ((9, 2), "2"), ((7, 3), "3")]
    return lv


def level_five() -> Level:
    lv = Level("05", "TWO-HANDED", "双手", "限时门、弹簧墙、配重门连着来；最后一次爬坡必须有人一直按住。", 5)
    g = Grid(13, 11)
    lv.grid = g

    # Bottom corridor, row 9.
    g.wall(11, 9)

    # Row 8 is the north wall of the bottom corridor; the ball turns at column 10.
    for x in range(1, 12):
        if x != 10:
            g.wall(x, 8)

    # Row 7 corridor, from column 3 to 10.
    g.wall(1, 7)
    g.wall(2, 7)
    g.wall(11, 7)

    # Row 6 is the north wall of the row-7 corridor, with the spring pocket at 7.
    for x in range(1, 12):
        if x not in (3, 7, 10):
            g.wall(x, 6)
    g.wall(7, 5)

    # Row 5 seals the middle block; the column-3 and column-10 corridors continue.
    for x in range(1, 12):
        if x not in (3, 10):
            g.wall(x, 5)

    # Row 4 corridor, columns 3 to 10.
    g.wall(1, 4)
    g.wall(2, 4)
    g.wall(11, 4)

    # Row 3: the crate chamber opens to the row-4 corridor at 8,3; door at 10,3.
    for x in range(1, 12):
        if x not in (8, 10):
            g.wall(x, 3)

    # Top: crate chamber columns 7-8 rows 1-2, goal at 11,1.
    for x in range(1, 7):
        g.wall(x, 2)
    g.wall(9, 2)
    g.wall(11, 2)
    for x in range(1, 7):
        g.wall(x, 1)
    g.wall(9, 1)
    g.wall(11, 3)

    g.set(1, 9, "S")
    g.set(11, 1, "G")
    g.set(4, 9, "T")
    g.set(9, 7, "W")
    g.set(10, 6, "W")
    g.set(10, 4, "I")
    g.set(10, 8, "D")

    lv.wall(7, 7, 7, 6, "z", True)
    lv.crate(8, 1, 8, 2, "z")
    lv.door(10, 3, 0)

    lv.route = [(1, 9), (10, 9), (10, 7), (3, 7), (3, 4), (10, 4), (10, 1), (11, 1)]
    lv.beats = [((10, 8), "1"), ((7, 7), "2"), ((8, 2), "3"), ((10, 3), "4")]
    return lv


LEVELS = [level_one(), level_two(), level_three(), level_four(), level_five()]


def export_json(levels: list[Level], path: str) -> None:
    import json

    payload = []
    for lv in levels:
        payload.append({
            "id": lv.id,
            "title": lv.title,
            "cn": lv.cn,
            "tagline": lv.tagline,
            "difficulty": lv.difficulty,
            "size": [lv.grid.w, lv.grid.h],
            "grid": lv.rows,
            "walls": [
                {"cell": list(w["cell"]), "pocket": list(w["moved"]),
                 "axis": w["axis"], "spring": w["spring"]}
                for w in lv.walls
            ],
            "crates": [
                {"home": list(c["home"]), "plate": list(c["plate"]), "axis": c["axis"]}
                for c in lv.crates
            ],
            "doors": [{"cell": list(d["cell"]), "link": d["link"]} for d in lv.doors],
            "route": [list(p) for p in lv.route],
            "beats": [{"cell": list(cell), "label": label} for cell, label in lv.beats],
        })
    with open(path, "w", encoding="utf-8") as handle:
        json.dump(payload, handle, ensure_ascii=False, indent=2)
        handle.write("\n")


def main() -> int:
    os.makedirs(OUT, exist_ok=True)
    failed = False
    for lv in LEVELS:
        errors = lv.validate()
        print(f"=== MAP {lv.id} {lv.title} ({lv.grid.w}x{lv.grid.h}) ===")
        print(lv.grid.text())
        if errors:
            failed = True
            for error in errors:
                print(f"  !! {error}")
        else:
            print("  ok: closed unreachable / solved reachable")
        print()
        render(lv, os.path.join(OUT, f"level-{lv.id}.png"))
    export_json(LEVELS, os.path.join(OUT, "levels.json"))
    print("wrote", OUT)
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
