using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest.EditorTools
{
    // EcoQuest > Build New Year Victory Scene: makes the scene NewYear_Victory again from the start.
    // It also runs once by itself when the scene does not exist yet.
    public static class NewYearVictoryBuilder
    {
        const string ScenePath = "Assets/_EcoQuest/Scenes/NewYear_Victory.unity";
        const string Art = "Assets/_EcoQuest/Art/New_Year_Victory/";

        [InitializeOnLoadMethod]
        static void Once()
        {
            EditorApplication.delayCall += () =>
            {
                if (File.Exists(ScenePath)) AddToBuild();
                if (File.Exists(ScenePath) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path)) return;      // use the menu then
                Build();
            };
        }

        // the game can only open scenes that are in the Build Settings
        static void AddToBuild()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == ScenePath)) return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("EcoQuest/Build New Year Victory Scene")]
        static void Menu()
        {
            if (EditorApplication.isPlaying) return;
            if (SceneManager.GetSceneByPath(ScenePath).isLoaded)
            {
                EditorUtility.DisplayDialog("New Year Victory", "Please open another scene first.", "OK");
                return;
            }
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("New Year Victory",
                "This makes the scene again. Things moved by hand in it will be lost.", "Make again", "Cancel")) return;
            Build();
        }

        static void Build()
        {
            // made next to the open scene, so the open scene is not touched
            Scene before = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                Fill();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddToBuild();
                Debug.Log("NewYear_Victory: the scene is ready at " + ScenePath);
            }
            finally
            {
                SceneManager.SetActiveScene(before);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void Fill()
        {
            var cam = new GameObject("Main Camera", typeof(AudioListener)).AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(12, 18, 58, 255);

            var root = new GameObject("New Year Victory", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1810f, 1280f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var page = root.AddComponent<NewYearVictory>();
            page.finaleMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/SnowlightFinale.wav");
            page.finaleEffects = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/SnowlightFireworks.wav");

            // places are from the middle of the page, 1810 x 1280
            page.sky = Picture(root.transform, "Sky", Art + "Sky.png", 0f, 0f, 3000f, 1600f);
            var places = Group(root.transform, "Fireworks (move me)");
            page.behind = Sheet(root.transform, "Firework Lights");
            page.words = new[]
            {
                Word(root.transform, "Happy", 302f, 996f, 430f, 1.95f),
                Word(root.transform, "New_Year", 49f, 1378f, 368f, 2.75f)
            };
            page.letters = Sheet(root.transform, "Letter Sparks");
            page.ground = Group(root.transform, "Ground");
            Picture(page.ground, "Snow Hill", Art + "Snow_Hill.png", 0f, -620f, 3000f, 600f);
            const string Lamp = Art + "Snow_Lamp.png";
            Picture(page.ground, "Lamp Left", Lamp, -475f, -378f, 242f, 387f).localScale = new Vector3(-1f, 1f, 1f);
            Picture(page.ground, "Lamp Right", Lamp, 475f, -369.5f, 242f, 387f);
            page.tayinShadow = Picture(page.ground, "Tayin Shadow", Art + "Shadow.png", -95f, -498f, 190f, 34f);
            page.ashiShadow = Picture(page.ground, "Ashi Shadow", Art + "Shadow.png", 110f, -502f, 170f, 32f);
            page.tayin = Picture(page.ground, "Tayin", "Assets/_EcoQuest/Art/Characters/Tayin/Tayin_Back.png", -95f, -337.5f, 161f, 323f);
            const string Town = "Assets/_EcoQuest/Stories/Shared_Story/Resources/Shared_Story/";
            page.ashi = Picture(page.ground, "Ashi", Town + "Town_Ashi_Body.png", 110f, -399.5f, 155.3f, 215f);      // from behind, he looks up too
            var tail = Picture(page.ashi, "Tail", Town + "Town_Ashi_Tail.png", 0f, 0f, 0f, 0f);
            tail.pivot = new Vector2(.5026f, .125f);                // the root of the tail, it wags around this point
            Stretch(tail);
            page.snow = Sheet(root.transform, "Snow");
            page.flakes = Sheet(root.transform, "Snowflakes", "Snow_Flake.png");
            page.dark = Group(root.transform, "Dark").gameObject.AddComponent<Image>();
            page.dark.color = new Color32(12, 18, 58, 255);
            page.dark.raycastTarget = false;
            Stretch(page.dark.rectTransform);

            Color gold = new Color32(255, 206, 92, 255), pink = new Color32(255, 128, 176, 255), blue = new Color32(112, 214, 255, 255),
                green = new Color32(150, 232, 120, 255), purple = new Color32(196, 150, 255, 255);
            page.shots = new[]
            {
                Shot(places, 1, -670f, 390f, 380f, 1.05f, gold, pink), Shot(places, 2, 670f, 400f, 390f, 1.5f, blue, purple),
                Shot(places, 3, -740f, -105f, 250f, 2.45f, green, gold), Shot(places, 4, 740f, -105f, 256f, 2.85f, pink, gold),
                Shot(places, 5, -610f, 330f, 320f, 3.2f, purple, blue), Shot(places, 6, 620f, 360f, 320f, 3.65f, gold, green),
                Shot(places, 7, -745f, -90f, 250f, 4.3f, pink, purple), Shot(places, 8, 740f, -110f, 250f, 4.7f, blue, green),
                Shot(places, 9, -670f, 390f, 380f, 5.3f, gold, pink), Shot(places, 10, 670f, 400f, 390f, 5.65f, blue, purple)
            };
        }

        static NewYearVictory.Shot Shot(Transform parent, int number, float x, float y, float size, float time, Color outside, Color inside)
        {
            var rt = Group(parent, "Firework " + number);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(size, size);
            return new NewYearVictory.Shot { place = rt, time = time, outside = outside, inside = inside };
        }

        static NewYearVictory.Word Word(Transform parent, string file, float y, float w, float h, float time)
        {
            var light = Picture(parent, file.Replace('_', ' ') + " Light", Art + file + "_Light.png", 0f, y, w, h);
            return new NewYearVictory.Word
            {
                light = light.GetComponent<Image>(), time = time,
                sparks = AssetDatabase.LoadAssetAtPath<TextAsset>(Art + file + "_Sparks.txt")
            };
        }

        static RectTransform Group(Transform parent, string name)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static SparkSheet Sheet(Transform parent, string name, string light = "Spark.png")
        {
            var rt = Group(parent, name);
            Stretch(rt);
            var sheet = rt.gameObject.AddComponent<SparkSheet>();
            sheet.raycastTarget = false;
            sheet.spark = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + light);
            return sheet;
        }

        static RectTransform Picture(Transform parent, string name, string path, float x, float y, float w, float h)
        {
            var rt = Group(parent, name);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (image.sprite == null) Debug.LogWarning("NewYear_Victory: no picture at " + path);
            image.raycastTarget = false;
            return rt;
        }
    }
}
