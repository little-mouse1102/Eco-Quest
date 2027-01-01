using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // New-player guide on the Home page. It works like the guide of Level 1: a dark layer covers the page, one
    // thing stays in its ORIGINAL colours, a small mouse blinks beside it, and the player really has to click it.
    //   avatar -> achievements -> garbage book -> notice board -> shop
    //   -> (the shop opens) the seed counter -> Back -> (Home again) the map button; this click only ends the guide, the player stays on Home
    // Clicks on other places do nothing; the small mouse only jumps to show where to click.
    public class HomeTutorial : MonoBehaviour
    {
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);

        class Step
        {
            public RectTransform[] target;
            public string words;
            public bool wordsAbove;
            public Action clicked;             // what a click does; nothing = go to the next step
        }

        readonly List<Step> steps = new List<Step>();
        HomeShop shopStall;
        ShopShowcase shop;
        Action finished;
        Font font;
        Canvas canvas;
        RectTransform root;
        Text caption;
        GameObject dimLayer;
        RectTransform hotspot, mouse;          // the place to click, and the small mouse beside it
        Image mouseKey;
        float mouseJump;
        HomeIconMotion iconMotion;
        PicnicAnim picnic;
        HomeNotice notice;
        readonly List<GameObject> clones = new List<GameObject>();
        int step;
        bool active;

        public void Begin(RectTransform[] avatar, RectTransform achievements, RectTransform book, RectTransform sign,
            HomeShop stall, Button map, Action onFinished)
        {
            shopStall = stall;
            Add(avatar, "Click to edit profile");
            Add(new[] { achievements }, "This is Achievements");
            Add(new[] { book }, "This is the Garbage Book");
            Add(new[] { sign }, "This is the Notice Board");
            Add(new[] { stall != null ? stall.Icon : null }, "Click to open the Shop").clicked = () => StartCoroutine(VisitShop());
            Add(new[] { map != null ? map.transform as RectTransform : null }, "This is the Map").wordsAbove = true;
            Begin(onFinished);
        }

        // the same guide with one step only (the notice board uses it for the ranking button)
        public void Point(RectTransform target, string words, Action onClick)
        {
            Add(new[] { target }, words).clicked = () => { Finish(); onClick(); };
            Begin(() => Destroy(gameObject));
        }

        void Begin(Action onFinished)
        {
            finished = onFinished;
            active = true;
            font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            iconMotion = FindObjectOfType<HomeIconMotion>();
            if (iconMotion != null) iconMotion.enabled = false;    // no idle sway while explaining
            picnic = FindObjectOfType<PicnicAnim>();
            notice = FindObjectOfType<HomeNotice>();
            if (notice != null) notice.Paused = true;               // the sign stays still too
            if (picnic != null) picnic.PauseForTutorial();          // freeze the reading / dog pictures too
            Build();
            // the new Canvas has no layout on its first frame; wait one frame before measuring targets
            canvas.gameObject.SetActive(false);
            StartCoroutine(ShowFirstStepNextFrame());
        }

        Step Add(RectTransform[] target, string words)
        {
            var step = new Step { target = target, words = words };
            steps.Add(step);
            return step;
        }

        // The shop really opens. Two steps happen inside it, then the guide goes on with the map button.
        IEnumerator VisitShop()
        {
            Hide();
            shop = shopStall.OpenForGuide();
            if (shop == null) { Next(); yield break; }
            yield return new WaitForSecondsRealtime(.55f);
            if (!active) yield break;
            steps.Insert(step + 1, new Step { target = new[] { shop.SeedCounter }, words = "Your seeds. Clear levels to get more!" });
            steps.Insert(step + 2, new Step { target = new[] { shop.LeaveButton }, words = "Click to go back", clicked = () => StartCoroutine(LeaveShop()) });
            Next();
        }

        IEnumerator LeaveShop()
        {
            Hide();
            shop.Close();
            yield return new WaitForSecondsRealtime(.45f);
            if (active) Next();
        }

        IEnumerator ShowFirstStepNextFrame()
        {
            yield return null;
            if (!active) yield break;
            canvas.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            ShowStep(0);
        }

        void Update()
        {
            if (!active) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Finish(); return; }       // skip the guide

            // the small mouse blinks, like in Level 1
            mouseKey.color = Mathf.Sin(Time.unscaledTime * 7f) > 0f ? MouseGold : MouseGreen;
            mouseJump = Mathf.MoveTowards(mouseJump, 0f, Time.unscaledDeltaTime * 3f);
            mouse.localScale = Vector3.one * (MouseSize * (1f + .35f * Mathf.Sin(mouseJump * Mathf.PI)));
        }

        void Build()
        {
            var cgo = new GameObject("HomeTutorialCanvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;                       // above Home UI and the settings gear
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = 1f;
            cgo.AddComponent<GraphicRaycaster>();

            var rgo = new GameObject("Root", typeof(RectTransform));
            rgo.transform.SetParent(cgo.transform, false);
            root = (RectTransform)rgo.transform;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;

            // transparent full-screen tap catcher
            var bgo = new GameObject("TapCatcher", typeof(RectTransform), typeof(Image), typeof(Button));
            bgo.transform.SetParent(root, false);
            var blocker = (RectTransform)bgo.transform;
            blocker.anchorMin = Vector2.zero; blocker.anchorMax = Vector2.one;
            blocker.offsetMin = Vector2.zero; blocker.offsetMax = Vector2.zero;
            var bim = bgo.GetComponent<Image>();
            bim.color = new Color(0f, 0f, 0f, 0f); bim.raycastTarget = true;
            var bb = bgo.GetComponent<Button>();
            bb.transition = Selectable.Transition.None; bb.targetGraphic = bim;
            bb.onClick.AddListener(() => mouseJump = 1f);          // not here: look at the mouse

            // full-page dark layer (everything under it becomes dark, original components are cloned on top)
            var dgo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dgo.transform.SetParent(root, false);
            dimLayer = dgo;
            var dim = (RectTransform)dgo.transform;
            dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one;
            dim.offsetMin = Vector2.zero; dim.offsetMax = Vector2.zero;
            var dimImg = dgo.GetComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.62f); dimImg.raycastTarget = false;

            caption = MakeText();

            // an invisible button that lies exactly over the thing to click
            var hgo = new GameObject("ClickHere", typeof(RectTransform), typeof(Image), typeof(Button));
            hotspot = (RectTransform)hgo.transform;
            hotspot.SetParent(root, false);
            hgo.GetComponent<Image>().color = Color.clear;
            var hb = hgo.GetComponent<Button>();
            hb.transition = Selectable.Transition.None;
            hb.onClick.AddListener(Clicked);
            BuildMouse();
            Hide();
        }

        // the same small mouse as in the Level 1 guide (LevelTutorial.DrawMouseHint)
        const float MouseSize = 1.15f;
        static readonly Color MouseInk = new Color32(57, 67, 43, 255), MouseCream = new Color32(255, 246, 218, 255), MouseGold = new Color32(255, 203, 75, 255), MouseGreen = new Color32(122, 165, 74, 255);

        void BuildMouse()
        {
            mouse = MousePart(root, "Mouse", Vector2.zero, new Vector2(49f, 67f), UiShapes.Box(21, MouseCream, MouseInk, 5f)).rectTransform;
            mouseKey = MousePart(mouse, "LeftKey", new Vector2(-9.5f, 15.5f), new Vector2(20f, 26f), UiShapes.Box(8, Color.white, MouseInk, 0f));
            MousePart(mouse, "Line1", new Vector2(1.5f, 16f), new Vector2(4f, 30f), null).color = MouseInk;
            MousePart(mouse, "Line2", new Vector2(.5f, 2.5f), new Vector2(41f, 4f), null).color = MouseInk;
        }

        static Image MousePart(Transform parent, string name, Vector2 at, Vector2 size, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = size;
            image.sprite = sprite;
            if (sprite != null) image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }

        // nothing to click for a moment (the shop opens or closes); other clicks are still blocked
        void Hide()
        {
            ClearClones();
            dimLayer.SetActive(false);
            caption.gameObject.SetActive(false);
            hotspot.gameObject.SetActive(false);
            mouse.gameObject.SetActive(false);
        }

        void ClearClones()
        {
            for (int i = 0; i < clones.Count; i++)
            {
                if (clones[i] == null) continue;
                clones[i].SetActive(false);
                Destroy(clones[i]);
            }
            clones.Clear();
        }

        void Clicked()
        {
            if (!active) return;
            UiMouseClickSound.Play();
            var now = steps[step];
            if (now.clicked != null) now.clicked();
            else Next();
        }

        void Next()
        {
            ShowStep(step + 1);
        }

        Text MakeText()
        {
            var go = new GameObject("Caption", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(root, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = 34; t.color = Color.white; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var o = go.AddComponent<Outline>();
            o.effectColor = Navy; o.effectDistance = new Vector2(3f, -3f);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            return t;
        }

        void ShowStep(int index)
        {
            while (index < steps.Count && Empty(steps[index].target)) index++;
            if (index >= steps.Count) { Finish(); return; }
            step = index;
            var now = steps[index];
            Hide();
            dimLayer.SetActive(true);

            // bounds used to place the caption: the component picture(s) + their own label(s),
            // but NOT the separate player-name target (that one is part of the avatar highlight only)
            bool has = false;
            float xMin = 0f, xMax = 0f, yMin = 0f, yMax = 0f;
            for (int i = 0; i < now.target.Length; i++)
            {
                var rt = now.target[i];
                if (rt == null) continue;
                CloneVisual(rt);
                if (rt.GetComponent<Text>() != null) continue;
                AddBounds(rt, ref has, ref xMin, ref xMax, ref yMin, ref yMax);
                // the "Achievements" / "Garbage Book" label under an icon belongs to that component too
                foreach (var label in rt.GetComponentsInChildren<Text>(true))
                {
                    if (label == null || !label.gameObject.activeInHierarchy) continue;
                    AddBounds(label.rectTransform, ref has, ref xMin, ref xMax, ref yMin, ref yMax);
                }
            }

            if (!has) { Next(); return; }              // nothing could be measured: do not leave the player stuck
            caption.gameObject.SetActive(true);
            var rr = root.rect;
            caption.text = now.words;
            float cw = caption.preferredWidth + 24f, ch = 80f;
            Vector2 pos;
            if (now.wordsAbove)
                pos = new Vector2((xMin + xMax) * 0.5f, yMax + ch * 0.5f);            // just above the Map button
            else
                pos = new Vector2((xMin + xMax) * 0.5f, yMin - ch * 0.5f + 8f);        // below the avatar / medal / book
            pos.x = Mathf.Clamp(pos.x, rr.xMin + cw * 0.5f + 12f, rr.xMax - cw * 0.5f - 12f);
            pos.y = Mathf.Clamp(pos.y, rr.yMin + ch * 0.5f + 12f, rr.yMax - ch * 0.5f - 12f);
            caption.rectTransform.anchoredPosition = pos;
            caption.rectTransform.sizeDelta = new Vector2(cw, ch);
            caption.transform.SetAsLastSibling();

            hotspot.gameObject.SetActive(true);
            hotspot.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
            hotspot.sizeDelta = new Vector2(xMax - xMin + 16f, yMax - yMin + 16f);
            hotspot.SetAsLastSibling();

            // the mouse sits on the lower right corner, but never outside the screen
            mouse.gameObject.SetActive(true);
            mouse.anchoredPosition = new Vector2(Mathf.Min(xMax + 6f, rr.xMax - 40f), Mathf.Max(yMin + 44f, rr.yMin + 50f));
            mouse.SetAsLastSibling();
        }

        void AddBounds(RectTransform rt, ref bool has, ref float xMin, ref float xMax, ref float yMin, ref float yMax)
        {
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(root, rt);
            if (!has) { xMin = b.min.x; xMax = b.max.x; yMin = b.min.y; yMax = b.max.y; has = true; }
            else
            {
                xMin = Mathf.Min(xMin, b.min.x); xMax = Mathf.Max(xMax, b.max.x);
                yMin = Mathf.Min(yMin, b.min.y); yMax = Mathf.Max(yMax, b.max.y);
            }
        }

        // Draw an exact copy of one standalone component above the dim layer, so it keeps its own colours.
        void CloneVisual(RectTransform src)
        {
            var go = Instantiate(src.gameObject, root, false);
            // keep the whole component (picture + its own label) in full colour.
            // Do NOT disable the cloned Button: its disabled colour would tint the picture grey.
            // Instead turn off raycasts so the full-screen tap catcher receives every click.
            foreach (var g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            var crt = (RectTransform)go.transform;
            crt.position = src.position;
            crt.rotation = src.rotation;
            Vector3 a = src.lossyScale, b = root.lossyScale;      // the same size on the screen, also for things inside the shop
            crt.localScale = new Vector3(a.x / b.x, a.y / b.y, 1f);
            clones.Add(go);
        }

        static bool Empty(RectTransform[] stepTargets)
        {
            if (stepTargets == null) return true;
            for (int i = 0; i < stepTargets.Length; i++) if (stepTargets[i] != null) return false;
            return true;
        }

        void Finish()
        {
            if (!active) return;
            active = false;
            if (iconMotion != null) iconMotion.enabled = true;      // resume the medal / book idle motion
            if (notice != null) notice.Paused = false;
            if (picnic != null) picnic.ResumeAfterTutorial();       // resume the background animation
            if (canvas != null) Destroy(canvas.gameObject);
            if (finished != null) { var f = finished; finished = null; f(); }
        }
    }
}
