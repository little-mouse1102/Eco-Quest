#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // EcoQuest > Build Map Scene: makes Scenes/Map.unity with the Home background picture and nothing else
    // (camera, canvas, background image, EventSystem). The map itself is built on top of this later.
    public static class MapSceneBuilder
    {
        const string Art = "Assets/_EcoQuest/Art/Home/";
        const string MapPath = "Assets/_EcoQuest/Scenes/Map.unity";
        static readonly string[] Pictures = { "Home_Background" };

        static Sprite S(string n) { return AssetDatabase.LoadAssetAtPath<Sprite>(Art + n + ".png"); }

        [MenuItem("EcoQuest/Build Map Scene")]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.Refresh();
            foreach (var n in Pictures)
            {
                var ti = AssetImporter.GetAtPath(Art + n + ".png") as TextureImporter;
                if (ti == null) { Debug.LogWarning("Missing picture: " + n); continue; }
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.55f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            var canvasGo = new GameObject("MapCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // the Home background picture, stretched over the whole screen
            var bgGo = new GameObject("HomeBackground", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.transform as RectTransform;
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bg = bgGo.GetComponent<Image>();
            bg.sprite = S("Home_Background");
            bg.raycastTarget = false;

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Directory.CreateDirectory(Path.GetDirectoryName(MapPath));
            EditorSceneManager.SaveScene(scene, MapPath);

            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == MapPath))
            {
                int home = list.FindIndex(s => s.path.EndsWith("/Home.unity"));
                var sc = new EditorBuildSettingsScene(MapPath, true);
                if (home >= 0) list.Insert(home + 1, sc); else list.Add(sc);
                EditorBuildSettings.scenes = list.ToArray();
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(MapPath, OpenSceneMode.Single);
            Debug.Log("Map scene built: " + MapPath);
        }
    }
}
#endif
