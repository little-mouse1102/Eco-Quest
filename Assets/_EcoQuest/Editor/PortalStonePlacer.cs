#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Portal Stones.
    // Puts the heart and the 19 stones into the open scene at their places in the background,
    // so they line up exactly with the picture, and adds FloatingStone to each one.
    public static class PortalStonePlacer
    {
        private const string Folder = "Assets/_EcoQuest/Art/Environment/Login/Stones/";
        private const float PixelsPerUnit = 106.67f;   // same as Background, so sizes match

        private static readonly (string name, float x, float y)[] Pieces =
        {
            ("Heart", -0.01f, 1.29f),
            ("Stone_01", -1.97f, -0.83f),
            ("Stone_02", 1.08f, -0.42f),
            ("Stone_03", 3.5f, 1.3f),
            ("Stone_04", -4.74f, 2.19f),
            ("Stone_05", 1.81f, 2.54f),
            ("Stone_06", -1.87f, 2.86f),
            ("Stone_07", 6.46f, 1.81f),
            ("Stone_08", 2.99f, -0.27f),
            ("Stone_09", 2.6f, 4.3f),
            ("Stone_10", -2.91f, 0.71f),
            ("Stone_11", -1.15f, 3.95f),
            ("Stone_12", -2.37f, 0.97f),
            ("Stone_13", -0.2f, 2.45f),
            ("Stone_14", 0.55f, 3.55f),
            ("Stone_15", -3.35f, 3.45f),
            ("Stone_16", -1.14f, -0.24f),
            ("Stone_17", 1.65f, 1.53f),
            ("Stone_18", -0.73f, 0.09f),
            ("Stone_19", 3.0f, 2.7f),
        };

        [MenuItem("EcoQuest/Place Portal Stones")]
        public static void Place()
        {
            GameObject parent = GameObject.Find("PortalStones");
            if (parent != null) Undo.DestroyObjectImmediate(parent);   // run again = rebuild cleanly
            parent = new GameObject("PortalStones");
            Undo.RegisterCreatedObjectUndo(parent, "Place Portal Stones");

            int placed = 0;
            foreach (var p in Pieces)
            {
                string path = Folder + p.name + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogWarning("Missing picture: " + path);
                    continue;
                }
                if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit))
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = PixelsPerUnit;
                    importer.SaveAndReimport();
                }

                var go = new GameObject(p.name);
                go.transform.SetParent(parent.transform, false);
                go.transform.position = new Vector3(p.x, p.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                sr.sortingOrder = p.name == "Heart" ? 3 : 2;   // background 0, stones 2, heart 3, Tayin 5

                var floating = go.AddComponent<FloatingStone>();
                floating.floatHeight = 0.25f;     // bigger up-and-down movement
                floating.floatSide = 0.12f;       // drifts a little left and right too
                floating.floatSpeed = 1.6f;
                floating.swingAngle = 12f;        // tilts more
                if (p.name == "Heart")
                {
                    floating.floatHeight = 0.12f;
                    floating.floatSide = 0f;
                    floating.swingAngle = 0f;
                    floating.pulse = 0.08f;       // stronger heartbeat
                }
                placed++;
            }
            Selection.activeGameObject = parent;
            Debug.Log("Placed " + placed + " portal pieces.");
        }
    }
}
#endif
