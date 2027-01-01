using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Uses the exact sprite mesh and UVs, including trimming, pivot and flips.
    // The source world renderer remains responsible for normal scene rendering.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CharacterForegroundGraphic : MaskableGraphic
    {
        private SpriteRenderer source;
        private Camera worldCamera;

        public override Texture mainTexture =>
            source != null && source.sprite != null ? source.sprite.texture : Texture2D.whiteTexture;

        public void SetSource(SpriteRenderer renderer, Camera camera)
        {
            source = renderer;
            worldCamera = camera;
            raycastTarget = false;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (source == null || source.sprite == null || worldCamera == null ||
                !source.enabled || !source.gameObject.activeInHierarchy) return;
            var sprite = source.sprite;
            var vertices = sprite.vertices;
            var uv = sprite.uv;
            var triangles = sprite.triangles;
            for (int i = 0; i < vertices.Length; i++)
            {
                var local = vertices[i];
                if (source.flipX) local.x = -local.x;
                if (source.flipY) local.y = -local.y;
                Vector3 screen = worldCamera.WorldToScreenPoint(source.transform.TransformPoint(local));
                if (screen.z <= 0f) { vh.Clear(); return; }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, null, out var point);
                var v = UIVertex.simpleVert;
                v.position = point;
                v.color = source.color;
                v.uv0 = uv[i];
                vh.AddVert(v);
            }
            for (int i = 0; i < triangles.Length; i += 3)
                vh.AddTriangle(triangles[i], triangles[i + 1], triangles[i + 2]);
        }
    }

    public sealed partial class Level1Game
    {
        private Canvas characterForeground;
        private SnowLampCircuit snowLights;
        private CharacterForegroundGraphic girlForeground, dogForeground;

        private void LateUpdate()
        {
            // The overlay copies are drawn above the world lighting. Before
            // power returns, use the original sprites under the light mask.
            bool visible = (snowLights == null || snowLights.Connected) &&
                !settingsOpen && !paused && !guideOpen && !complete &&
                lesson == Lesson.None && !waitingForTide && !LoadingScreen.Busy;
            if (!visible)
            {
                if (characterForeground != null) characterForeground.gameObject.SetActive(false);
                return;
            }
            if (characterForeground == null)
            {
                var go = new GameObject("Character foreground", typeof(RectTransform), typeof(Canvas));
                go.transform.SetParent(transform, false);
                characterForeground = go.GetComponent<Canvas>();
                characterForeground.renderMode = RenderMode.ScreenSpaceOverlay;
                characterForeground.sortingOrder = 3500;
                // Match all four scenes: Ashi order 16, player order 17.
                dogForeground = CreateForeground("Ashi foreground");
                girlForeground = CreateForeground("Player foreground");
            }
            characterForeground.gameObject.SetActive(true);
            girlForeground.SetSource(playerRenderer, levelCamera);
            dogForeground.SetSource(ashi != null ? ashi.GetComponent<SpriteRenderer>() : null, levelCamera);
        }

        private CharacterForegroundGraphic CreateForeground(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CharacterForegroundGraphic));
            go.transform.SetParent(characterForeground.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go.GetComponent<CharacterForegroundGraphic>();
        }
    }
}