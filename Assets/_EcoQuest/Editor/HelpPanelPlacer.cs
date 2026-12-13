#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Help Panel.
    // Adds the round "?" button (top-right) and the help panel (About + Contact Us) to "LoginUI".
    // Safe to run again: if "HelpUI" is already there it only re-links and resizes the "?" button.
    public static class HelpPanelPlacer
    {
        private const string BtnArt = "Assets/_EcoQuest/Art/UI/Buttons/";
        private const string FontPath = "Assets/_EcoQuest/Art/UI/Fonts/Fredoka-SemiBold.ttf";
        private static readonly Color Ink = new Color(0.14f, 0.16f, 0.24f);
        private static readonly Color Green = new Color(0.36f, 0.62f, 0.22f);

        [MenuItem("EcoQuest/Place Help Panel")]
        public static void Place()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Place Help Panel."); return; }
            RegisterPanelPlacer.SetupSprite(BtnArt + "Button_Help.png");
            RegisterPanelPlacer.SetupSprite(BtnArt + "Button_EmailUs.png");
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

            GameObject ui = GameObject.Find("LoginUI");
            if (ui == null) { Debug.LogWarning("LoginUI not found."); return; }

            Transform existing = ui.transform.Find("HelpUI");
            HelpPanel hp;
            if (existing == null)
            {
                // "?" button in the top-right corner
                Sprite helpSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BtnArt + "Button_Help.png");
                Button help = RegisterPanelPlacer.MakeButton("HelpButton", helpSprite, ui.transform, Vector2.zero, 110f);
                Undo.RegisterCreatedObjectUndo(help.gameObject, "Place Help Panel");

                var root = new GameObject("HelpUI", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(root, "Place Help Panel");
                root.transform.SetParent(ui.transform, false);
                RegisterPanelPlacer.Stretch(root.GetComponent<RectTransform>());
                root.transform.SetAsLastSibling();          // on top of everything
                hp = root.AddComponent<HelpPanel>();
                hp.helpButton = help;

                var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
                dim.transform.SetParent(root.transform, false);
                RegisterPanelPlacer.Stretch(dim.GetComponent<RectTransform>());
                dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
                hp.dim = dim;

                var panel = RegisterPanelPlacer.NewImage("Panel", RegisterPanelPlacer.S("Panel"), root.transform, Vector2.zero, 740f);
                hp.panel = panel.rectTransform;
                Transform p = panel.transform;

                Heading("AboutTitle", "About", p, 272f, font);
                Body("AboutText", "Eco Quest\nA 2D adventure to clean up nature,\none level at a time.", p, 185f, 620f, 100f, 28, Ink, font);
                Body("MadeByTitle", "Made by", p, 112f, 620f, 44f, 32, Green, font);
                Body("TeamNames", "Xiao Jiayi, Li Xinyi, Hu Chang,\nWu Xinxu, Liu Yihan", p, 55f, 620f, 80f, 28, Ink, font);

                Heading("ContactTitle", "Contact Us", p, -40f, font);
                Body("ContactText", "Found a problem? Email us:", p, -108f, 620f, 44f, 28, Ink, font);
                hp.emailText = Body("EmailText", "ecoquest.game@gmail.com", p, -152f, 620f, 46f, 32, Green, font);

                Sprite emailSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BtnArt + "Button_EmailUs.png");
                hp.emailButton = RegisterPanelPlacer.MakeButton("EmailButton", emailSprite, p, new Vector2(0f, -250f), 260f);
                hp.closeButton = RegisterPanelPlacer.MakeButton("CloseButton", RegisterPanelPlacer.S("Button_Close"), p, new Vector2(322f, 312f), 78f);
            }
            else hp = existing.GetComponent<HelpPanel>();

            // small "?" tucked into the top-right corner
            if (hp.helpButton != null)
            {
                var hrt = (RectTransform)hp.helpButton.transform;
                Undo.RecordObject(hrt, "Place Help Panel");
                hrt.anchorMin = hrt.anchorMax = new Vector2(1f, 1f);
                hrt.pivot = new Vector2(1f, 1f);
                hrt.sizeDelta = new Vector2(78f, 78f * hrt.sizeDelta.y / hrt.sizeDelta.x);
                hrt.anchoredPosition = new Vector2(-22f, -22f);
            }

            // About line: break it by hand and never cut the last line off
            var about = hp.panel != null ? hp.panel.Find("AboutText") : null;
            if (about != null)
            {
                var t = about.GetComponent<Text>();
                Undo.RecordObject(t, "Place Help Panel");
                t.text = "Eco Quest\nA 2D adventure to clean up nature,\none level at a time.";
                t.fontSize = 27;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                EditorUtility.SetDirty(t);
            }

            Undo.RecordObject(hp, "Place Help Panel");
            hp.clickSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_EcoQuest/Audio/KenneyPlatformer/Sounds/sfx_select.ogg");
            EditorUtility.SetDirty(hp);

            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Selection.activeGameObject = hp.gameObject;
            Debug.Log("Help panel placed.");
        }

        // One even spacing for the whole panel: same gap under each title, same line gap, one bigger gap between the parts.
        [MenuItem("EcoQuest/Tidy Help Panel")]
        public static void Tidy()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
            GameObject ui = GameObject.Find("LoginUI");
            Transform p = ui != null ? ui.transform.Find("HelpUI/Panel") : null;
            if (p == null) { Debug.LogWarning("Help panel not found."); return; }
            //            name            centre y  height  font
            Row(p, "AboutTitle",   215f,  60f, 52);
            Row(p, "AboutText",    123f, 100f, 27);
            Row(p, "MadeByTitle",   43f,  36f, 30);
            Row(p, "TeamNames",    -14f,  66f, 27);
            Row(p, "ContactTitle",-107f,  60f, 52);
            Row(p, "ContactText", -167f,  36f, 27);
            Row(p, "EmailText",   -210f,  38f, 30);
            var btn = p.Find("EmailButton") as RectTransform;
            if (btn != null)
            {
                Undo.RecordObject(btn, "Tidy Help Panel");
                btn.sizeDelta = new Vector2(200f, 200f * btn.sizeDelta.y / btn.sizeDelta.x);
                btn.anchoredPosition = new Vector2(0f, -290f);
            }
            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Debug.Log("Help panel spacing tidied.");
        }

        static void Row(Transform p, string name, float y, float h, int size)
        {
            var rt = p.Find(name) as RectTransform;
            if (rt == null) return;
            Undo.RecordObject(rt, "Tidy Help Panel");
            rt.sizeDelta = new Vector2(640f, h);
            rt.anchoredPosition = new Vector2(0f, y);
            var t = rt.GetComponent<Text>();
            if (t != null)
            {
                Undo.RecordObject(t, "Tidy Help Panel");
                t.fontSize = size;
                t.lineSpacing = 1f;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                EditorUtility.SetDirty(t);
            }
        }

        // big white words with a green edge, like the other panel titles
        static void Heading(string name, string words, Transform parent, float y, Font font)
        {
            var t = Body(name, words, parent, y, 620f, 80f, 58, Color.white, font);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Green;
            o.effectDistance = new Vector2(3f, -3f);
        }

        static Text Body(string name, string words, Transform parent, float y, float w, float h, int size, Color color, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(0f, y);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.lineSpacing = 1.1f;
            t.text = words;
            return t;
        }
    }
}
#endif
