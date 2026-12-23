#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // Editor helper: menu EcoQuest > Place Login Buttons.
    // Builds the "LoginUI" canvas with the Register and Log in buttons in the open scene.
    // Run it once. If "LoginUI" is already there it only re-links, and moves nothing.
    public static class LoginButtonsPlacer
    {
        private const string Folder = "Assets/_EcoQuest/Art/UI_Login_HUD/Buttons/";
        private const string ClickSound = "Assets/_EcoQuest/Audio/KenneyPlatformer/Sounds/sfx_select.ogg";
        private const float ButtonWidth = 400f;   // on a 1920 x 1080 screen

        [MenuItem("EcoQuest/Place Login Buttons")]
        public static void Place()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first, then run Place Login Buttons."); return; }
            SetupSprite(Folder + "Button_Register.png");
            SetupSprite(Folder + "Button_LogIn.png");
            Sprite reg = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "Button_Register.png");
            Sprite log = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "Button_LogIn.png");
            if (reg == null || log == null) { Debug.LogWarning("Button pictures not found in " + Folder); return; }

            // Event System: needed so the mouse can press UI buttons
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                Undo.RegisterCreatedObjectUndo(es, "Place Login Buttons");
            }

            GameObject ui = GameObject.Find("LoginUI");
            LoginMenu menu;
            if (ui == null)
            {
                ui = new GameObject("LoginUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Undo.RegisterCreatedObjectUndo(ui, "Place Login Buttons");
                var canvas = ui.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10;
                var scaler = ui.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                var group = new GameObject("Buttons", typeof(RectTransform));
                group.transform.SetParent(ui.transform, false);
                Stretch(group.GetComponent<RectTransform>());

                menu = ui.AddComponent<LoginMenu>();
                menu.registerButton = MakeButton("RegisterButton", reg, group.transform, new Vector2(-230, -380));
                menu.loginButton = MakeButton("LoginButton", log, group.transform, new Vector2(230, -380));
            }
            else
            {
                menu = ui.GetComponent<LoginMenu>();
                if (menu == null) menu = ui.AddComponent<LoginMenu>();
                Undo.RecordObject(menu, "Place Login Buttons");
                var r = ui.transform.Find("Buttons/RegisterButton");
                var l = ui.transform.Find("Buttons/LoginButton");
                if (r != null) menu.registerButton = r.GetComponent<Button>();
                if (l != null) menu.loginButton = l.GetComponent<Button>();
            }

            menu.title = Object.FindObjectOfType<TitleReveal>();
            menu.clickSound = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSound);
            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(ui.scene);
            EditorSceneManager.SaveScene(ui.scene);
            Selection.activeGameObject = ui;
            Debug.Log("Login buttons placed. Title linked: " + (menu.title != null) + ", click sound: " + (menu.clickSound != null));
        }

        static Button MakeButton(string name, Sprite sprite, Transform parent, Vector2 pos)
        {
            float h = ButtonWidth * sprite.rect.height / sprite.rect.width;

            var root = new GameObject(name, typeof(RectTransform), typeof(Button), typeof(ButtonJuice));
            root.transform.SetParent(parent, false);
            var rt = root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(ButtonWidth, h);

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
            colors.disabledColor = Color.white;   // no grey while it pops in
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;

            root.GetComponent<ButtonJuice>().art = artRt;
            return button;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void SetupSprite(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            if (imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single && !imp.mipmapEnabled) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
    }
}
#endif
