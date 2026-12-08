"""Generate Assets/Scripts/Game/Level/LevelCatalog.cs from pack.py."""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import pack

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TARGET = os.path.join(ROOT, "Assets", "Scripts", "Game", "Level", "LevelCatalog.cs")

HEADER = """using UnityEngine;

namespace BearPi.TiltMaze
{
    public enum GadgetType { Wall, Crate, Door }

    /// <summary>Data-only description of one level in the co-op pack.</summary>
    public sealed class GadgetSpec
    {
        public readonly GadgetType type;
        public readonly Vector2Int cell;
        public readonly Vector2Int target;
        public readonly bool spring;
        public readonly int link;
        public readonly bool alongZ;

        public GadgetSpec(GadgetType type, int x, int y, int targetX = 0, int targetY = 0,
            bool spring = false, int link = 0, bool alongZ = false)
        {
            this.type = type;
            cell = new Vector2Int(x, y);
            target = new Vector2Int(targetX, targetY);
            this.spring = spring;
            this.link = link;
            this.alongZ = alongZ;
        }
    }

    public sealed class LevelSpec
    {
        public readonly string title;
        public readonly string[] map;
        public readonly GadgetSpec[] gadgets;

        public LevelSpec(string title, string[] map, GadgetSpec[] gadgets)
        {
            this.title = title;
            this.map = map;
            this.gadgets = gadgets;
        }

        public int Width => map[0].Length;
        public int Height => map.Length;
    }

    /// <summary>
    /// Five co-op levels. Characters: '#' wall, '.' floor, ' ' drop,
    /// 'I/W/P' terrain, 'S' spawn, 'G' goal, 'M' moving wall, 'm' its pocket,
    /// 'C' crate home, 'B' plate, 'E' panel door, 'D' timed gate, 'T' sweeper.
    /// Doors are listed before crates so a crate's link is the door index.
    /// </summary>
    public static class LevelCatalog
    {
        public static readonly LevelSpec[] Levels =
        {
"""

FOOTER = """        };
    }
}
"""


def main() -> None:
    chunks = [HEADER]
    for level in pack.main():
        rows = level.rows
        chunks.append(f'            new LevelSpec(\n                "{level.title}",\n                new[]\n                {{\n')
        for row in rows:
            chunks.append(f'                    "{row}",\n')
        chunks.append("                },\n                new[]\n                {\n")
        for door in level.doors:
            x, y = door["cell"]
            if door.get("along_z", False):
                chunks.append(
                    f"                    new GadgetSpec(GadgetType.Door, {x}, {y}, "
                    f"0, 0, false, 0, true),\n"
                )
            else:
                chunks.append(f"                    new GadgetSpec(GadgetType.Door, {x}, {y}),\n")
        for crate in level.crates:
            hx, hy = crate["home"]
            bx, by = crate["plate"]
            link = crate.get("link", 0)
            chunks.append(
                f"                    new GadgetSpec(GadgetType.Crate, {hx}, {hy}, "
                f"{bx}, {by}, true, {link}),\n"
            )
        for wall in level.walls:
            x, y = wall["cell"]
            mx, my = wall["moved"]
            spring = "true" if wall["spring"] else "false"
            chunks.append(
                f"                    new GadgetSpec(GadgetType.Wall, {x}, {y}, "
                f"{mx}, {my}, {spring}),\n"
            )
        chunks.append("                }),\n\n")
    chunks.append(FOOTER)

    with open(TARGET, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("".join(chunks))
    print("wrote", TARGET)


if __name__ == "__main__":
    main()
