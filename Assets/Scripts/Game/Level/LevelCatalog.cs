using UnityEngine;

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
            new LevelSpec(
                "WARREN",
                new[]
                {
                    "#################",
                    "########m########",
                    "##CB....M.....G##",
                    "######.#.#####.##",
                    "##...#.#.BC#...##",
                    "##.#T#.#####E#.##",
                    "##.#...#.T...#.##",
                    "##.#####E#####.##",
                    "##.#.....#...#.##",
                    "##.###D###.#.#.##",
                    "##S.M...M..#...##",
                    "####m###m########",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Door, 8, 7),
                    new GadgetSpec(GadgetType.Door, 12, 5),
                    new GadgetSpec(GadgetType.Crate, 10, 4, 9, 4, true, 0),
                    new GadgetSpec(GadgetType.Crate, 2, 2, 3, 2, true, 1),
                    new GadgetSpec(GadgetType.Wall, 4, 10, 4, 11, false),
                    new GadgetSpec(GadgetType.Wall, 8, 2, 8, 1, false),
                    new GadgetSpec(GadgetType.Wall, 8, 10, 8, 11, false),
                }),

            new LevelSpec(
                "LATTICE",
                new[]
                {
                    "#################",
                    "#################",
                    "#C##.#CB.E..G####",
                    "#B##m###.###.####",
                    "####M....#C#.####",
                    "#C##.#.###B#E####",
                    "#B##.#...#.#.####",
                    "#C##E###.#.#E####",
                    "#B##....T#T..####",
                    "####E#####D######",
                    "####S.M......####",
                    "######m##########",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Door, 12, 7),
                    new GadgetSpec(GadgetType.Door, 12, 5),
                    new GadgetSpec(GadgetType.Door, 4, 9),
                    new GadgetSpec(GadgetType.Door, 4, 7),
                    new GadgetSpec(GadgetType.Door, 9, 2, 0, 0, false, 0, true),
                    new GadgetSpec(GadgetType.Crate, 10, 4, 10, 5, true, 0),
                    new GadgetSpec(GadgetType.Crate, 6, 2, 7, 2, true, 1),
                    new GadgetSpec(GadgetType.Crate, 1, 2, 1, 3, true, 2),
                    new GadgetSpec(GadgetType.Crate, 1, 5, 1, 6, true, 3),
                    new GadgetSpec(GadgetType.Crate, 1, 7, 1, 8, true, 4),
                    new GadgetSpec(GadgetType.Wall, 6, 10, 6, 11, false),
                    new GadgetSpec(GadgetType.Wall, 4, 4, 4, 3, false),
                }),

            new LevelSpec(
                "UNDERCUT",
                new[]
                {
                    "#################",
                    "#################",
                    "#################",
                    "#################",
                    "##CB.....#....G##",
                    "########.#E###.##",
                    "##...#...#...#.##",
                    "##.###.#####D#B##",
                    "##S.M......T.#C##",
                    "####m############",
                    "#################",
                    "#################",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Door, 10, 5),
                    new GadgetSpec(GadgetType.Door, 10, 5),
                    new GadgetSpec(GadgetType.Crate, 2, 4, 3, 4, true, 0),
                    new GadgetSpec(GadgetType.Crate, 14, 8, 14, 7, true, 1),
                    new GadgetSpec(GadgetType.Wall, 4, 8, 4, 9, false),
                }),

            new LevelSpec(
                "TERRACES",
                new[]
                {
                    "#################",
                    "#################",
                    "#C##C#......G####",
                    "#B##B#E#####.####",
                    "####.#.#C#...####",
                    "#C##.#.#B#.######",
                    "#B##.#...#..T####",
                    "####.#E#####E####",
                    "####....T..#E####",
                    "##########.#D####",
                    "####S.M......####",
                    "######m##########",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Door, 12, 8),
                    new GadgetSpec(GadgetType.Door, 12, 7),
                    new GadgetSpec(GadgetType.Door, 6, 7),
                    new GadgetSpec(GadgetType.Door, 6, 3),
                    new GadgetSpec(GadgetType.Crate, 8, 4, 8, 5, true, 0),
                    new GadgetSpec(GadgetType.Crate, 4, 2, 4, 3, true, 1),
                    new GadgetSpec(GadgetType.Crate, 1, 2, 1, 3, true, 2),
                    new GadgetSpec(GadgetType.Crate, 1, 5, 1, 6, true, 3),
                    new GadgetSpec(GadgetType.Wall, 6, 10, 6, 11, false),
                }),

            new LevelSpec(
                "KNOT",
                new[]
                {
                    "#################",
                    "##########m######",
                    "##.#......M..#G##",
                    "##.#E###.#.#.#.##",
                    "##...#.ET#.#...##",
                    "#C##...###.###E##",
                    "#B...#.#...#...##",
                    "#C.#B#.#E###E####",
                    "#B.#C#...#T..#C##",
                    "#C.#######D###B##",
                    "#BS.M..........##",
                    "####m############",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Door, 12, 7),
                    new GadgetSpec(GadgetType.Door, 14, 5),
                    new GadgetSpec(GadgetType.Door, 8, 7),
                    new GadgetSpec(GadgetType.Door, 4, 3),
                    new GadgetSpec(GadgetType.Door, 7, 4, 0, 0, false, 0, true),
                    new GadgetSpec(GadgetType.Crate, 14, 8, 14, 9, true, 0),
                    new GadgetSpec(GadgetType.Crate, 4, 8, 4, 7, true, 1),
                    new GadgetSpec(GadgetType.Crate, 1, 5, 1, 6, true, 2),
                    new GadgetSpec(GadgetType.Crate, 1, 7, 1, 8, true, 3),
                    new GadgetSpec(GadgetType.Crate, 1, 9, 1, 10, true, 4),
                    new GadgetSpec(GadgetType.Wall, 4, 10, 4, 11, false),
                    new GadgetSpec(GadgetType.Wall, 10, 2, 10, 1, false),
                }),

        };
    }
}
