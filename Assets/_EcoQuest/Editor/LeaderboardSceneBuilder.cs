#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Slot = EcoQuest.LeaderboardScene.Slot;

namespace EcoQuest
{
    public static class LeaderboardSceneBuilder
    {
        const string Art = "Assets/_EcoQuest/Resources/Leaderboard/";
        const string ScenePath = "Assets/_EcoQuest/Scenes/leaderboard.unity";
        static Font font;

        [MenuItem("EcoQuest/Build Leaderboard Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(AudioListener)).AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.cullingMask = 0;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.03f, .04f, .12f);

            var root = new GameObject("Leaderboard", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(2360, 1690);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var page = root.AddComponent<LeaderboardScene>();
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
            var sky = Box(root.transform, "Night sky", 0, 0, 0, 0);
            sky.anchorMin = Vector2.zero; sky.anchorMax = Vector2.one;
            page.sky = sky.gameObject.AddComponent<RawImage>();
            page.sky.raycastTarget = true;
            var panel = page.board = Picture(root.transform, "leaderboard_bg", 0, 0, 2360, 1690);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
            panel.anchoredPosition = Vector2.zero;

            // Pixel coordinates in the supplied 2360 x 1690 design, including sprite padding.
            var hit = Box(panel, "Close to Home", 2224, 384, 122, 122).gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            page.close = hit.gameObject.AddComponent<Button>();
            page.close.targetGraphic = hit;
            page.podium = new[] { Card(panel, "card_1st", 830, 373, true),
                Card(panel, "card_2nd", 215, 519, false), Card(panel, "card_3rd", 1545, 519, false) };

            var view = Box(panel, "Ranks 4 onwards", 112, 1003, 2136, 596);
            var scroll = page.scroll = view.gameObject.AddComponent<ScrollRect>();
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear;
            scroll.viewport = view;
            scroll.content = Box(view, "Entries", 0, 0, 2136, 596);
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 190;
            page.rows = new Slot[4];
            for (int i = 0; i < 4; i++)
            {
                var row = Picture(scroll.content, "row_blank", 0, i * 190, 2136, 216);
                row.name = "Rank " + (4+i);
                var rank = Label(row, "Rank", 133, 97, 94, 76, 62);
                rank.color = Color.white;
                var stroke = rank.gameObject.AddComponent<Outline>();
                stroke.effectColor = new Color32(62, 118, 36, 255);
                stroke.effectDistance = new Vector2(4, -4);
                var slot = new Slot { rank = rank, id = Label(row, "ID", 844, 99, 510, 58, 45),
                    trash = Label(row, "Trash", 1449, 99, 240, 58, 45), time = Label(row, "Time", 1904, 99, 260, 58, 45) };
                slot.portrait = Portrait(row, 313, 97, 115);
                slot.Put(i+3, null);
                page.rows[i] = slot;
                if (i == 3) row.gameObject.SetActive(false);
            }
            page.status = Label(panel, "Connection", 1180, 1589, 1400, 42, 31);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        static Slot Card(Transform panel, string name, int x, int y, bool gold)
        {
            var card = Picture(panel, name, x, y, gold ? 665 : 575, gold ? 659 : 513);
            var slot = new Slot();
            Text Field(string key, int line) => gold ? Label(card, key, 415, 375 + 76*line, 294, 55, 43)
                : Label(card, key, 355, 277 + 63*line, 242, 48, 37);
            slot.id = Field("ID", 0); slot.trash = Field("Trash", 1); slot.time = Field("Time", 2);
            slot.portrait = gold ? Portrait(card, 350, 228, 166) : Portrait(card, 300, 164, 133);
            slot.Put(0, null);
            return slot;
        }

        static Image Portrait(Transform parent, float x, float y, float size)
        {
            var circle = Box(parent, "Portrait", x-size/2, y-size/2, size, size);
            var mask = circle.gameObject.AddComponent<Image>();
            mask.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_EcoQuest/Art/Home/Mask_Circle.png");
            mask.raycastTarget = false;
            circle.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var face = Box(circle, "Face", 0, 0, size, size).gameObject.AddComponent<Image>();
            face.raycastTarget = false;
            circle.gameObject.SetActive(false);
            return face;
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static RectTransform Picture(Transform parent, string name, int x, int y, int w, int h)
        {
            var rt = Box(parent, name, x, y, w, h);
            var pic = rt.gameObject.AddComponent<Image>();
            pic.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");
            pic.raycastTarget = false;
            return rt;
        }

        static Text Label(Transform parent, string key, float x, float y, float w, float h, int size)
        {
            var label = Box(parent, key, x-w/2, y-h/2, w, h).gameObject.AddComponent<Text>();
            label.font = font;
            label.color = new Color32(126, 83, 44, 255);
            label.alignment = TextAnchor.MiddleCenter;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = size;
            return label;
        }
    }
}
#endif
