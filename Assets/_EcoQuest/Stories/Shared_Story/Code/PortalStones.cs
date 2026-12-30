using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // The green stones of the portal: the heart and its broken pieces. They are the same stones as on the Login page
    // and in the Ending. When Tayin fell to Earth the portal broke. In the opening story (StoryDirector.cs) and before
    // Level 4 (PortalStoryDirector.cs) they are grey: only the heart still floats in the air, the others lie between the
    // garbage. After Level 4 they fly up and make the portal again, at the same places as in the Ending (PortalCleanDirector.cs).
    public static class PortalStones
    {
        public struct Stone
        {
            public string picture;
            public float x, y, h, turn;         // on the ground, in pixels of the opening picture "Meadow": x, y = its lowest point, h = height
            public float px, py, ph, pturn;     // in the portal: from its middle, in units of the Ending (y up), ph = height in 1/100 units
            public Stone(int picture, float x, float y, float h, float turn, float px, float py, float ph, float pturn)
            {
                this.picture = "Stone" + picture; this.x = x; this.y = y; this.h = h; this.turn = turn;
                this.px = px; this.py = py; this.ph = ph; this.pturn = pturn;
            }
        }

        // the first one is the heart: it floats in the middle, x, y = its lowest point in the air.
        // The first 23 are the stones of the Ending. The others are only small pieces: they fly into the heart
        public const int InPortal = 23;
        public static readonly Stone[] All =
        {
            new Stone( 0, 1620,  591, 161.0f,   0,   0.01f, -0.05f, 160.3f,   0),
            new Stone( 1, 1366, 1246, 116.6f,   0,  -1.95f, -2.17f, 229.1f,   0),
            new Stone( 2, 1935, 1232,  93.1f,  -6,   1.10f, -1.76f, 171.8f,   0),
            new Stone( 3, 1360, 1066,  85.8f,  14,   3.52f, -0.04f, 174.3f,   0),
            new Stone( 4, 2275, 1064,  73.8f, -10,  -4.72f,  0.85f, 149.9f,   0),
            new Stone( 5, 1848, 1256,  74.4f,  20,   1.83f,  1.20f, 146.2f,   0),
            new Stone( 6, 1205, 1256,  60.2f, -14,  -1.85f,  1.52f, 104.8f,   0),
            new Stone( 7, 2032, 1264,  45.8f,  10,   3.01f, -1.61f,  74.3f,   0),
            new Stone( 8, 1262, 1208,  44.2f, -12,   2.62f,  2.96f,  71.9f,   0),
            new Stone( 9, 1870, 1122,  47.2f,   0,  -2.89f, -0.63f,  71.9f,   0),
            new Stone(10, 2126, 1002,  40.0f,  14,  -1.13f,  2.61f,  60.9f,   0),
            new Stone(11, 1282, 1256,  41.8f, -20,  -2.35f, -0.37f,  53.6f,   0),
            new Stone(12, 1500, 1152,  35.0f,  10,  -0.18f,  1.11f,  42.7f,   0),
            new Stone(13, 1692, 1122,  35.0f,   0,   0.57f,  2.21f,  42.7f,   0),
            new Stone(14, 2180, 1238,  37.0f,  24,  -3.33f,  2.11f,  45.1f,   0),
            new Stone(15, 1275, 1072,  30.0f, -10,  -1.12f, -1.58f,  36.6f,   0),
            new Stone(16, 1960, 1098,  27.0f,   0,   1.67f,  0.19f,  32.9f,   0),
            new Stone(17, 1884, 1278,  22.0f,  30,  -0.71f, -1.25f,  26.8f,   0),
            new Stone(18, 1640, 1096,  23.0f,   0,   3.02f,  1.36f,  28.0f,   0),
            new Stone( 2, 1160, 1032,  70.5f,  30,   0.92f,  3.26f,  55.5f,  35),
            new Stone( 3, 2345, 1192,  78.7f, -16,  -2.58f,  3.46f, 140.8f, -14),
            new Stone( 7, 2430, 1152,  40.3f,  -8,   2.12f,  3.91f,  48.6f,  -6),
            new Stone( 6, 2200, 1152,  56.8f,  12,  -0.28f, -2.84f,  50.0f,  22),
            new Stone(11, 1290, 1122,  39.5f, -22,   0.02f,  0.00f,  41.2f,   0),
            new Stone(16, 1448, 1088,  26.8f,  26,   0.02f,  0.00f,  25.3f,   0),
            new Stone(14, 1482, 1130,  32.6f, -27,   0.02f,  0.00f,  34.7f,   0),
            new Stone(17, 1690, 1180,  18.8f,  35,   0.02f,  0.00f,  20.6f,   0),
            new Stone(13, 1748, 1122,  36.2f, -28,   0.02f,  0.00f,  32.8f,   0),
            new Stone(18, 1852, 1160,  20.6f,  33,   0.02f,  0.00f,  21.6f,   0),
            new Stone(12, 2088, 1228,  32.3f, -13,   0.02f,  0.00f,  32.8f,   0),
            new Stone(15, 2122, 1122,  30.5f,  -2,   0.02f,  0.00f,  28.1f,   0),
            new Stone(11, 1908, 1096,  39.3f, -32,   0.02f,  0.00f,  41.2f,   0),
            new Stone(17, 1292, 1186,  22.3f,  -2,   0.02f,  0.00f,  20.6f,   0),
            new Stone(15, 1150, 1242,  30.3f, -11,   0.02f,  0.00f,  28.1f,   0),
            new Stone(18, 1490, 1192,  20.3f,   2,   0.02f,  0.00f,  21.6f,   0),
            new Stone(16, 2252, 1232,  26.3f,  12,   0.02f,  0.00f,  25.3f,   0),
            new Stone(13, 2382, 1088,  30.4f,   8,   0.02f,  0.00f,  32.8f,   0),
            new Stone(14, 2420, 1062,  36.4f,  29,   0.02f,  0.00f,  34.7f,   0),
            new Stone(18, 1562, 1082,  20.7f,  -4,   0.02f,  0.00f,  21.6f,   0),
            new Stone(15, 1782, 1078,  28.3f, -24,   0.02f,  0.00f,  28.1f,   0),
            new Stone(17, 2292, 1152,  22.9f,  35,   0.02f,  0.00f,  20.6f,   0)
        };

        // every stone on the picture Story_Stones: x, y from the top left corner, width, height
        static readonly int[,] sheet =
        {
            { 4, 4, 193, 171 }, { 201, 4, 203, 188 }, { 408, 4, 151, 141 }, { 563, 4, 128, 143 }, { 695, 4, 140, 123 }, { 839, 4, 104, 120 }, { 4, 196, 87, 86 }, { 95, 196, 65, 61 }, { 164, 196, 59, 59 }, { 227, 196, 53, 59 }, { 284, 196, 57, 50 }, { 345, 196, 40, 44 }, { 389, 196, 37, 35 }, { 430, 196, 32, 35 }, { 466, 196, 31, 37 }, { 501, 196, 27, 30 }, { 532, 196, 26, 27 }, { 562, 196, 24, 22 }, { 590, 196, 23, 23 }
        };

        static int[] order;

        // the stones on the ground (all but the heart), from far away to near, so they can be drawn together with the garbage
        public static int[] FarToNear
        {
            get
            {
                if (order != null) return order;
                var list = new List<int>();
                for (int i = 1; i < All.Length; i++) list.Add(i);
                list.Sort((a, b) => All[a].y != All[b].y ? All[a].y.CompareTo(All[b].y) : a.CompareTo(b));
                return order = list.ToArray();
            }
        }

        // cuts the two sheets and puts the pictures into the list of a story, with this text before the name:
        // "Stone0" = green, "Stone0_Grey" = without its power
        public static void AddPictures(Dictionary<string, Sprite> pictures, string before)
        {
            AddSheet(pictures, before, "Shared_Story/Story_Stones", "");
            AddSheet(pictures, before, "Shared_Story/Story_Stones_Grey", "_Grey");
        }

        static void AddSheet(Dictionary<string, Sprite> pictures, string before, string file, string after)
        {
            var all = Resources.Load<Sprite>(file);
            if (all == null) return;
            var t = all.texture;
            for (int i = 0; i < sheet.GetLength(0); i++)
                pictures[before + "Stone" + i + after] = Sprite.Create(t, new Rect(sheet[i, 0], t.height - sheet[i, 1] - sheet[i, 3], sheet[i, 2], sheet[i, 3]),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
