"""Generate five branching block mazes on the 17x13 board (option C).

Each maze is a perfect maze on a 7x5 / 5x5 / 7x3 cell lattice: 1-cell
corridors, 1-cell walls, many dead ends. Doors and a movable wall sit on the
unique solution path; crates sit in dead-end branches, not on the path.
"""

from __future__ import annotations

import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from mapkit import Grid, Level, render
from strict import validate as strict_validate, validate_routes

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Docs", "LevelPack")
W, H = 17, 13


def blank() -> Grid:
    g = Grid(W, H)
    for y in range(1, H - 1):
        for x in range(1, W - 1):
            g.wall(x, y)
    return g


def build_maze(seed: int, cw: int, ch: int):
    rng = random.Random(seed)
    x0 = (W - 1 - 2 * (cw - 1)) // 2
    y0 = (H - 1 - 2 * (ch - 1)) // 2
    xs = [x0 + 2 * i for i in range(cw)]
    ys = [y0 + 2 * j for j in range(ch)]
    g = blank()
    for y in ys:
        for x in xs:
            g.floor(x, y)

    visited = {(0, 0)}
    stack = [(0, 0)]
    while stack:
        i, j = stack[-1]
        options = []
        for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ni, nj = i + di, j + dj
            if 0 <= ni < cw and 0 <= nj < ch and (ni, nj) not in visited:
                options.append((ni, nj, di, dj))
        if not options:
            stack.pop()
            continue
        ni, nj, di, dj = rng.choice(options)
        g.floor(xs[i] + di, ys[j] + dj)
        g.floor(xs[ni], ys[nj])
        visited.add((ni, nj))
        stack.append((ni, nj))
    return g, xs, ys


def bfs(g: Grid, start, goal):
    queue = [start]
    parent = {start: None}
    while queue:
        x, y = queue.pop(0)
        if (x, y) == goal:
            break
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nxt = (x + dx, y + dy)
            if nxt in parent or not (0 <= nxt[0] < W and 0 <= nxt[1] < H):
                continue
            if g.get(*nxt) in "# ":
                continue
            parent[nxt] = (x, y)
            queue.append(nxt)
    if goal not in parent:
        return []
    path = []
    node = goal
    while node is not None:
        path.append(node)
        node = parent[node]
    return list(reversed(path))


def degree(g: Grid, x: int, y: int) -> int:
    return sum(
        1 for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))
        if g.get(x + dx, y + dy) not in "# "
    )


def sealed_pocket(g: Grid, x: int, y: int):
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        px, py = x + dx, y + dy
        if g.get(px, py) != "#":
            continue
        if all(
            g.get(px + ex, py + ey) == "#"
            for ex, ey in ((1, 0), (-1, 0), (0, 1), (0, -1))
            if (px + ex, py + ey) != (x, y)
        ):
            return px, py
    return None


def make_level(seed, cw, ch, ident, title, cn, tagline, difficulty):
    rng = random.Random(seed + 131)
    g, xs, ys = build_maze(seed, cw, ch)
    level = Level(ident, title, cn, tagline, difficulty)
    level.grid = g

    start = (xs[0], ys[-1])
    goal = (xs[-1], ys[0])
    path = bfs(g, start, goal)
    if not path:
        raise RuntimeError(f"{ident}: no path")
    path_set = set(path)

    door_candidates = [
        (x, y) for x, y in path[2:-2]
        if g.get(x - 1, y) == "#" and g.get(x + 1, y) == "#"
        and g.get(x, y - 1) not in "# " and g.get(x, y + 1) not in "# "
    ]
    if len(door_candidates) < 2:
        raise RuntimeError(f"{ident}: not enough door candidates")
    doors = [
        door_candidates[max(1, len(door_candidates) // 3)],
        door_candidates[min(len(door_candidates) - 1, 2 * len(door_candidates) // 3)],
    ]
    for x, y in doors:
        g.set(x, y, "E")

    # Crate pair: a dead end whose parent is also off the solution path.
    crate_cells = []
    for y in range(1, H - 1):
        for x in range(1, W - 1):
            if (x, y) in path_set or g.get(x, y) != "." or degree(g, x, y) != 1:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                px, py = x + dx, y + dy
                if g.get(px, py) == "." and (px, py) not in path_set:
                    crate_cells.append(((x, y), (px, py)))
                    break
    if len(crate_cells) < 2:
        raise RuntimeError(f"{ident}: not enough dead-end crate cells")
    rng.shuffle(crate_cells)
    crate_cells = crate_cells[:2]

    # Doors first for link indices.
    for index, (x, y) in enumerate(doors):
        level.door(x, y, index)
    for index, ((hx, hy), (px, py)) in enumerate(crate_cells):
        axis = "z" if hx == px else "x"
        level.crate(hx, hy, px, py, axis, index)

    wall = None
    for x, y in path[2:-2]:
        if (x, y) in doors or (x, y) in (start, goal):
            continue
        pocket = sealed_pocket(g, x, y)
        if pocket is not None:
            wall = (x, y, pocket)
            break
    if wall is None:
        raise RuntimeError(f"{ident}: no sealed wall pocket")
    x, y, pocket = wall
    g.floor(pocket[0], pocket[1])
    level.wall(x, y, pocket[0], pocket[1], "z" if pocket[1] != y else "x", False)

    used = set(doors) | {start, goal, (x, y)}
    gate_candidates = [
        (x, y) for x, y in path[2:-2]
        if g.get(x, y) == "." and (x, y) not in used
        and g.get(x - 1, y) == "#" and g.get(x + 1, y) == "#"
    ]
    if gate_candidates:
        g.set(*gate_candidates[0], "D")
        used.add(gate_candidates[0])
    sweep_candidates = [
        (x, y) for x, y in path[3:-3]
        if g.get(x, y) == "." and (x, y) not in used
    ]
    if sweep_candidates:
        g.set(*sweep_candidates[len(sweep_candidates) // 2], "T")

    level.beats = [(doors[0], "1"), ((x, y), "2"), (doors[1], "3")]
    level.route = path
    g.set(*start, "S")
    g.set(*goal, "G")
    apply_route_edits(level)
    return level


def add_room(g: Grid, cells) -> None:
    for x, y in cells:
        g.floor(x, y)


def add_door(level: Level, x: int, y: int, along_z: bool = False) -> int:
    index = len(level.doors)
    level.grid.floor(x, y)
    level.door(x, y, index, along_z)
    return index


def add_crate(level: Level, home, plate, link: int) -> None:
    level.grid.floor(*home)
    level.grid.floor(*plate)
    axis = "z" if home[0] == plate[0] else "x"
    level.crate(home[0], home[1], plate[0], plate[1], axis, link)


def apply_route_edits(level: Level) -> None:
    """Open the blue-print shortcuts and gate the new routes.

    Red boxes from the playtest screenshots: remove the wall, then add two hard
    gadgets (door/wall) on the new route plus one sweeper. The old route keeps
    its original doors, so every route has at least one hard gadget.
    """
    g = level.grid
    if level.id == "01":  # WARREN: two shortcuts through the central wall
        g.floor(7, 2)
        g.floor(7, 10)
        g.floor(8, 1)
        level.wall(8, 2, 8, 1, "z", False)
        g.floor(8, 11)
        level.wall(8, 10, 8, 11, "z", False)
        g.set(4, 5, "T")
    elif level.id == "02":  # LATTICE: open above S, two doors on the new column
        g.floor(4, 9)
        door_a = add_door(level, 4, 9)
        door_b = add_door(level, 4, 7)
        add_room(g, [(1, 2), (1, 3)])
        add_crate(level, (1, 2), (1, 3), door_a)
        add_room(g, [(1, 5), (1, 6)])
        add_crate(level, (1, 5), (1, 6), door_b)
        # Playtest v4: rail wall at ball-relative (0,6), open (1,6), door (5,8).
        g.floor(5, 4)
        g.floor(4, 3)
        level.wall(4, 4, 4, 3, "z", False, rail=True)
        door_e = add_door(level, 9, 2, along_z=True)
        add_room(g, [(1, 7), (1, 8)])
        add_crate(level, (1, 7), (1, 8), door_e)
        g.set(8, 8, "T")
    elif level.id in {"04", "05"}:  # TERRACES / KNOT: one new door each
        if level.id == "04":
            g.floor(6, 7)
            door_a = add_door(level, 6, 7)
            door_b = add_door(level, 6, 3)
            add_room(g, [(1, 2), (1, 3)])
            add_crate(level, (1, 2), (1, 3), door_a)
            add_room(g, [(1, 5), (1, 6)])
            add_crate(level, (1, 5), (1, 6), door_b)
            g.set(8, 8, "T")
        else:
            g.floor(9, 2)
            g.floor(6, 6)
            # Playtest v2: delete the centre-left wall pair and gate the black circle.
            g.floor(4, 5)
            g.floor(5, 5)
            g.floor(10, 1)
            level.wall(10, 2, 10, 1, "z", False)
            door_b = add_door(level, 8, 7)
            add_room(g, [(1, 5), (1, 6)])
            add_crate(level, (1, 5), (1, 6), door_b)
            # Playtest v3: two sliding doors at ball-relative (2,7) and (5,6).
            door_c = add_door(level, 4, 3)
            add_room(g, [(1, 7), (1, 8)])
            add_crate(level, (1, 7), (1, 8), door_c)
            door_d = add_door(level, 7, 4, along_z=True)
            add_room(g, [(1, 9), (1, 10)])
            add_crate(level, (1, 9), (1, 10), door_d)
            g.set(8, 4, "T")


def main() -> int:
    os.makedirs(OUT, exist_ok=True)
    configs = [
        (3, 7, 5, "01", "WARREN", "兔洞", "7x5 迷宫，两个长死路；两道门和墙都在唯一通路上。", 2),
        (11, 5, 5, "02", "LATTICE", "格网", "更小的 5x5 迷宫，死路更短，门更密集。", 3),
        (19, 7, 3, "03", "UNDERCUT", "暗渠", "横向 7x3 迷宫，长廊多，墙和门卡在中间。", 3),
        (27, 5, 5, "04", "TERRACES", "台地", "5x5 迷宫，两个配重箱藏在两条长死路尽头。", 4),
        (35, 7, 5, "05", "KNOT", "绳结", "7x5 迷宫，五个岔口后仍要过两道门和限时门。", 5),
    ]
    levels = []
    for seed, cw, ch, ident, title, cn, tagline, difficulty in configs:
        level = make_level(seed, cw, ch, ident, title, cn, tagline, difficulty)
        errors = (
            validate_routes(level)
            if ident in {"01", "02", "04", "05"}
            else strict_validate(level)
        )
        print(f"=== {ident} {title} ({cw}x{ch}) ===")
        print(level.grid.text())
        for error in errors:
            print("  !!", error)
        if not errors:
            print("  ok")
        levels.append(level)
        render(level, os.path.join(OUT, f"level-{ident}.png"))
    return levels


if __name__ == "__main__":
    main()
    sys.exit(0)
