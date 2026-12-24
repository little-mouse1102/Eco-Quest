#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // EcoQuest > Build Victory Scene: (re)builds Scenes/Victory.unity, the shared victory page.
    // The UI is real scene objects (Canvas / Panel / texts / round avatars with Home-style rings / trophies / buttons),
    // so it can be opened and edited in Unity just like the Map scene.
    // The scene is loaded ADDITIVELY over the finished level, so the level stays visible behind it.
    public static class VictorySceneBuilder
    {
        const string FontPath = "Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf";
        const string ResVictory = "Assets/_EcoQuest/Resources/Victory/";
        const string ScenePath = "Assets/_EcoQuest/Scenes/Victory.unity";

        static readonly Color Green = new Color(0.36f, 0.62f, 0.22f);
        static readonly Color DarkGreen = new Color(0.25f, 0.45f, 0.12f);
        static readonly Color Gold = new Color(1f, 0.84f, 0.18f);
        static readonly Color DarkGold = new Color(0.38f, 0.24f, 0.04f);
        static readonly Color LabelBlue = new Color(0.25f, 0.45f, 0.67f);

        static Sprite S(string path) { return AssetDatabase.LoadAssetAtPath<Sprite>(path); }

        [MenuItem("EcoQuest/Build Victory Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            var panel = S(ResVictory + "Panel.png");
            var greenBtn = S(ResVictory + "Btn_Green.png");
            var blueBtn = S(ResVictory + "Btn_Blue.png");
            var maskCircle = S(ResVictory + "MaskCircle.png");
            var ringGold = S(ResVictory + "Ring_Gold.png");
            var ringGreen = S(ResVictory + "Ring_Green.png");
            var trophyClear = S(ResVictory + "Ach_Clear.png");
            var trophyPerfect = S(ResVictory + "Ach_PerfectSort.png");
            var trophyNoRespawn = S(ResVictory + "Ach_NoFail.png");
            var victoryWord = S(ResVictory + "Victory_Word.png");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.8f, 0.55f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            camGo.AddComponent<AudioListener>();

            var canvasGo = new GameObject("VictoryCanvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var vp = canvasGo.AddComponent<VictoryScene>();
            vp.victoryChime = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/UI/Victory/VictoryChime.ogg");
            vp.trophyChime = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/UI/Victory/TrophyChime.ogg");
            vp.sparkle = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/UI/Victory/VictorySparkle.wav");
            vp.tayinAvatars = new Sprite[5];
            vp.ashiAvatars = new Sprite[5];
            for (int t = 1; t <= 4; t++)
            {
                vp.tayinAvatars[t] = S(ResVictory + "Tayin_" + t + ".png");
                vp.ashiAvatars[t] = S(ResVictory + "Ashi_" + t + ".png");
            }

            // dim shade: the finished level stays visible behind it as this level's own background
            var shade = MakeImage(canvasGo.transform, "Shade", null, new Color(0f, 0f, 0f, 0.45f), Vector2.zero, Vector2.zero);
            Stretch(shade.rectTransform);
            shade.raycastTarget = true;
            var sb = shade.gameObject.AddComponent<Button>(); sb.transition = Selectable.Transition.None;

            // card
            float cw = 1020f;
            float ch = panel != null ? cw * panel.rect.height / panel.rect.width : cw;
            var card = MakeImage(shade.transform, "Panel", panel, Color.white, Vector2.zero, new Vector2(cw, ch));
            card.preserveAspect = true; card.raycastTarget = true;
            var cb = card.gameObject.AddComponent<Button>(); cb.transition = Selectable.Transition.None;
            var ct = card.transform;

            // the cut-out gold "Victory" word picture + level name (roomy vertical spacing)
            if (victoryWord != null)
            {
                vp.title = MakeImage(ct, "Title", victoryWord, Color.white, new Vector2(0f, ch * 0.36f), new Vector2(400f, 400f * victoryWord.rect.height / victoryWord.rect.width));
                vp.title.preserveAspect = true;
            }
            vp.levelName = MakeText(ct, "LevelName", "A Fresh Beginning", font, 34, Color.white, new Vector2(0f, ch * 0.255f), new Vector2(900f, 50f), TextAnchor.MiddleCenter, DarkGreen, 2f);
            vp.rewardTitle = MakeText(ct, "RewardTitle", "New Avatars Unlocked!", font, 32, Color.white, new Vector2(0f, ch * 0.205f), new Vector2(900f, 50f), TextAnchor.MiddleCenter, DarkGreen, 2f);

            // round reward avatars with Home's coloured rings (gold for Tayin, pale green for Ashi)
            float ay = ch * 0.088f;
            vp.tayinAvatar = MakeAvatar(ct, "TayinAvatar", maskCircle, ringGold, vp.tayinAvatars[1], -175f, ay, 160f, 190f);
            MakeText(ct, "TayinName", "Tayin", font, 28, Color.white, new Vector2(-175f, ay - 126f), new Vector2(260f, 40f), TextAnchor.MiddleCenter, DarkGreen, 2f);
            vp.ashiAvatar = MakeAvatar(ct, "AshiAvatar", maskCircle, ringGreen, vp.ashiAvatars[1], 175f, ay, 160f, 190f);
            MakeText(ct, "AshiName", "Ashi", font, 28, Color.white, new Vector2(175f, ay - 126f), new Vector2(260f, 40f), TextAnchor.MiddleCenter, DarkGreen, 2f);

            // achievements: trophy + its name underneath (earned = full colour, not earned = dimmed at run time)
            vp.achievementTitle = MakeText(ct, "AchievementsTitle", "Achievements", font, 34, Color.white, new Vector2(0f, -ch * 0.095f), new Vector2(900f, 50f), TextAnchor.MiddleCenter, Green, 2f);
            vp.achievementIcons = new Image[3];
            vp.achievementNames = new Text[3];
            Sprite[] trophies = { trophyClear, trophyPerfect, trophyNoRespawn };
            string[] trophyNames = { "Level Clear", "Perfect Sort", "No Respawn" };
            float ty = -ch * 0.215f;
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 285f;
                var row = new GameObject("Trophy" + i, typeof(RectTransform));
                row.transform.SetParent(ct, false);
                var rrt = (RectTransform)row.transform;
                rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f); rrt.pivot = new Vector2(0.5f, 0.5f);
                rrt.anchoredPosition = new Vector2(x, ty); rrt.sizeDelta = new Vector2(220f, 220f);
                vp.achievementIcons[i] = MakeImage(row.transform, "Trophy", trophies[i], Color.white, new Vector2(0f, 22f), new Vector2(130f, 148f));
                vp.achievementIcons[i].preserveAspect = true;
                vp.achievementNames[i] = MakeText(row.transform, "Name", trophyNames[i], font, 26, Color.white, new Vector2(0f, -94f), new Vector2(240f, 34f), TextAnchor.MiddleCenter, DarkGreen, 2f);
            }

            // buttons: Next Level + Home (no Map button)
            float by = -ch * 0.405f;
            Text nextLabel;
            vp.nextButton = MakeButton(ct, greenBtn, "NextButton", "Next Level", font, DarkGreen, new Vector2(-140f, by), 240f, out nextLabel);
            Text homeLabel;
            vp.homeButton = MakeButton(ct, blueBtn, "HomeButton", "Home", font, LabelBlue, new Vector2(140f, by), 230f, out homeLabel);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            EnsureInBuildSettings("Assets/_EcoQuest/Scenes/Victory.unity");
            Debug.Log("Victory scene built: " + ScenePath);
        }

        static void EnsureInBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == path))
                list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static Image MakeImage(Transform parent, string name, Sprite sp, Color c, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>(); im.sprite = sp; im.color = c; im.raycastTarget = false;
            var rt = im.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return im;
        }

        // round avatar: high-res circle mask (invisible) + the square avatar inside + Home's coloured ring on top
        static Image MakeAvatar(Transform parent, string name, Sprite maskCircle, Sprite ring, Sprite avatarSprite, float x, float y, float size, float ringSize)
        {
            var maskRoot = MakeImage(parent, name + "Mask", maskCircle, Color.white, new Vector2(x, y), new Vector2(size, size));
            var mask = maskRoot.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            var avatar = MakeImage(maskRoot.transform, name, avatarSprite, Color.white, Vector2.zero, new Vector2(size, size));
            avatar.preserveAspect = true;
            var ringIm = MakeImage(parent, name + "Ring", ring, Color.white, new Vector2(x, y), new Vector2(ringSize, ringSize));
            ringIm.preserveAspect = true;
            return avatar;
        }

        static Text MakeText(Transform parent, string name, string text, Font font, int size, Color col, Vector2 pos, Vector2 box, TextAnchor align, Color? outline, float dist)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            if (outline.HasValue)
            {
                var o = go.AddComponent<Outline>(); o.effectColor = outline.Value; o.effectDistance = new Vector2(dist, -dist);
            }
            return t;
        }

        static Button MakeButton(Transform parent, Sprite pic, string name, string label, Font font, Color edge, Vector2 pos, float w, out Text labelText)
        {
            var im = MakeImage(parent, name, pic, Color.white, pos, pic != null ? new Vector2(w, w * pic.rect.height / pic.rect.width) : new Vector2(w, w * 0.4f));
            im.preserveAspect = true; im.raycastTarget = true;
            labelText = MakeText(im.transform, "Label", label, font, 40, Color.white, new Vector2(0f, 4f), im.rectTransform.sizeDelta, TextAnchor.MiddleCenter, edge, 3f);
            var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im;
            return b;
        }
    }
}
#endif
