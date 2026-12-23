#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Title Characters.
    // Sits Tayin on the "E" and Ashi on the "Q". They are children of the words,
    // so they fall in together with "Eco" and "Quest". Does not touch the flowers and leaves.
    public static class TitleCharactersPlacer
    {
        private const string Folder = "Assets/_EcoQuest/Art/UI_Login_HUD/Title/";

        [MenuItem("EcoQuest/Place Title Characters")]
        public static void Place()
        {
            GameObject eco = GameObject.Find("TitleGroup/Eco");
            GameObject quest = GameObject.Find("TitleGroup/Quest");
            if (eco == null || quest == null)
            {
                Debug.LogWarning("TitleGroup/Eco or TitleGroup/Quest not found. Run Place Title And Flowers first.");
                return;
            }

            // Tayin sits on top of the "E", legs hanging in front of it
            Make("Title_Tayin", 700f, eco.transform, new Vector3(-1.36f, 1.22f, 0f));
            // Ashi leans on top of the "Q", paws over its edge
            Make("Title_Ashi", 740f, quest.transform, new Vector3(-2.26f, 1.36f, 0f));

            LinkAnimations();
            EditorSceneManager.MarkSceneDirty(eco.scene);
            Debug.Log("Tayin placed on E, Ashi placed on Q.");
        }

        // Gives TitleReveal the climbing and jumping pictures of Tayin, without moving anything.
        [MenuItem("EcoQuest/Link Title Character Animations")]
        public static void LinkAnimations()
        {
            var reveal = Object.FindObjectOfType<TitleReveal>();
            if (reveal == null) { Debug.LogWarning("TitleReveal not found."); return; }
            Undo.RecordObject(reveal, "Link Title Character Animations");
            reveal.tayinClimb = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Tayin/Tayin_Climb.png");
            reveal.tayinJump = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Tayin/Tayin_Jump.png");
            EditorUtility.SetDirty(reveal);
            EditorSceneManager.MarkSceneDirty(reveal.gameObject.scene);
            Debug.Log("Linked Tayin climb: " + (reveal.tayinClimb != null) + ", jump: " + (reveal.tayinJump != null));
        }

        private static void Make(string pic, float ppu, Transform word, Vector3 localPos)
        {
            Transform old = word.Find(pic);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            string path = Folder + pic + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("Missing picture: " + path);
                return;
            }
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.SaveAndReimport();
            }

            var go = new GameObject(pic);
            Undo.RegisterCreatedObjectUndo(go, "Place Title Characters");
            go.transform.SetParent(word, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            sr.sortingOrder = 11;   // in front of the words (10) and the flowers (9)
        }
    }
}
#endif
