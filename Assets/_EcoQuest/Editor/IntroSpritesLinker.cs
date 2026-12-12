#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Link Intro Sprites.
    // Sets the size of the back-view pictures to match Tayin's other pictures,
    // and gives IntroCutscene the walk, stand, back and surprised pictures. Moves nothing.
    public static class IntroSpritesLinker
    {
        private const string Folder = "Assets/_EcoQuest/Art/Characters/Tayin/";

        [MenuItem("EcoQuest/Link Intro Sprites")]
        public static void Link()
        {
            SetPixelsPerUnit(Folder + "Tayin_Back.png", 430f);            // same body height as Tayin_Idle
            SetPixelsPerUnit(Folder + "Tayin_Back_Surprised.png", 420f);
            for (int i = 1; i <= 12; i++)
                SetPixelsPerUnit(Folder + $"Walk/Tayin_Walk_{i:00}.png", 100f);   // same as Tayin_Idle

            var intro = Object.FindObjectOfType<global::IntroCutscene>();
            if (intro == null) { Debug.LogWarning("IntroCutscene not found in this scene."); return; }
            Undo.RecordObject(intro, "Link Intro Sprites");
            var frames = new System.Collections.Generic.List<Sprite>();
            for (int i = 1; i <= 12; i++)
            {
                Sprite f = Load($"Walk/Tayin_Walk_{i:00}.png");
                if (f != null) frames.Add(f);
            }
            intro.walkFrames = frames.ToArray();
            intro.standSprite = Load("Tayin_Idle.png");
            intro.backSprite = Load("Tayin_Back.png");
            intro.surprisedSprite = Load("Tayin_Back_Surprised.png");
            intro.suckTime = 0.6f;     // faster pull into the portal
            intro.frameTime = 0.06f;   // 12 walk frames, about 16 per second
            EditorUtility.SetDirty(intro);
            EditorSceneManager.MarkSceneDirty(intro.gameObject.scene);
            Debug.Log("Intro sprites linked: walk frames " + intro.walkFrames.Length + ", stand " + (intro.standSprite != null)
                + ", back " + (intro.backSprite != null) + ", surprised " + (intro.surprisedSprite != null));
        }

        private static Sprite Load(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + file);

        private static void SetPixelsPerUnit(string path, float ppu)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogWarning("Missing picture: " + path); return; }
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.SaveAndReimport();
            }
        }
    }
}
#endif
