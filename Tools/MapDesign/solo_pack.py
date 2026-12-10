"""Build three solo tilt-maze levels and export SoloLevelCatalog.cs."""

from __future__ import annotations

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import pack as base
from mapkit import Level, render
from strict import validate as strict_validate, validate_routes

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TARGET = os.path.join(ROOT, "Assets", "Scripts", "Game", "Level", "SoloLevelCatalog.cs")
OUT = os.path.join(ROOT, "Docs", "LevelPack")


def build(seed: int, cw: int, ch: int, ident: str, title: str,
          cn: str, tagline: str, difficulty: int) -> Level:
    g, xs, ys = base.build_maze(seed, cw, ch)
    level = Level(ident, title, cn, tagline, difficulty)
    level.grid = g

    start = (xs[0], ys[-1])
    goal = (xs[-1], ys[0])
    path = base.bfs(g, start, goal)
    if not path:
        raise RuntimeError(f"{ident}: no path")

    # Playtest: open the upper-left wall and put a timed gate + sweeper on the
    # new shortcut so the level is not a single solution corridor.
    if ident in {"S01", "S02"}:
        g.floor(4, 3)
        g.set(4, 3, "D")
        if g.get(4, 2) == ".":
            g.set(4, 2, "T")

    if ident == "S01":
        # Playtest: open the two row-5 wall cells; the left-sliding rail wall
        # sits two cells lower, at (6,6) -> (5,6).
        g.floor(4, 5)
        g.floor(6, 5)
        g.floor(6, 6)
        g.floor(5, 6)
        level.wall(6, 6, 5, 6, "x", False, rail=True)

    if ident == "S02":
        # Playtest: remove the three marked wall blocks, then add two
        # upward-sliding rail walls at the new X marks and a yellow timed gate
        # at the red circle.
        g.floor(7, 4)
        g.floor(9, 4)
        g.floor(6, 7)
        g.floor(6, 6)
        g.floor(6, 8)
        g.set(7, 4, "D")
        level.wall(6, 7, 6, 6, "z", False, rail=True)
        level.wall(6, 8, 6, 7, "z", False, rail=True)

    # One movable wall on the route, with a sealed pocket so the ball cannot
    # slip around it.
    wall = None
    for x, y in path[2:-2]:
        if (x, y) in (start, goal):
            continue
        pocket = base.sealed_pocket(g, x, y)
        if pocket is not None:
            wall = (x, y, pocket)
            break
    if wall is None:
        raise RuntimeError(f"{ident}: no sealed wall pocket")
    x, y, pocket = wall
    g.floor(pocket[0], pocket[1])
    level.wall(x, y, pocket[0], pocket[1], "z" if pocket[1] != y else "x", False)

    used = {start, goal, (x, y)}
    gate_candidates = [
        (gx, gy) for gx, gy in path[2:-2]
        if g.get(gx, gy) == "." and (gx, gy) not in used
        and g.get(gx - 1, gy) == "#" and g.get(gx + 1, gy) == "#"
    ]
    for gx, gy in gate_candidates[:2]:
        g.set(gx, gy, "D")
        used.add((gx, gy))

    sweep_candidates = [
        (sx, sy) for sx, sy in path[3:-3]
        if g.get(sx, sy) == "." and (sx, sy) not in used
    ]
    if sweep_candidates:
        g.set(*sweep_candidates[len(sweep_candidates) // 2], "T")
        used.add(sweep_candidates[len(sweep_candidates) // 2])

    terrain = [
        (tx, ty) for tx, ty in path[2:-2]
        if g.get(tx, ty) == "." and (tx, ty) not in used
    ]
    for index, (tx, ty) in enumerate(terrain[:3]):
        g.set(tx, ty, "I" if index == 0 else "W")

    level.route = path
    level.beats = [((x, y), "1")]
    g.set(*start, "S")
    g.set(*goal, "G")
    return level


def main() -> int:
    os.makedirs(OUT, exist_ok=True)
    levels = [
        build(41, 7, 5, "S01", "RIDGE", "山脊", "单人：倾斜迷宫，把球滚到终点。", 1),
        build(43, 5, 5, "S02", "BASIN", "盆地", "单人：更小的迷宫，两道限时门。", 2),
        build(47, 7, 3, "S03", "LADDER", "梯田", "单人：横向长廊，墙和扫障卡在中间。", 3),
    ]
    chunks = [
        "using UnityEngine;\n\nnamespace BearPi.TiltMaze\n{\n",
        "    /// <summary>Three single-player tilt-only levels.</summary>\n",
        "    public static class SoloLevelCatalog\n    {\n",
        "        public static readonly LevelSpec[] Levels =\n        {\n",
    ]
    for level in levels:
        if level.id == "S01":
            errors = validate_routes(level)
        elif level.id == "S02":
            # S02 is deliberately open after the three red-X walls are removed;
            # keep structural/reachability checks but allow a gadget-free route.
            errors = [e for e in level.validate() if "without using any gadget" not in e]
        else:
            errors = strict_validate(level)
        print(f"=== SOLO {level.id} {level.title} ===")
        print(level.grid.text())
        for error in errors:
            print("  !!", error)
        if not errors:
            print("  ok")
        render(level, os.path.join(OUT, f"solo-{level.id.lower()}.png"))

        chunks.append("            new LevelSpec(\n")
        chunks.append(f'                "{level.title}",\n                new[]\n                {{\n')
        for row in level.rows:
            chunks.append(f'                    "{row}",\n')
        chunks.append("                },\n                new[]\n                {\n")
        for wall in level.walls:
            x, y = wall["cell"]
            mx, my = wall["moved"]
            spring = "true" if wall["spring"] else "false"
            chunks.append(
                f"                    new GadgetSpec(GadgetType.Wall, {x}, {y}, "
                f"{mx}, {my}, {spring}),\n"
            )
        chunks.append("                }),\n\n")
    chunks.append("        };\n    }\n}\n")
    with open(TARGET, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("".join(chunks))
    print("wrote", TARGET)
    return 0


if __name__ == "__main__":
    sys.exit(main())
