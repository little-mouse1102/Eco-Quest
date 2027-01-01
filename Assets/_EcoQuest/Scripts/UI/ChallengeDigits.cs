using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // One seven-segment display for the live challenge and its notice-board example.
    public sealed class ChallengeDigits : MaskableGraphic
    {
        static readonly int[] Masks = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        string digits = "00:00";
        int second;
        public string Display => digits;

        public static ChallengeDigits Create(Transform parent, float width, Color ink)
        {
            var go = new GameObject("Digital timer", typeof(RectTransform), typeof(CanvasRenderer));
            go.transform.SetParent(parent, false);
            var display = go.AddComponent<ChallengeDigits>();
            display.raycastTarget = false;
            display.color = ink;
            display.rectTransform.sizeDelta = new Vector2(width, width * 52 / 166);
            return display;
        }

        public static ChallengeDigits Hud(Transform owner)
        {
            var canvas = new GameObject("Challenge time", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(owner, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1528, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var display = Create(canvas.transform, 170, new Color32(255, 243, 190, 255));
            var edge = display.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color32(21, 34, 75, 230);
            edge.effectDistance = new Vector2(1.7f, -1.7f);
            return display;
        }

        public void Tick(float elapsed, float alpha, float top)
        {
            var anchor = new Vector2(.5f, top);
            if (rectTransform.anchorMin != anchor)
            {
                rectTransform.anchorMin = rectTransform.anchorMax = anchor;
                rectTransform.anchoredPosition = new Vector2(0, -53);
            }
            canvasRenderer.SetAlpha(alpha);
            int next = Mathf.FloorToInt(elapsed);
            if (second == next) return;
            second = next;
            digits = LeaderboardStore.FormatTime(second);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float width = 166 + (digits.Length - 5) * 37;
            float scale = Mathf.Min(rect.width / width, rect.height / 52);
            float x = -width / 2;
            foreach (char ch in digits)
            {
                if (ch == ':')
                {
                    Bar(x+9, 10, 8, false);
                    Bar(x+9,-10, 8, false);
                    x += 18;
                    continue;
                }
                int bits = Masks[ch-'0'];
                x += 18.5f;
                if ((bits & 1) != 0) Bar(x, 23, 24, false);
                if ((bits & 2) != 0) Bar(x+12, 11.5f, 22, true);
                if ((bits & 4) != 0) Bar(x+12,-11.5f, 22, true);
                if ((bits & 8) != 0) Bar(x,-23, 24, false);
                if ((bits & 16) != 0) Bar(x-12,-11.5f, 22, true);
                if ((bits & 32) != 0) Bar(x-12, 11.5f, 22, true);
                if ((bits & 64) != 0) Bar(x, 0, 24, false);
                x += 18.5f;
            }

            void Bar(float cx, float cy, float length, bool vertical)
            {
                int start = mesh.currentVertCount;
                float r = length / 2;
                void Point(float a, float b)
                {
                    Vector2 offset = vertical ? new Vector2(-b,a) : new Vector2(a,b);
                    mesh.AddVert(rect.center + (new Vector2(cx,cy) + offset) * scale, color, Vector2.zero);
                }
                Point(-r,0); Point(3-r,3); Point(r-3,3); Point(r,0); Point(r-3,-3); Point(3-r,-3);
                for (int i=1; i<5; ++i) mesh.AddTriangle(start,start+i,start+i+1);
            }
        }
    }
}
