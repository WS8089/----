"""Strict validation for the level pack.

The old check only asked "is the goal reachable when every gadget is solved".
That misses doors with a side path (walk around the thin panel) and doors
parallel to the travel direction. This module additionally requires:

  * every wall is a chokepoint: with only that wall in its home cell the goal
    must be unreachable;
  * every door is a chokepoint: with only that door closed the goal must be
    unreachable;
  * every crate's linked door is a chokepoint (crate at home, its door closed);
  * a door cell has solid walls immediately east and west, so a ball cannot
    slip around the 0.25 m-thick panel;
  * a wall pocket is a sealed niche: all pocket neighbours except the wall's
    home cell are walls;
  * every door has at least one linked crate, and links are in range.
"""

from __future__ import annotations

from mapkit import Level, reachable


def blockers(level: Level, unsolved: tuple[str, int] | None = None) -> set[tuple[int, int]]:
    cells: set[tuple[int, int]] = set()
    for index, wall in enumerate(level.walls):
        cells.add(wall["cell"] if unsolved == ("wall", index) else wall["moved"])
    for index, crate in enumerate(level.crates):
        cells.add(crate["home"] if unsolved == ("crate", index) else crate["plate"])

    closed_doors: set[int] = set()
    if unsolved is not None:
        kind, index = unsolved
        if kind == "door":
            closed_doors.add(index)
        elif kind == "crate":
            closed_doors.add(level.crates[index].get("link", 0))
    for index, door in enumerate(level.doors):
        if index in closed_doors:
            cells.add(door["cell"])
    return cells


def validate(level: Level) -> list[str]:
    errors = level.validate()
    rows = level.rows
    width = level.grid.w
    height = level.grid.h

    for index, crate in enumerate(level.crates):
        link = crate.get("link", 0)
        if not 0 <= link < len(level.doors):
            errors.append(f"crate {index} links to missing door {link}")

    linked_doors = {crate.get("link", 0) for crate in level.crates}
    for index, door in enumerate(level.doors):
        if index not in linked_doors:
            errors.append(f"door {index} at {door['cell']} has no linked crate")

    for index, wall in enumerate(level.walls):
        (x, y), (mx, my) = wall["cell"], wall["moved"]
        if abs(x - mx) + abs(y - my) != 1:
            errors.append(f"wall {index} pocket must be one cell away")
            continue
        if wall.get("rail", False):
            continue
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = mx + dx, my + dy
            if not (0 <= nx < width and 0 <= ny < height):
                continue
            if (nx, ny) == (x, y):
                continue
            if rows[ny][nx] != "#":
                errors.append(
                    f"wall {index} pocket at {mx},{my} is open at {nx},{ny}"
                )

    for index, door in enumerate(level.doors):
        x, y = door["cell"]
        if rows[y][x] != "E":
            continue
        if door.get("along_z", False):
            if y == 0 or y == height - 1 or rows[y - 1][x] != "#" or rows[y + 1][x] != "#":
                errors.append(
                    f"door {index} at {x},{y} needs solid walls north and south"
                )
            if x == 0 or x == width - 1 or (
                rows[y][x - 1] == "#" and rows[y][x + 1] == "#"
            ):
                errors.append(f"door {index} at {x},{y} is not on a usable passage")
        else:
            if x == 0 or x == width - 1 or rows[y][x - 1] != "#" or rows[y][x + 1] != "#":
                errors.append(
                    f"door {index} at {x},{y} needs solid walls east and west"
                )
            if y == 0 or y == height - 1 or (
                rows[y - 1][x] == "#" and rows[y + 1][x] == "#"
            ):
                errors.append(f"door {index} at {x},{y} is not on a usable passage")

    if errors:
        return errors

    start = level.start()
    goal = level.goal()
    solved = blockers(level, None)
    if goal not in reachable(rows, solved, start):
        errors.append("goal is not reachable with every gadget solved")

    for index in range(len(level.walls)):
        if goal in reachable(rows, blockers(level, ("wall", index)), start):
            errors.append(f"wall {index} is bypassable")
    for index in range(len(level.doors)):
        if goal in reachable(rows, blockers(level, ("door", index)), start):
            errors.append(f"door {index} is bypassable")
    for index in range(len(level.crates)):
        if goal in reachable(rows, blockers(level, ("crate", index)), start):
            errors.append(f"crate {index} / linked door is bypassable")

    return errors


def validate_routes(level: Level) -> list[str]:
    """Multi-route check: every route must contain at least one hard gadget.

    A gadget does not have to be a global chokepoint: opening a shortcut may
    bypass a door, but then that shortcut has its own door/wall. The level is
    invalid only when the goal can be reached with every hard gadget unsolved.
    """
    errors = [error for error in validate(level) if "bypassable" not in error]
    if errors:
        return errors

    start = level.start()
    goal = level.goal()
    unsolved: set[tuple[int, int]] = set()
    for wall in level.walls:
        unsolved.add(wall["cell"])
    for crate in level.crates:
        unsolved.add(crate["home"])
    for door in level.doors:
        unsolved.add(door["cell"])

    if goal in reachable(level.rows, unsolved, start):
        errors.append("a route reaches the goal without any hard gadget")
    return errors
