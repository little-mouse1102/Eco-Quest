using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Settings: a gear button (left of the "?" button) that opens a panel with Volume, Music, Log out and Quit Game.
    // It installs itself on every page except the Loading and Saving pages, so no scene needs to be rebuilt.
    // Pictures come from Resources/Settings (Gear.png can be replaced by a new picture with the same name).
    public sealed class SettingsPanel : MonoBehaviour
    {
        const string LoginScene = "Login";

        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            GameSettings.Apply();
            SceneManager.sceneLoaded += (s, m) =>
            {
                if (s.name == "Loading" || s.name == "Saving" || s.name.Contains("Story") || s.name == "NewYear_Victory") return;
                if (FindObjectOfType<SettingsPanel>() != null) return;
                if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
                    new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
                        typeof(UnityEngine.EventSystems.StandaloneInputModule));
                new GameObject("SettingsOverlay").AddComponent<SettingsPanel>();
            };
        }

        static readonly Color Green = new Color(0.36f, 0.62f, 0.22f);     // About panel title edge (green settings panel)
        static readonly Color DarkGreen = new Color(0.25f, 0.45f, 0.12f);  // edge of words on the green button
        static readonly Color TitleBlue = new Color(0.34f, 0.53f, 0.74f);   // edge of the words on the blue confirm box
        static readonly Color LabelGreen = new Color(0.43f, 0.65f, 0.33f);  // edge of words on the green buttons
        static readonly Color LabelBlue = new Color(0.25f, 0.45f, 0.67f);   // edge of words on the blue buttons
        static readonly Color Ink = new Color(0.14f, 0.16f, 0.24f);

        Font font;
        Sprite panel, panelBlue, close, gear, green, blue, fill, track, knob, music, volume;
        GameObject dim, confirm;
        Image settingsCard;
        RectTransform logOutButton, quitButton;
        bool confirmFromLevel;
        Text confirmText;
        UnityAction confirmYes, confirmNo;
        CanvasGroup gearGroup;
        RectTransform gearRect;
        Canvas gearCanvas;
        float gearBaseX;
        float gearBaseY;

        void Awake()
        {
            font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            panel = Load("Panel", Vector4.zero);
            panelBlue = Load("Panel_Blue", Vector4.zero);
            close = Load("Close", Vector4.zero);
            gear = Load("Gear", Vector4.zero);
            green = Load("Btn_Green", Vector4.zero);
            blue = Load("Btn_Blue", Vector4.zero);
            fill = Load("Slider_Fill", new Vector4(80, 0, 80, 0));
            track = Load("Slider_Track", new Vector4(80, 0, 80, 0));
            knob = Load("Slider_Knob", Vector4.zero);
            music = Load("Icon_Music", Vector4.zero);
            volume = Load("Icon_Volume", Vector4.zero);

            var cv = gameObject.AddComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 3000;   // above every page's own UI (level HUD is 1000)
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 1f;
            gameObject.AddComponent<GraphicRaycaster>();
            gearCanvas = cv;

            // gear button: top-right, left of the "?" button.
            // Built the same way as the "?" button (Button + ButtonJuice on a root, picture on a child "Art"),
            // so the hover / press bounce and the colour flick are identical - only the picture is blue.
            var gb = new GameObject("GearButton", typeof(RectTransform));
            gb.transform.SetParent(transform, false);
            var grt = gb.transform as RectTransform;
            grt.anchorMin = grt.anchorMax = new Vector2(1f, 1f); grt.pivot = new Vector2(1f, 1f);
            // Login and Ending have the "?" button, so the gear sits left of it; on every other page
            // there is no "?", so the gear takes that top-right place instead.
            string sceneName = gameObject.scene.name;
            if (string.IsNullOrEmpty(sceneName)) sceneName = SceneManager.GetActiveScene().name;
            bool hasHelp = sceneName == "Login" || sceneName == "Ending";
            gearBaseX = hasHelp ? -118f : -22f;
            gearBaseY = -22f;
            grt.anchoredPosition = new Vector2(gearBaseX, gearBaseY);
            gearRect = grt;
            grt.sizeDelta = new Vector2(78f, gear != null ? 78f * gear.rect.height / gear.rect.width : 78f);

            var g = Img(gb.transform, "Art", gear, Color.white);
            Stretch(g.rectTransform);
            g.preserveAspect = true;
            g.raycastTarget = true;

            var b = gb.AddComponent<Button>(); b.targetGraphic = g;
            b.onClick.AddListener(Open);
            var colors = b.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var juice = gb.AddComponent<ButtonJuice>();
            juice.art = g.rectTransform;
            gearGroup = gb.AddComponent<CanvasGroup>();
            if (FindObjectOfType<Level1Game>() != null) gb.SetActive(false);

            BuildPanel();
            if (sceneName == LoginScene) SetLoginActions(false);
        }

        // Login can reach the Enter screen while Settings is already open.
        internal void SetLoginActions(bool showLogOut)
        {
            logOutButton.gameObject.SetActive(showLogOut);
            if (quitButton != null)
                quitButton.anchoredPosition = new Vector2(showLogOut ? 150f : 0f, -215f);
        }

        // Called by the level HUD: fade the gear together with the three top-left buttons.
        public void SetGearAlpha(float alpha)
        {
            if (gearGroup != null) gearGroup.alpha = Mathf.Clamp01(alpha);
        }

        // Let gameplay read Escape while the settings overlay is still active.
        void LateUpdate()
        {
            if (dim != null && dim.activeSelf && Input.GetKeyDown(KeyCode.Escape))
            {
                if (confirmFromLevel)
                {
                    if (confirm.activeSelf) confirm.SetActive(false);
                    EndLevelConfirm();
                    LevelSavePrompt.Clear();   // Escape cancels the pending save and stays on Home
                }
                else if (confirm.activeSelf) confirm.SetActive(false); else Close();
            }
            UpdateGearPosition();
            PagePause.Hold(this, dim != null && dim.activeSelf);      // while the panel is open, the page behind it stands still
        }

        void OnDisable()
        {
            PagePause.Hold(this, false);                              // never leave a page frozen
        }

        void UpdateGearPosition()
        {
            if (gearRect == null) return;
            Level1Game level = FindObjectOfType<Level1Game>();
            bool showCanvasGear = level == null || level.VictoryOpen;
            if (gearRect.gameObject.activeSelf != showCanvasGear)
                gearRect.gameObject.SetActive(showCanvasGear);
            float r = 1f;
            float rightBar = 0f;
            float topBar = 0f;
            float sf = gearCanvas != null ? gearCanvas.scaleFactor : 1f;
            if (level != null && level.levelCamera != null && sf > 0f)
            {
                Rect v = level.levelCamera.pixelRect;
                if (v.width > 0f && v.height > 0f)
                {
                    r = (v.width / 1528f) / sf;
                    rightBar = (Screen.width - v.x - v.width) / sf;
                    topBar = (Screen.height - v.y - v.height) / sf;
                }
            }
            gearRect.localScale = new Vector3(r, r, 1f);
            gearRect.anchoredPosition = new Vector2(gearBaseX * r - rightBar, gearBaseY * r - topBar);
        }

        public void Open()
        {
            if (LoadingScreen.Busy) return;
            var level = FindObjectOfType<Level1Game>();
            if (level != null) level.SetSettingsOpen(true);
            confirmFromLevel = false;
            confirmNo = null;
            if (settingsCard != null) settingsCard.gameObject.SetActive(true);
            dim.SetActive(true);
            confirm.SetActive(false);
        }

        void Close()
        {
            dim.SetActive(false);
            PlayerPrefs.Save();
            var level = FindObjectOfType<Level1Game>();
            if (level != null) level.SetSettingsOpen(false);
        }

        // same panel, title style and close button as the "?" About panel
        void BuildPanel()
        {
            dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(transform, false);
            var di = dim.GetComponent<Image>(); di.color = new Color(0f, 0f, 0f, 0.45f);
            Stretch(di.rectTransform);
            var dimBtn = dim.AddComponent<Button>(); dimBtn.targetGraphic = di; dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(Close);

            var card = Img(dim.transform, "Panel", panel, Color.white);
            settingsCard = card;
            card.raycastTarget = true; card.preserveAspect = true;
            card.rectTransform.sizeDelta = new Vector2(740f, 740f * panel.rect.height / panel.rect.width);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // clicks on the panel do not close it
            var ct = card.transform;

            Heading(ct, "Settings", new Vector2(0f, 260f), 58);
            var x = Img(ct, "Close", close, Color.white);
            x.rectTransform.sizeDelta = new Vector2(78f, 78f); x.rectTransform.anchoredPosition = new Vector2(322f, 312f);
            x.preserveAspect = true; x.raycastTarget = true;
            var xb = x.gameObject.AddComponent<Button>(); xb.targetGraphic = x; xb.onClick.AddListener(Close);

            Row(ct, volume, "Volume", 150f, GameSettings.Volume, v => GameSettings.Volume = v);
            Row(ct, music, "Music", -5f, GameSettings.Music, v => GameSettings.Music = v);

#if UNITY_WEBGL
            logOutButton = MakeButton(ct, green, "Log out", DarkGreen, new Vector2(0f, -215f), 290f, () => Ask("Log out?", LogOut));
#else
            logOutButton = MakeButton(ct, green, "Log out", DarkGreen, new Vector2(-150f, -215f), 270f, () => Ask("Log out?", LogOut));
            quitButton = MakeButton(ct, blue, "Quit", Navy, new Vector2(150f, -215f), 270f, () => Ask("Quit the game?", Quit));
#endif
            BuildConfirm(dim.transform);
            dim.SetActive(false);
        }

        void BuildConfirm(Transform parent)
        {
            confirm = new GameObject("Confirm", typeof(RectTransform), typeof(Image));
            confirm.transform.SetParent(parent, false);
            var back = confirm.GetComponent<Image>(); back.color = new Color(0f, 0f, 0f, 0.35f); Stretch(back.rectTransform);
            back.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
            var card = Img(confirm.transform, "Panel", panelBlue, Color.white);
            card.raycastTarget = true; card.preserveAspect = true;
            card.rectTransform.sizeDelta = new Vector2(560f, 560f * panelBlue.rect.height / panelBlue.rect.width);
            confirmText = HeadingBlue(card.transform, "", new Vector2(0f, 55f), 50);
            MakeButton(card.transform, green, "Yes", LabelGreen, new Vector2(-125f, -75f), 210f, () =>
            {
                bool go = confirmYes != null;
                bool fromLevel = confirmFromLevel;
                confirm.SetActive(false);
                if (fromLevel) EndLevelConfirm();
                if (go) confirmYes();
            });
            MakeButton(card.transform, blue, "No", LabelBlue, new Vector2(125f, -75f), 210f, () =>
            {
                bool fromLevel = confirmFromLevel;
                var no = confirmNo;
                confirm.SetActive(false);
                if (fromLevel) EndLevelConfirm();
                if (fromLevel && no != null) no();
            });
            confirm.SetActive(false);
        }

        void Ask(string question, UnityAction yes, bool fromLevel = false, UnityAction no = null)
        {
            confirmFromLevel = fromLevel;
            confirmYes = yes;
            confirmNo = no;
            confirmText.text = question; confirm.SetActive(true);
        }

        // Same blue confirmation card as Log out, but titled Save?; shown over Home.
        public void AskSave(UnityAction yes, UnityAction no)
        {
            if (dim == null) return;
            if (settingsCard != null) settingsCard.gameObject.SetActive(false);
            dim.SetActive(true);
            Ask("Save?", yes, true, no);
        }

        void EndLevelConfirm()
        {
            confirmFromLevel = false;
            confirmNo = null;
            if (settingsCard != null) settingsCard.gameObject.SetActive(true);
            dim.SetActive(false);
            PlayerPrefs.Save();
        }

        void LogOut()
        {
            PlayerPrefs.Save();
            AccountManager.LogOut();
            Time.timeScale = 1f;
            LoadingScreen.Go(LoginScene);
        }

        void Quit()
        {
            var level = FindObjectOfType<Level1Game>();
            if (level != null) level.SaveForQuitIfNeeded();
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // icon + label (About title style) on one line, the slider under it
        void Row(Transform parent, Sprite icon, string label, float y, float value, UnityAction<float> onChange)
        {
            var ic = Img(parent, label + "Icon", icon, Color.white);
            ic.preserveAspect = true;
            ic.rectTransform.sizeDelta = new Vector2(64f, 64f);
            ic.rectTransform.anchoredPosition = new Vector2(-250f, y);
            var t = Heading(parent, label, new Vector2(-30f, y), 46);
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.sizeDelta = new Vector2(380f, 60f);
            t.rectTransform.anchoredPosition = new Vector2(15f, y);
            Slider(parent, new Vector2(0f, y - 72f), 540f, value, onChange);
        }

        void Slider(Transform parent, Vector2 pos, float w, float value, UnityAction<float> onChange)
        {
            const float H = 40f;
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var rt = go.transform as RectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(w, 64f);

            var tr = Img(go.transform, "Track", track, Color.white);
            tr.type = Image.Type.Sliced; tr.pixelsPerUnitMultiplier = track.rect.height / H; tr.raycastTarget = true;
            tr.rectTransform.anchorMin = new Vector2(0f, 0.5f); tr.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            tr.rectTransform.offsetMin = new Vector2(0f, -H / 2f); tr.rectTransform.offsetMax = new Vector2(0f, H / 2f);

            var fa = new GameObject("FillArea", typeof(RectTransform)); fa.transform.SetParent(go.transform, false);
            var far = fa.transform as RectTransform;
            far.anchorMin = new Vector2(0f, 0.5f); far.anchorMax = new Vector2(1f, 0.5f);
            far.offsetMin = new Vector2(0f, -H / 2f); far.offsetMax = new Vector2(-H / 2f, H / 2f);
            var f = Img(fa.transform, "Fill", fill, Color.white);
            f.type = Image.Type.Sliced; f.pixelsPerUnitMultiplier = fill.rect.height / H;
            f.rectTransform.anchorMin = Vector2.zero; f.rectTransform.anchorMax = Vector2.one;
            f.rectTransform.offsetMin = Vector2.zero; f.rectTransform.offsetMax = new Vector2(H / 2f, 0f);

            var ha = new GameObject("HandleArea", typeof(RectTransform)); ha.transform.SetParent(go.transform, false);
            var har = ha.transform as RectTransform; Stretch(har);
            har.offsetMin = new Vector2(H / 2f, 0f); har.offsetMax = new Vector2(-H / 2f, 0f);
            var h = Img(ha.transform, "Knob", knob, Color.white);
            h.rectTransform.sizeDelta = new Vector2(70f, 0f); h.preserveAspect = true; h.raycastTarget = true;
            h.rectTransform.anchorMin = new Vector2(0f, 0f); h.rectTransform.anchorMax = new Vector2(0f, 1f);
            h.rectTransform.offsetMin = new Vector2(-35f, -3f); h.rectTransform.offsetMax = new Vector2(35f, 3f);

            var s = go.GetComponent<Slider>();
            s.fillRect = f.rectTransform; s.handleRect = h.rectTransform; s.targetGraphic = h;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight; s.minValue = 0f; s.maxValue = 1f;
            s.value = value;
            s.onValueChanged.AddListener(onChange);
        }

        // our button pictures with white words, like the Log in / Create buttons
        RectTransform MakeButton(Transform parent, Sprite pic, string label, Color edge, Vector2 pos, float w, UnityAction onClick)
        {
            var im = Img(parent, label.Replace(" ", ""), pic, Color.white);
            im.preserveAspect = true; im.raycastTarget = true;
            var size = new Vector2(w, w * pic.rect.height / pic.rect.width);
            im.rectTransform.anchoredPosition = pos; im.rectTransform.sizeDelta = size;
            var t = Txt(im.transform, "Label", label, 44, Color.white, new Vector2(0f, 4f), size, false);
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = edge; o.effectDistance = new Vector2(3f, -3f);
            var b = im.gameObject.AddComponent<Button>(); b.targetGraphic = im; b.onClick.AddListener(onClick);
            return im.rectTransform;
        }

        // white words with a green edge, the same as the About panel titles (green settings panel)
        Text Heading(Transform parent, string text, Vector2 pos, int size)
        {
            var t = Txt(parent, text.Length > 0 ? text : "Heading", text, size, Color.white, pos, new Vector2(620f, 80f), false);
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = Green; o.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        // white words with a blue edge, for the blue Log out / Quit confirm box
        Text HeadingBlue(Transform parent, string text, Vector2 pos, int size)
        {
            var t = Txt(parent, text.Length > 0 ? text : "Heading", text, size, Color.white, pos, new Vector2(560f, 80f), false);
            var o = t.gameObject.AddComponent<Outline>(); o.effectColor = TitleBlue; o.effectDistance = new Vector2(3f, -3f);
            return t;
        }

        // ---------- helpers ----------

        static Sprite Load(string n, Vector4 border)
        {
            var t = Resources.Load<Texture2D>("Settings/" + n);
            if (t == null) { Debug.LogWarning("Settings picture missing: " + n); return null; }
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static Image Img(Transform parent, string name, Sprite s, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>(); im.sprite = s; im.color = c; im.raycastTarget = false;
            var rt = im.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            return im;
        }

        Text Txt(Transform parent, string name, string text, int size, Color col, Vector2 pos, Vector2 box, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            if (outline)
            {
                var o = go.AddComponent<Outline>(); o.effectColor = Navy;
                o.effectDistance = size >= 36 ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            }
            return t;
        }
    }
}
