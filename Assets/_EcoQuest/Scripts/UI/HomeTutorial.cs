using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // New-player guide on the Home page. A dark layer covers the whole page; the current component
    // (avatar+frame, shop, achievements medal, garbage book, notice board, map button) is drawn on top of that layer in its
    // ORIGINAL colours, and a caption with its name sits next to it. No rectangular cut-outs or frames.
    // Tapping anywhere moves to the next step; finishing the map step calls onFinished.
    public class HomeTutorial : MonoBehaviour
    {
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);

        static readonly string[] Captions =
        {
            "Click to edit profile",
            "This is the Shop",
            "This is Achievements",
            "This is the Garbage Book",
            "This is the Notice Board",
            "Click to enter the map"
        };

        RectTransform[][] targets;
        Action finished;
        Font font;
        Canvas canvas;
        RectTransform root;
        Text caption;
        HomeIconMotion iconMotion;
        PicnicAnim picnic;
        HomeNotice notice;
        readonly List<GameObject> clones = new List<GameObject>();
        int step;
        bool active;

        public void Begin(RectTransform[][] steps, Action onFinished)
        {
            targets = steps;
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
            if (Input.GetKeyDown(KeyCode.Escape)) Finish();
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) Advance();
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
            bb.onClick.AddListener(() => { UiMouseClickSound.Play(); Advance(); });

            // full-page dark layer (everything under it becomes dark, original components are cloned on top)
            var dgo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dgo.transform.SetParent(root, false);
            var dim = (RectTransform)dgo.transform;
            dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one;
            dim.offsetMin = Vector2.zero; dim.offsetMax = Vector2.zero;
            var dimImg = dgo.GetComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.62f); dimImg.raycastTarget = false;

            caption = MakeText();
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
            while (index < targets.Length && Empty(targets[index])) index++;
            if (index >= targets.Length) { Finish(); return; }
            step = index;

            // remove the clones of the previous step
            for (int i = 0; i < clones.Count; i++)
            {
                if (clones[i] == null) continue;
                clones[i].SetActive(false);
                Destroy(clones[i]);
            }
            clones.Clear();

            // bounds used to place the caption: the component picture(s) + their own label(s),
            // but NOT the separate player-name target (that one is part of the avatar highlight only)
            bool has = false;
            float xMin = 0f, xMax = 0f, yMin = 0f, yMax = 0f;
            for (int i = 0; i < targets[index].Length; i++)
            {
                var rt = targets[index][i];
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

            // caption (hidden if nothing could be measured)
            if (!has) { caption.gameObject.SetActive(false); return; }
            caption.gameObject.SetActive(true);
            var rr = root.rect;
            caption.text = Captions[Mathf.Clamp(index, 0, Captions.Length - 1)];
            float cw = index == 0 ? 360f : index == 1 ? 290f : 420f, ch = 80f;
            Vector2 pos;
            if (index == Captions.Length - 1)
                pos = new Vector2((xMin + xMax) * 0.5f, yMax + ch * 0.5f);            // just above the Map button
            else
                pos = new Vector2((xMin + xMax) * 0.5f, yMin - ch * 0.5f + 8f);        // below the avatar / medal / book
            pos.x = Mathf.Clamp(pos.x, rr.xMin + cw * 0.5f + 12f, rr.xMax - cw * 0.5f - 12f);
            pos.y = Mathf.Clamp(pos.y, rr.yMin + ch * 0.5f + 12f, rr.yMax - ch * 0.5f - 12f);
            caption.rectTransform.anchoredPosition = pos;
            caption.rectTransform.sizeDelta = new Vector2(cw, ch);
            caption.transform.SetAsLastSibling();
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
            crt.localScale = src.localScale;
            clones.Add(go);
        }

        static bool Empty(RectTransform[] stepTargets)
        {
            if (stepTargets == null) return true;
            for (int i = 0; i < stepTargets.Length; i++) if (stepTargets[i] != null) return false;
            return true;
        }

        void Advance()
        {
            if (!active) return;
            int next = step + 1;
            while (next < targets.Length && Empty(targets[next])) next++;
            if (next >= targets.Length) Finish();
            else ShowStep(next);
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
