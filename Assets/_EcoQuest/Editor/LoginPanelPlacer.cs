#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Log In Panel.
    // Run after Place Register Panel. It:
    //   1. adds a "Remember me" box to the Register panel (and moves its error line and button down a little)
    //   2. makes the Log in panel as a copy of the Register panel, with the Log in button
    //   3. adds the Start button and "Switch account" for the "Welcome back" screen
    // Run it once. Parts that are already there are only re-linked, not moved.
    public static class LoginPanelPlacer
    {
        private const string RegArt = "Assets/_EcoQuest/Art/UI_Login_HUD/Register/";
        private const string BtnArt = "Assets/_EcoQuest/Art/UI_Login_HUD/Buttons/";
        private const string FontPath = "Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf";
        private static readonly Color Green = new Color(0.27f, 0.50f, 0.20f);

        [MenuItem("EcoQuest/Place Log In Panel")]
        public static void Place()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Place Log In Panel."); return; }
            RegisterPanelPlacer.SetupSprite(RegArt + "CheckBox_Empty.png");
            RegisterPanelPlacer.SetupSprite(RegArt + "CheckBox_Ticked.png");
            RegisterPanelPlacer.SetupSprite(BtnArt + "Button_Start.png");
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

            GameObject ui = GameObject.Find("LoginUI");
            Transform regUi = ui != null ? ui.transform.Find("RegisterUI") : null;
            if (regUi == null) { Debug.LogWarning("RegisterUI not found. Run Place Login Buttons and Place Register Panel first."); return; }
            LoginMenu menu = ui.GetComponent<LoginMenu>();
            RegisterPanel reg = regUi.GetComponent<RegisterPanel>();
            Transform regPanel = regUi.Find("Panel");

            // 1. Remember me on the Register panel
            if (reg.rememberToggle == null)
            {
                Undo.RecordObject(reg, "Place Log In Panel");
                reg.rememberToggle = NewToggle(regPanel, new Vector2(-115, -85), font);
                Move(regPanel, "ErrorText", new Vector2(0, -135));
                Move(regPanel, "CreateButton", new Vector2(0, -238));
                EditorUtility.SetDirty(reg);
            }

            // 2. Log in panel = copy of the Register panel
            Transform logUi = ui.transform.Find("LoginPanelUI");
            RegisterPanel log;
            if (logUi == null)
            {
                GameObject copy = Object.Instantiate(regUi.gameObject, ui.transform);
                copy.name = "LoginPanelUI";
                Undo.RegisterCreatedObjectUndo(copy, "Place Log In Panel");
                copy.transform.SetSiblingIndex(regUi.GetSiblingIndex() + 1);
                log = copy.GetComponent<RegisterPanel>();
                log.loginMode = true;

                // swap the Create button for the Log in button
                Transform btn = copy.transform.Find("Panel/CreateButton");
                btn.name = "LoginButton";
                Sprite logSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BtnArt + "Button_LogIn.png");
                btn.Find("Art").GetComponent<Image>().sprite = logSprite;
                var brt = (RectTransform)btn;
                brt.sizeDelta = new Vector2(300f, 300f * logSprite.rect.height / logSprite.rect.width);
            }
            else log = logUi.GetComponent<RegisterPanel>();

            // 3. Welcome back screen: text, Start, Switch account
            Transform w = ui.transform.Find("WelcomeText");
            if (w != null && ui.transform.Find("StartButton") == null)
            {
                Undo.RecordObject(w, "Place Log In Panel");
                ((RectTransform)w).anchoredPosition = new Vector2(0, -255);
                ((RectTransform)w).sizeDelta = new Vector2(1500, 140);
                var wt = w.GetComponent<Text>();
                Undo.RecordObject(wt, "Place Log In Panel");
                wt.fontSize = 88;                      // bigger "Welcome" line
                EditorUtility.SetDirty(wt);
            }

            Transform sb = ui.transform.Find("StartButton");
            Button start;
            if (sb == null)
            {
                Sprite startSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BtnArt + "Button_Start.png");
                start = RegisterPanelPlacer.MakeButton("StartButton", startSprite, ui.transform, new Vector2(0, -375), 320f);
                Undo.RegisterCreatedObjectUndo(start.gameObject, "Place Log In Panel");
                start.transform.SetSiblingIndex(regUi.GetSiblingIndex());
            }
            else start = sb.GetComponent<Button>();

            Transform swb = ui.transform.Find("SwitchButton");
            Button sw;
            if (swb == null)
            {
                sw = NewTextButton("SwitchButton", "Switch account", ui.transform, new Vector2(0, -478), font);
                Undo.RegisterCreatedObjectUndo(sw.gameObject, "Place Log In Panel");
                sw.transform.SetSiblingIndex(regUi.GetSiblingIndex());
            }
            else sw = swb.GetComponent<Button>();

            if (menu != null)
            {
                Undo.RecordObject(menu, "Place Log In Panel");
                menu.loginPanel = log;
                menu.startButton = start;
                menu.switchButton = sw;
                if (string.IsNullOrEmpty(menu.nextScene)) menu.nextScene = "Level1_AFreshBeginning";
                EditorUtility.SetDirty(menu);
            }
            EditorUtility.SetDirty(log);

            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Selection.activeGameObject = log.gameObject;
            Debug.Log("Log in panel placed. Remember me: " + (reg.rememberToggle != null) + ", menu linked: " + (menu != null));
        }

        static void Move(Transform parent, string child, Vector2 pos)
        {
            var t = parent.Find(child) as RectTransform;
            if (t == null) return;
            Undo.RecordObject(t, "Place Log In Panel");
            t.anchoredPosition = pos;
        }

        static Toggle NewToggle(Transform parent, Vector2 pos, Font font)
        {
            var root = new GameObject("RememberToggle", typeof(RectTransform), typeof(Toggle));
            Undo.RegisterCreatedObjectUndo(root, "Place Log In Panel");
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(330, 52);
            rt.anchoredPosition = pos;

            var box = RegisterPanelPlacer.NewImage("Box", RegisterPanelPlacer.S("CheckBox_Empty"), root.transform, Vector2.zero, 0f, 50f);
            var brt = box.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = Vector2.zero;
            box.raycastTarget = true;

            var tick = RegisterPanelPlacer.NewImage("Tick", RegisterPanelPlacer.S("CheckBox_Ticked"), box.transform, Vector2.zero, 0f, 50f);
            RegisterPanelPlacer.Stretch(tick.rectTransform);

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(root.transform, false);
            var lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(64f, 0f); lrt.offsetMax = Vector2.zero;
            var label = labelGo.GetComponent<Text>();
            label.font = font; label.fontSize = 30; label.color = Green;
            label.alignment = TextAnchor.MiddleLeft; label.text = "Remember me";

            var toggle = root.GetComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = tick;
            toggle.isOn = true;
            var nav = toggle.navigation; nav.mode = Navigation.Mode.None; toggle.navigation = nav;
            return toggle;
        }

        static Button NewTextButton(string name, string words, Transform parent, Vector2 pos, Font font)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Button), typeof(ButtonJuice));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(380, 60);
            rt.anchoredPosition = pos;

            var art = new GameObject("Art", typeof(RectTransform), typeof(Text), typeof(Outline));
            art.transform.SetParent(root.transform, false);
            var artRt = art.GetComponent<RectTransform>();
            RegisterPanelPlacer.Stretch(artRt);
            var text = art.GetComponent<Text>();
            text.font = font; text.fontSize = 34; text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter; text.text = words;
            var o = art.GetComponent<Outline>();
            o.effectColor = new Color(0.12f, 0.25f, 0.45f); o.effectDistance = new Vector2(2, -2);

            var button = root.GetComponent<Button>();
            button.targetGraphic = text;
            var colors = button.colors;
            colors.highlightedColor = new Color(1f, 1f, 0.8f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            button.colors = colors;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            root.GetComponent<ButtonJuice>().art = artRt;
            return button;
        }
    }
}
#endif
