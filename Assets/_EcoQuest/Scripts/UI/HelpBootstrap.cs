using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Only the Login page and the Ending page should show the "?" help button.
    // Login has its own help button in the scene; the Ending scene has no UI Canvas, so this builds the
    // same About / Contact Us help panel there at run time (and makes sure Ending has an EventSystem so
    // the settings gear and the help button can be clicked).
    // HelpPanel itself hides the "?" button on every other page.
    public static class HelpBootstrap
    {
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);
        static readonly Color Ink = new Color(0.14f, 0.16f, 0.24f);
        static readonly Color Green = new Color(0.36f, 0.62f, 0.22f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
        }

        static void OnScene(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Ending") return;
            if (GameObject.Find("EndingHelpCanvas") != null) return;
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            BuildEndingHelp();
        }

        static void BuildEndingHelp()
        {
            Font font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            Sprite panelSprite = Load("Settings/Panel");
            Sprite circle = Load("Settings/Circle");
            Sprite closeSprite = Load("Settings/Close");
            Sprite blue = Load("Settings/Btn_Blue");
            Sprite helpSprite = Load("Settings/HelpButton");

            var canvasGo = new GameObject("EndingHelpCanvas", typeof(RectTransform));
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 3500;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 1f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var ending = UnityEngine.Object.FindObjectOfType<EndingDirector>();
            if (ending != null && ending.homeButton != null)
            {
                var home = MakeImageButton(canvasGo.transform, "HomeButton", ending.homeButton,
                    Color.white, new Vector2(26, -20), new Vector2(242, 78));
                var rect = (RectTransform)home.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
                home.onClick.AddListener(() => LoadingScreen.Go("Home"));
            }

            // the round "?" button, top-right (same place and size as on Login)
            Button help = MakeImageButton(canvasGo.transform, "HelpButton",
                helpSprite != null ? helpSprite : (circle != null ? circle : panelSprite),
                helpSprite != null ? Color.white : new Color(0.86f, 0.25f, 0.20f, 1f),
                new Vector2(-22f, -22f), new Vector2(78f, 78f));
            var hrt = (RectTransform)help.transform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(1f, 1f);
            hrt.anchoredPosition = new Vector2(-22f, -22f);
            if (helpSprite == null)
                MakeText(help.transform, "Q", "?", font, 48, Color.white, Vector2.zero, new Vector2(78f, 78f), true);

            // the HelpUI root is built inactive so HelpPanel.Awake runs after all its fields are assigned
            var root = new GameObject("HelpUI", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)root.transform);
            root.SetActive(false);
            var hp = root.AddComponent<HelpPanel>();
            hp.helpButton = help;

            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(root.transform, false);
            Stretch((RectTransform)dim.transform);
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            hp.dim = dim;

            float pw = 740f;
            float ph = panelSprite != null ? pw * panelSprite.rect.height / panelSprite.rect.width : pw;
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var panelImg = panel.GetComponent<Image>();
            panelImg.sprite = panelSprite; panelImg.preserveAspect = true; panelImg.raycastTarget = true;
            var prt = panelImg.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f); prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero; prt.sizeDelta = new Vector2(pw, ph);
            hp.panel = prt;
            Transform p = panel.transform;

            TextBox(p, "AboutTitle", "About", font, 58, Color.white, 260f, 620f, 80f, true);
            TextBox(p, "AboutText", "Eco Quest\nA 2D adventure to clean up nature,\none level at a time.", font, 27, Ink, 168f, 640f, 100f, false);
            TextBox(p, "MadeByTitle", "Made by", font, 30, Green, 88f, 640f, 36f, false);
            TextBox(p, "TeamNames", "Xiao Jiayi, Li Xinyi, Hu Chang,\nWu Xinxu, Liu Yihan", font, 27, Ink, 31f, 640f, 66f, false);
            TextBox(p, "ContactTitle", "Contact Us", font, 58, Color.white, -62f, 620f, 80f, true);
            TextBox(p, "ContactText", "Found a problem? Email us:", font, 27, Ink, -122f, 640f, 36f, false);
            hp.emailText = TextBox(p, "EmailText", "ecoquest.game@gmail.com", font, 30, Green, -165f, 640f, 38f, false);

            hp.closeButton = MakeImageButton(p, "CloseButton", closeSprite, Color.white, new Vector2(322f, 312f), new Vector2(78f, 78f));
            hp.emailButton = MakeImageButton(p, "EmailButton", blue != null ? blue : panelSprite, Color.white, Vector2.zero, new Vector2(210f, 0f));
            var emailRt = (RectTransform)hp.emailButton.transform;
            emailRt.anchoredPosition = new Vector2(0f, -270f);
            emailRt.sizeDelta = new Vector2(210f, blue != null ? 210f * blue.rect.height / blue.rect.width : 90f);
            MakeText(emailRt, "Label", "Email Us", font, 30, Color.white, new Vector2(0f, 2f), new Vector2(200f, 50f), true);

            root.SetActive(true);
        }

        static Text TextBox(Transform parent, string name, string words, Font font, int size, Color col, float y, float w, float h, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = words; t.font = font; t.fontSize = size; t.color = col;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.lineSpacing = 1f; t.verticalOverflow = VerticalWrapMode.Overflow;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, y); rt.sizeDelta = new Vector2(w, h);
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = Green; o.effectDistance = new Vector2(3f, -3f);
            }
            return t;
        }

        static Text MakeText(Transform parent, string name, string words, Font font, int size, Color col, Vector2 pos, Vector2 size2, bool outline)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = words; t.font = font; t.fontSize = size; t.color = col;
            t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size2;
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = Navy; o.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        static Button MakeImageButton(Transform parent, string name, Sprite sprite, Color tint, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var im = go.GetComponent<Image>();
            im.sprite = sprite; im.color = tint; im.raycastTarget = true; im.preserveAspect = true;
            var b = go.GetComponent<Button>(); b.targetGraphic = im;
            var colors = b.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.selectedColor = Color.white; colors.disabledColor = Color.white; colors.fadeDuration = 0.08f;
            b.colors = colors;
            return b;
        }

        static Sprite Load(string path)
        {
            var t = Resources.Load<Texture2D>(path);
            if (t == null) return null;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
