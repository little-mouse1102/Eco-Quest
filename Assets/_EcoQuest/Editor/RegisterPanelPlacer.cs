#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Register Panel.
    // Builds the register panel inside "LoginUI" (run Place Login Buttons first).
    // Run it once. If "RegisterUI" is already there it only re-links, and moves nothing.
    public static class RegisterPanelPlacer
    {
        private const string Art = "Assets/_EcoQuest/Art/UI_Login_HUD/Register/";
        private const string FontPath = "Assets/_EcoQuest/Art/UI_Login_HUD/Fonts/Fredoka-SemiBold.ttf";
        private const string Sounds = "Assets/_EcoQuest/Audio/KenneyPlatformer/Sounds/";
        private static readonly Color Ink = new Color(0.14f, 0.16f, 0.24f);      // typed text: dark navy
        private static readonly Color Red = new Color(0.86f, 0.18f, 0.18f);

        [MenuItem("EcoQuest/Place Register Panel")]
        public static void Place()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Place Register Panel."); return; }

            string[] names = { "Panel", "InputBox", "Hint_Name", "Hint_Password", "Label_Name", "Label_Password",
                               "Button_Close", "Button_Create", "Eye_Open", "Eye_Closed", "Error_Password8" };
            foreach (var n in names) SetupSprite(Art + n + ".png");
            SetupFont();
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);

            GameObject ui = GameObject.Find("LoginUI");
            if (ui == null) { Debug.LogWarning("LoginUI not found. Run EcoQuest > Place Login Buttons first."); return; }
            LoginMenu menu = ui.GetComponent<LoginMenu>();

            Transform existing = ui.transform.Find("RegisterUI");
            RegisterPanel rp;
            if (existing == null)
            {
                var root = new GameObject("RegisterUI", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(root, "Place Register Panel");
                root.transform.SetParent(ui.transform, false);
                Stretch(root.GetComponent<RectTransform>());
                rp = root.AddComponent<RegisterPanel>();

                // dark layer behind the panel, also stops clicks reaching the buttons behind
                var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
                dim.transform.SetParent(root.transform, false);
                Stretch(dim.GetComponent<RectTransform>());
                dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
                rp.dim = dim;

                // the board
                Sprite panelSprite = S("Panel");
                var panel = NewImage("Panel", panelSprite, root.transform, Vector2.zero, 740f);
                rp.panel = panel.rectTransform;
                Transform p = panel.transform;

                NewImage("Label_Name", S("Label_Name"), p, new Vector2(-185, 218), 0f, 56f);
                rp.nameField = NewInput("NameField", p, new Vector2(0, 148), S("Hint_Name"), font, false, 16);

                NewImage("Label_Password", S("Label_Password"), p, new Vector2(-142, 58), 0f, 56f);
                rp.passwordField = NewInput("PasswordField", p, new Vector2(0, -12), S("Hint_Password"), font, true, 20);

                rp.eyeButton = MakeButton("EyeButton", S("Eye_Closed"), rp.passwordField.transform, new Vector2(232, 0), 62f);
                rp.eyeImage = rp.eyeButton.transform.Find("Art").GetComponent<Image>();

                var err = new GameObject("ErrorText", typeof(RectTransform), typeof(Text), typeof(Shadow));
                err.transform.SetParent(p, false);
                var errRt = err.GetComponent<RectTransform>();
                errRt.sizeDelta = new Vector2(620, 46);
                errRt.anchoredPosition = new Vector2(0, -92);
                var et = err.GetComponent<Text>();
                et.font = font; et.fontSize = 27; et.color = Red; et.alignment = TextAnchor.MiddleCenter;
                et.text = ""; et.raycastTarget = false;
                err.GetComponent<Shadow>().effectColor = new Color(0.5f, 0f, 0f, 0.35f);
                rp.errorText = et;

                rp.createButton = MakeButton("CreateButton", S("Button_Create"), p, new Vector2(0, -205), 280f);
                rp.closeButton = MakeButton("CloseButton", S("Button_Close"), p, new Vector2(322, 312), 78f);
            }
            else
            {
                rp = existing.GetComponent<RegisterPanel>();
                Undo.RecordObject(rp, "Place Register Panel");
            }

            rp.eyeOpen = S("Eye_Open");
            rp.eyeClosed = S("Eye_Closed");
            rp.clickSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_select.ogg");
            rp.errorSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "sfx_bump.ogg");
            EditorUtility.SetDirty(rp);

            // "Welcome, name!" line shown after an account is made
            Transform w = ui.transform.Find("WelcomeText");
            Text welcome;
            if (w == null)
            {
                var go = new GameObject("WelcomeText", typeof(RectTransform), typeof(Text), typeof(Outline));
                go.transform.SetParent(ui.transform, false);
                go.transform.SetSiblingIndex(ui.transform.Find("RegisterUI").GetSiblingIndex());
                var rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(1200, 110);
                rt.anchoredPosition = new Vector2(0, -380);
                welcome = go.GetComponent<Text>();
                welcome.font = font; welcome.fontSize = 64; welcome.color = Color.white;
                welcome.alignment = TextAnchor.MiddleCenter; welcome.raycastTarget = false;
                welcome.text = "Welcome!";
                var o = go.GetComponent<Outline>();
                o.effectColor = new Color(0.12f, 0.25f, 0.45f); o.effectDistance = new Vector2(3, -3);
            }
            else welcome = w.GetComponent<Text>();

            if (menu != null)
            {
                Undo.RecordObject(menu, "Place Register Panel");
                menu.registerPanel = rp;
                menu.welcomeText = welcome;
                EditorUtility.SetDirty(menu);
            }

            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Selection.activeGameObject = rp.gameObject;
            Debug.Log("Register panel placed. Font: " + (font != null) + ", linked to menu: " + (menu != null));
        }

        internal static Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + n + ".png");

        // width > 0: set width and keep the picture's shape; else use height
        internal static Image NewImage(string name, Sprite sprite, Transform parent, Vector2 pos, float width, float height = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 1f;
            rt.sizeDelta = width > 0 ? new Vector2(width, width / aspect) : new Vector2(height * aspect, height);
            rt.anchoredPosition = pos;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        static InputField NewInput(string name, Transform parent, Vector2 pos, Sprite hint, Font font, bool password, int limit)
        {
            var box = NewImage(name, S("InputBox"), parent, pos, 560f);
            box.raycastTarget = true;
            var field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = box;
            var c = field.colors; c.highlightedColor = new Color(0.95f, 1f, 0.93f); c.selectedColor = Color.white; field.colors = c;

            float rightPad = password ? 96f : 40f;

            // hint picture ("Type your name"), hidden by Unity as soon as the player types
            var ph = NewImage("Placeholder", hint, box.transform, Vector2.zero, 0f, 38f);
            var phRt = ph.rectTransform;
            phRt.anchorMin = phRt.anchorMax = new Vector2(0f, 0.5f);
            phRt.pivot = new Vector2(0f, 0.5f);
            phRt.anchoredPosition = new Vector2(40f, 0f);
            var phCol = ph.color; phCol.a = 0.45f; ph.color = phCol;   // soft, so it reads as a hint

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(box.transform, false);
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(40f, 6f); trt.offsetMax = new Vector2(-rightPad, -6f);
            var text = textGo.GetComponent<Text>();
            text.font = font; text.fontSize = 34; text.color = Ink;
            text.alignment = TextAnchor.MiddleLeft; text.supportRichText = false; text.raycastTarget = false;

            field.textComponent = text;
            field.placeholder = ph;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = limit;
            field.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Alphanumeric;
            field.customCaretColor = true;
            field.caretColor = Ink;
            field.caretWidth = 3;
            field.selectionColor = new Color(0.66f, 0.86f, 0.55f, 0.75f);
            var nav = field.navigation; nav.mode = Navigation.Mode.None; field.navigation = nav;
            return field;
        }

        internal static Button MakeButton(string name, Sprite sprite, Transform parent, Vector2 pos, float width)
        {
            float h = width * sprite.rect.height / sprite.rect.width;
            var root = new GameObject(name, typeof(RectTransform), typeof(Button), typeof(ButtonJuice));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, h);
            rt.anchoredPosition = pos;

            var art = new GameObject("Art", typeof(RectTransform), typeof(Image));
            art.transform.SetParent(root.transform, false);
            var artRt = art.GetComponent<RectTransform>();
            Stretch(artRt);
            var img = art.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;

            var button = root.GetComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            root.GetComponent<ButtonJuice>().art = artRt;
            return button;
        }

        internal static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        internal static void SetupSprite(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { Debug.LogWarning("Missing picture: " + path); return; }
            if (imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single && !imp.mipmapEnabled) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }

        // If a player types a letter Fredoka does not have (e.g. Chinese), Unity falls back to these system fonts
        static void SetupFont()
        {
            var imp = AssetImporter.GetAtPath(FontPath) as TrueTypeFontImporter;
            if (imp == null) { Debug.LogWarning("Missing font: " + FontPath); return; }
            if (imp.fontNames != null && imp.fontNames.Length > 1) return;
            imp.fontNames = new[] { "Fredoka", "Microsoft YaHei", "PingFang SC", "Arial" };
            imp.includeFontData = true;
            imp.SaveAndReimport();
        }
    }
}
#endif
