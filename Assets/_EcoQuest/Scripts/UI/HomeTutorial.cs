using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // New-player guide on the Home page. A dark layer covers the whole page; the current component
    // (avatar+frame, achievements medal, garbage book, map button) is drawn on top of that layer in its
    // original colours without a caption.
    // Tapping anywhere moves to the next step; finishing the map step calls onFinished.
    public class HomeTutorial : MonoBehaviour
    {
        RectTransform[][] targets;
        Action finished;
        Canvas canvas;
        RectTransform root;
        HomeIconMotion iconMotion;
        readonly List<GameObject> clones = new List<GameObject>();
        int step;
        bool active;

        public void Begin(RectTransform[][] steps, Action onFinished)
        {
            targets = steps;
            finished = onFinished;
            active = true;
            iconMotion = FindObjectOfType<HomeIconMotion>();
            if (iconMotion != null) iconMotion.enabled = false;    // no idle sway while explaining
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
            bb.onClick.AddListener(Advance);

            // full-page dark layer (everything under it becomes dark, original components are cloned on top)
            var dgo = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dgo.transform.SetParent(root, false);
            var dim = (RectTransform)dgo.transform;
            dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one;
            dim.offsetMin = Vector2.zero; dim.offsetMax = Vector2.zero;
            var dimImg = dgo.GetComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.62f); dimImg.raycastTarget = false;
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

            foreach (var target in targets[index])
                if (target != null) CloneVisual(target);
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
            if (canvas != null) Destroy(canvas.gameObject);
            if (finished != null) { var f = finished; finished = null; f(); }
        }
    }
}
