#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Title And Flowers.
    // Builds the title ("Eco" + "Quest") and the flowers and leaves around it in the open scene,
    // adds TitleReveal, and links it to IntroCutscene so it plays after Tayin is pulled in.
    public static class TitleRevealPlacer
    {
        private const string Folder = "Assets/_EcoQuest/Art/UI_Login_HUD/Title/";
        private const string Sounds = "Assets/_EcoQuest/Audio/KenneyPlatformer/Sounds/";
        private const float DecoSize = 1.6f;   // makes every flower and leaf bigger; change this to resize them all

        // picture, x, y, angle, scale
        private static readonly (string pic, float x, float y, float angle, float scale)[] Decorations =
        {
            ("Deco_Leaf_10", -5.95f, 1.75f, 15f, 1f),
            ("Deco_Leaf_01", -6.10f, 1.05f, -20f, 1f),
            ("Deco_Flower_01", -5.85f, 0.25f, 0f, 1f),
            ("Deco_Leaf_05", -6.15f, -0.15f, 35f, 1f),
            ("Deco_Flower_03_withLeaves", -1.15f, -0.20f, 10f, 1f),
            ("Deco_Leaf_07", 0.10f, 2.25f, -25f, 1.2f),
            ("Deco_Flower_04_small", 2.70f, 2.20f, 0f, 1.4f),
            ("Deco_Leaf_13", 4.10f, 2.30f, 20f, 1f),
            ("Deco_Flower_02", 5.90f, 2.05f, 15f, 1f),
            ("Deco_Leaf_08", 6.10f, 1.20f, -30f, 1.2f),
            ("Deco_Flower_04_small", 6.00f, 0.45f, -10f, 1.4f),
            ("Deco_Leaf_10", 6.20f, -0.10f, 160f, 1f),
            ("Deco_Flower_01", 3.30f, -0.30f, 20f, 0.85f),
            ("Deco_Leaf_05", -3.40f, -0.35f, -60f, 1f),
            ("Deco_Leaf_13", 0.90f, -0.40f, -40f, 1f),
            ("Deco_Leaf_01", 4.70f, -0.35f, 50f, 1f),
        };

        [MenuItem("EcoQuest/Place Title And Flowers")]
        public static void Place()
        {
            GameObject old = GameObject.Find("TitleGroup");
            if (old != null) Undo.DestroyObjectImmediate(old);   // run again = rebuild cleanly

            GameObject root = new GameObject("TitleGroup");
            Undo.RegisterCreatedObjectUndo(root, "Place Title And Flowers");

            // Title words: same pixel size as in the original logo
            Transform eco = MakeSprite("Eco", "EcoQuest_Word_Eco", 200f, root.transform, new Vector3(-3.54f, 1.0f, 0f), 0f, 1f, 10);
            Transform quest = MakeSprite("Quest", "EcoQuest_Word_Quest", 200f, root.transform, new Vector3(2.24f, 1.0f, 0f), 0f, 1f, 10);

            // Flowers and leaves, drawn just behind the words
            GameObject decoParent = new GameObject("Decorations");
            decoParent.transform.SetParent(root.transform, false);
            var pieces = new Transform[Decorations.Length];
            for (int i = 0; i < Decorations.Length; i++)
            {
                var d = Decorations[i];
                float ppu = d.pic.Contains("Flower") ? 420f : 120f;
                Transform t = MakeSprite($"{d.pic}_{i + 1:00}", d.pic, ppu, decoParent.transform,
                    new Vector3(d.x, d.y, 0f), d.angle, d.scale * DecoSize, 9);
                if (t == null) continue;
                var sway = t.gameObject.AddComponent<FloatingStone>();
                sway.floatHeight = 0.04f;
                sway.floatSide = 0f;
                sway.floatSpeed = 1.5f;
                sway.swingAngle = 6f;
                sway.enabled = false;            // TitleReveal turns it on after the piece pops out
                pieces[i] = t;
            }

            var reveal = root.AddComponent<TitleReveal>();
            reveal.eco = eco;
            reveal.quest = quest;
            reveal.decorations = pieces;
            reveal.landSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_bump.ogg");
            reveal.bloomSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_magic.ogg");

            // Link to the intro, so the title plays right after Tayin disappears
            var intro = Object.FindObjectOfType<global::IntroCutscene>();
            if (intro != null)
            {
                Undo.RecordObject(intro, "Link TitleReveal");
                intro.titleReveal = reveal;
                EditorUtility.SetDirty(intro);
            }
            else
            {
                Debug.LogWarning("IntroCutscene not found in this scene. Drag TitleGroup into its Title Reveal slot by hand.");
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            Debug.Log("Title and " + Decorations.Length + " decorations placed.");
        }

        private static Transform MakeSprite(string objName, string pic, float ppu, Transform parent,
            Vector3 pos, float angle, float scale, int order)
        {
            string path = Folder + pic + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("Missing picture: " + path);
                return null;
            }
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.SaveAndReimport();
            }

            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            sr.sortingOrder = order;
            return go.transform;
        }
    }
}
#endif
