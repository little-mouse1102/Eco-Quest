#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    public static class LeaderboardSceneBuilder
    {
        const string ScenePath = "Assets/_EcoQuest/Scenes/leaderboard.unity";

        [MenuItem("EcoQuest/Build Leaderboard Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(AudioListener)).AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(12, 18, 58, 255);

            var root = new GameObject("Leaderboard", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1810, 1280);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var page = root.AddComponent<LeaderboardScene>();
            page.rocketSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/DistantRocket.wav");
            page.burstSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/DistantBurst.wav");
            page.podiumChimes = new AudioClip[]
            {
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/PodiumGold.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/PodiumSilver.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/NewYearVictory/PodiumBronze.wav"),
            };
            // Use the same sprite references as Profile, including the two default portraits.
            var home = EditorSceneManager.OpenScene("Assets/_EcoQuest/Scenes/Home.unity", OpenSceneMode.Additive);
            try
            {
                foreach (var item in home.GetRootGameObjects())
                {
                    var profile = item.GetComponentInChildren<ProfilePanel>(true);
                    if (!profile) continue;
                    page.tayin = profile.tayin;
                    page.ashi = profile.ashi;
                    break;
                }
            }
            finally { EditorSceneManager.CloseScene(home, true); }
            if (page.tayin == null || page.ashi == null) throw new System.InvalidOperationException("Profile sprites missing");
            // LeaderboardScene.cs builds the page itself. It only needs the pictures of NewYear_Victory.
            const string Night = "Assets/_EcoQuest/Art/New_Year_Victory/";
            page.sky = AssetDatabase.LoadAssetAtPath<Sprite>(Night + "Sky.png");
            page.hill = AssetDatabase.LoadAssetAtPath<Sprite>(Night + "Snow_Hill.png");
            page.flake = AssetDatabase.LoadAssetAtPath<Texture2D>(Night + "Snow_Flake.png");
            page.bark = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/Ashi/dog_barking_mono.wav");
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
