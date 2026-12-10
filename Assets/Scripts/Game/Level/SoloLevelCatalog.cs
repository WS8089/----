using UnityEngine;

namespace BearPi.TiltMaze
{
    /// <summary>Three single-player tilt-only levels.</summary>
    public static class SoloLevelCatalog
    {
        public static readonly LevelSpec[] Levels =
        {
            new LevelSpec(
                "RIDGE",
                new[]
                {
                    "#################",
                    "#################",
                    "##.#T....#....G##",
                    "##.#D###.#.#.#.##",
                    "##.#.mM#.#.#.#.##",
                    "##.#.#.#.#.#.####",
                    "##.....#...#...##",
                    "######.#.#####.##",
                    "#mMIW#.#.#.T...##",
                    "##.#D#.###D###.##",
                    "##S#W......#...##",
                    "#################",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Wall, 6, 4, 5, 4, false),
                    new GadgetSpec(GadgetType.Wall, 2, 8, 1, 8, false),
                }),

            new LevelSpec(
                "BASIN",
                new[]
                {
                    "#################",
                    "#################",
                    "####T..#....G####",
                    "####D#.#.###.####",
                    "####.#.#.#...####",
                    "####.#.###.######",
                    "####.#...#...####",
                    "####.###.###D####",
                    "####.....#..T####",
                    "####.#####D#.####",
                    "####S.MIWW.#.####",
                    "######m##########",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Wall, 6, 10, 6, 11, false),
                }),

            new LevelSpec(
                "LADDER",
                new[]
                {
                    "#################",
                    "#################",
                    "#################",
                    "#################",
                    "##.#.....#....G##",
                    "##.###W#T#####.##",
                    "##...#D#.......##",
                    "####.#D#######.##",
                    "##S.MIW#.......##",
                    "####m############",
                    "#################",
                    "#################",
                    "#################",
                },
                new[]
                {
                    new GadgetSpec(GadgetType.Wall, 4, 8, 4, 9, false),
                }),

        };
    }
}
