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
    // EcoQuest > Build Map Scene: rebuilds Scenes/Map.unity from scratch.
    // Blue floral background, MapUI (MapMenu builds the scroll, colour zones, level objects and litter
    // at run time), the same red "?" help panel as Login / Home, and an EventSystem.
    // Positions of the colour zones and the cut-out objects come from Art/Map/Map_Layout.json.
    public static class MapSceneBuilder
    {
        const string ArtMap = "Assets/_EcoQuest/Art/Map/";
        const string ArtHome = "Assets/_EcoQuest/Art/Home/";
        const string ArtTrash = "Assets/_EcoQuest/Art/Trash/";
        const string FontPath = "Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf";
        const string MapPath = "Assets/_EcoQuest/Scenes/Map.unity";

        [System.Serializable] class Box { public int x, y, w, h; }
        [System.Serializable] class Part { public string name; public int level; public int x, y, w, h; public float px, py, scale; }
        [System.Serializable] class LayoutFile { public Box[] zones; public Part[] parts; }

        static Sprite S(string path) { return AssetDatabase.LoadAssetAtPath<Sprite>(path); }

        // readable = true for the level objects, so only their drawn pixels react to the mouse
        static void MakeSprite(string path, bool readable = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("Missing picture: " + path); return; }
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.maxTextureSize = 2048;
            ti.isReadable = readable;
            // no compression for the map pictures, so they stay sharp
            if (readable || path.StartsWith(ArtMap)) ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        [MenuItem("EcoQuest/Build Map Scene")]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssetDatabase.Refresh();

            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(ArtMap + "Map_Layout.json");
            if (json == null) { Debug.LogError("Missing " + ArtMap + "Map_Layout.json"); return; }
            var lay = JsonUtility.FromJson<LayoutFile>(json.text);

            foreach (var n in new[] { "Map_Background", "Map_Grey", "Map_Roller_L", "Map_Roller_R",
                                      "Map_Zone1", "Map_Zone2", "Map_Zone3", "Map_Zone4", "Map_Back", "Map_Title", "Map_Window" })
                MakeSprite(ArtMap + n + ".png");
            foreach (var p in lay.parts)
            {
                MakeSprite(ArtMap + "Stops/" + p.name + ".png", true);
                MakeSprite(ArtMap + "Stops/" + p.name + "_Grey.png", true);
            }
            foreach (var tn in MapMenu.TrashNames)
            {
                MakeSprite(ArtTrash + tn + ".png");
                MakeSprite(ArtMap + "TrashGrey/TrashGrey_" + tn + ".png");
            }
            MakeSprite(ArtHome + "Btn_Gold.png");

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

            // the blue floral background, stretched over the whole screen
            var bgGo = new GameObject("HomeBackground", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.transform as RectTransform;
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bg = bgGo.GetComponent<Image>();
            bg.sprite = S(ArtMap + "Map_Background.png");
            bg.raycastTarget = false;

            var uiGo = new GameObject("MapUI", typeof(RectTransform));
            uiGo.transform.SetParent(canvasGo.transform, false);
            var uiRt = uiGo.transform as RectTransform;
            uiRt.anchorMin = Vector2.zero; uiRt.anchorMax = Vector2.one;
            uiRt.offsetMin = Vector2.zero; uiRt.offsetMax = Vector2.zero;
            var map = uiGo.AddComponent<MapMenu>();
            map.scrollSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/UI/Map/MapScrollOpen.wav");
            map.font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            map.greySprite = S(ArtMap + "Map_Grey.png");
            map.rollLeftSprite = S(ArtMap + "Map_Roller_L.png");
            map.rollRightSprite = S(ArtMap + "Map_Roller_R.png");
            map.zoneSprites = new Sprite[4];
            map.zoneRects = new Rect[4];
            for (int i = 0; i < 4; i++)
            {
                map.zoneSprites[i] = S(ArtMap + "Map_Zone" + (i + 1) + ".png");
                var z = lay.zones[i];
                map.zoneRects[i] = new Rect(z.x, z.y, z.w, z.h);
            }
            int count = lay.parts.Length;
            map.partSprites = new Sprite[count]; map.partGreySprites = new Sprite[count];
            map.partLevels = new int[count]; map.partRects = new Rect[count];
            map.partPivots = new Vector2[count]; map.partScales = new float[count];
            for (int i = 0; i < count; i++)
            {
                var p = lay.parts[i];
                map.partSprites[i] = S(ArtMap + "Stops/" + p.name + ".png");
                map.partGreySprites[i] = S(ArtMap + "Stops/" + p.name + "_Grey.png");
                map.partLevels[i] = p.level;
                map.partRects[i] = new Rect(p.x, p.y, p.w, p.h);
                map.partPivots[i] = new Vector2(p.px, p.py);
                map.partScales[i] = p.scale;
            }
            map.trashSprites = MapMenu.TrashNames.Select(t => S(ArtTrash + t + ".png")).ToArray();
            map.trashGreySprites = MapMenu.TrashNames.Select(t => S(ArtMap + "TrashGrey/TrashGrey_" + t + ".png")).ToArray();
            map.goldButton = S(ArtHome + "Btn_Gold.png");
            map.backSprite = S(ArtMap + "Map_Back.png");
            map.titleSprite = S(ArtMap + "Map_Title.png");
            map.windowSprite = S(ArtMap + "Map_Window.png");
            map.levelScenes = new[] { "Level1_AFreshBeginning", "Level2_WaterwayCleanup", "Level3_TidalCavern", "Level4_Stoneworks" };
            map.homeScene = "Home";

            // the same red "?" help button and About / Contact Us panel as Login and Home (top-right corner)
            HelpPanelPlacer.BuildInto(canvasGo.transform);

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
