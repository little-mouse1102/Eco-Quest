#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // EcoQuest > Build Loading Scene: makes Scenes/Loading.unity (not connected to any other scene yet).
    public static class LoadingSceneBuilder
    {
        const string Art = "Assets/_EcoQuest/Art/Loading/";
        const string ScenePath = "Assets/_EcoQuest/Scenes/Loading.unity";

        const float EarthRadius = 9f;       // world units
        const float EarthTop = -1.9f;       // y of the top of the Earth (where they walk)
        const float DiscPixels = 700f;      // radius of the round Earth inside its picture

        static Sprite S(string name) { return AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png"); }

        [MenuItem("EcoQuest/Build Loading Scene")]
        static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            MakeSprites();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.9f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            // sky
            var sky = MakeSprite("Sky", null, S("Sky"), Vector3.zero, -11);              // clear blue
            var skyDirty = MakeSprite("Sky_Dirty", null, S("Sky_Dirty"), Vector3.zero, -10); // grey, fades away

            // Earth: a turning root with the two pictures and everything that grows on it
            var earthRoot = new GameObject("Earth");
            float cy = EarthTop - EarthRadius;
            earthRoot.transform.position = new Vector3(0f, cy, 0f);
            earthRoot.transform.rotation = Quaternion.Euler(0f, 0f, -14f);  // turns about 28 degrees while loading, so the chosen part stays near the middle
            float es = EarthRadius / (DiscPixels / 100f);
            var dirty = MakeSprite("Earth_Dirty", earthRoot.transform, S("Earth_Dirty"), Vector3.zero, 0);
            dirty.transform.localScale = Vector3.one * es;
            dirty.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);   // the lower half of the dirty Earth faces up
            var clean = MakeSprite("Earth_Clean", earthRoot.transform, S("Earth_Clean"), Vector3.zero, 1);
            clean.transform.localScale = Vector3.one * es;
            clean.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);    // the upper-right part (flower meadow) faces up
            clean.color = new Color(1f, 1f, 1f, 0f);

            // things on the surface: angle from the top (clockwise), picture, height, rubbish?
            // only rubbish and three small flowers, placed on the part of the Earth that passes the top while loading
            // nothing extra on the surface: only the two Earth pictures change
            var items = new (float ang, string pic, float h, bool isTrash)[]
            {
            };
            var trash = new System.Collections.Generic.List<Transform>();
            var plants = new System.Collections.Generic.List<Transform>();
            foreach (var it in items)
            {
                var sp = S(it.pic);
                if (sp == null) continue;
                // a pivot holder sits on the surface; the picture stands on it with its bottom touching the ground
                var holder = new GameObject(it.pic);
                holder.transform.SetParent(earthRoot.transform, false);
                float a = it.ang * Mathf.Deg2Rad;
                holder.transform.localPosition = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * (EarthRadius - 0.05f);
                holder.transform.localRotation = Quaternion.Euler(0f, 0f, -it.ang);
                float s = it.h / sp.bounds.size.y;
                var pic = MakeSprite("Picture", holder.transform, sp, new Vector3(0f, it.h * 0.5f, 0f), it.isTrash ? 3 : 2);
                pic.transform.localScale = Vector3.one * s;
                (it.isTrash ? trash : plants).Add(holder.transform);
            }

            // Tayin and Ashi walking on the top
            var tayinFrames = new Sprite[12];
            for (int i = 0; i < 12; i++)
                tayinFrames[i] = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Characters/Tayin/Walk/Tayin_Walk_" + (i + 1).ToString("00") + ".png");
            var ashiFrames = new Sprite[6];
            for (int i = 0; i < 6; i++)
                ashiFrames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/_EcoQuest/Resources/Characters/Ashi/WalkCycle/AshiWalk_" + i.ToString("00") + ".png");
            var tayin = Character("Tayin", tayinFrames[0], -1.0f, 2.8f, 6);
            var ashi = Character("Ashi", ashiFrames[0], 1.25f, 1.5f, 6);
            // WalkCycle uses bottom-centre pivots. Keep the visible footprint of the old
            // centre-pivot step sprites: 1.5 units tall with the feet at y -2.45.
            ashi.transform.position = new Vector3(1.25f, -2.45f, 0f);

            // UI
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf");
            var canvasGo = new GameObject("LoadingUI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var dark = new Color(0.16f, 0.27f, 0.4f);
            Picture(canvasGo.transform, "LoadingWord", S("Loading_Word"), new Vector2(0.5f, 1f), new Vector2(-50f, -230f), 175f);   // bigger and lower
            var dots = new RectTransform[3];
            for (int i = 0; i < 3; i++)
                dots[i] = Picture(canvasGo.transform, "Dot" + (i + 1), S("Loading_Dot" + (i + 1)), new Vector2(0.5f, 1f),
                                  new Vector2(290f + i * 64f, -274f), 52f);

            var round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            var barBg = Box(canvasGo.transform, "Bar", round, new Color(1f, 1f, 1f, 0.9f),
                new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(760f, 38f));
            var bo = barBg.gameObject.AddComponent<Outline>();
            bo.effectColor = dark; bo.effectDistance = new Vector2(3f, -3f);
            var fill = Box(barBg.transform, "Fill", round, new Color(0.45f, 0.76f, 0.38f),
                new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(0f, 24f));
            fill.pivot = new Vector2(0f, 0.5f);
            var percent = Label(canvasGo.transform, "Percent", font, "0%", 40, Color.white, dark,
                new Vector2(0.5f, 1f), new Vector2(460f, -380f), new Vector2(150f, 60f));

            var tipText = Label(canvasGo.transform, "Tip", font, "", 36, Color.white, dark,
                new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(1500f, 110f));

            // the director
            var dirGo = new GameObject("LoadingDirector");
            var ls = dirGo.AddComponent<LoadingScreen>();
            // Loading/Saving play the classical track from Resources/LoadingClassical at runtime;
            // the old grass-step and meadow clips have been removed.
            ls.grassStep = null;
            ls.alternateGrassStep = null;
            ls.meadow = null;
            ls.earth = earthRoot.transform;
            ls.earthClean = clean;
            ls.earthDirty = dirty;
            ls.dirtyShrink = 0.995f;
            ls.sky = sky;
            ls.skyDirty = skyDirty;
            ls.dots = dots;
            ls.trash = trash.ToArray();
            ls.plants = plants.ToArray();
            ls.tayin = tayin; ls.tayinFrames = tayinFrames;
            ls.ashi = ashi; ls.ashiFrames = ashiFrames; ls.ashiFps = 10f;
            ls.barFill = fill; ls.barWidth = 740f;
            ls.percentText = percent; ls.loadingText = null; ls.tipText = tipText;
            ls.minTime = 2.5f; ls.demoTime = 3f;
            ls.tips = new[]
            {
                "Tip: Glass, fabric and aluminium cans go in the GREEN bin.",
                "Tip: Paper and cardboard go in the BLUE bin.",
                "Tip: Plastic bottles and bags go in the WHITE bin.",
                "Tip: Food waste and diapers go in the BLACK bin.",
                "Tip: Batteries and other dangerous waste go in the RED bin.",
                "Tip: Ashi barks 5 seconds before the tide comes. Listen!",
                "Tip: Something in the way? Press E to clear it, then E again to pick up the rubbish.",
                "Tip: Your backpack holds 4 items. Sort them before it gets full!",
            };

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Loading scene built: " + ScenePath + " (" + trash.Count + " rubbish, " + plants.Count + " plants)");
        }

        static SpriteRenderer MakeSprite(string name, Transform parent, Sprite sp, Vector3 localPos, int order)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;
            return sr;
        }

        static SpriteRenderer Character(string name, Sprite first, float x, float height, int order)
        {
            var sr = MakeSprite(name, null, first, Vector3.zero, order);
            if (first == null) return sr;
            float s = height / first.bounds.size.y;
            sr.transform.localScale = Vector3.one * s;
            float ground = EarthTop - EarthRadius + Mathf.Sqrt(EarthRadius * EarthRadius - x * x);
            float bottom = (first.bounds.center.y - first.bounds.extents.y) * s;   // where the picture's bottom is
            sr.transform.position = new Vector3(x, ground - bottom - 0.05f, 0f);
            return sr;
        }

        static Text Label(Transform parent, string name, Font font, string text, int size, Color c, Color outline,
                          Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.AddComponent<Text>();
            t.font = font; t.text = text; t.fontSize = size; t.color = c;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = go.AddComponent<Outline>();
            o.effectColor = outline; o.effectDistance = new Vector2(3f, -3f);
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.25f); sh.effectDistance = new Vector2(2f, -4f);
            return t;
        }

        static RectTransform Picture(Transform parent, string name, Sprite sp, Vector2 anchor, Vector2 pos, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            float w = sp != null ? height * sp.rect.width / sp.rect.height : height;
            rt.sizeDelta = new Vector2(w, height);
            var img = go.AddComponent<Image>();
            img.sprite = sp; img.preserveAspect = true; img.raycastTarget = false;
            return rt;
        }

        static RectTransform Box(Transform parent, string name, Sprite sp, Color c, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = sp; img.type = Image.Type.Sliced; img.color = c;
            return rt;
        }

        // make sure every picture in Art/Loading is a clean single sprite
        static void MakeSprites()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_EcoQuest/Art/Loading" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool change = imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single
                              || imp.maxTextureSize < 2048 || !imp.alphaIsTransparency;
                if (!change) continue;
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.maxTextureSize = 2048;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
        }
    }
}
#endif
