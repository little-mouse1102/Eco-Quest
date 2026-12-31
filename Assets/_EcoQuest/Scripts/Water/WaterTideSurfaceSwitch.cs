using UnityEngine;

namespace EcoQuest
{
    public sealed class WaterTideSurfaceSwitch : MonoBehaviour
    {
        [SerializeField] private TidalCavern tide;
        [SerializeField] private SpriteRenderer[] calmSurfaces = new SpriteRenderer[0];
        [SerializeField] private SpriteRenderer surgeSurface;
        [SerializeField] private WaterFlowMotion flow;
        [SerializeField] private float transitionSeconds = 0.8f;
        [SerializeField] private float calmSpeedScale = 1f;
        [SerializeField] private float calmAlphaScale = 1f;
        [SerializeField] private float surgeSpeedScale = 3.2f;
        [SerializeField] private float surgeAlphaScale = 1.2f;

        private float[] calmAlphas;
        private Color surgeColor;
        private WaterSurfaceFlow stripFlow;
        private float blend;

        private void Awake()
        {
            calmAlphas = new float[calmSurfaces.Length];
            for (int i = 0; i < calmSurfaces.Length; i++)
            {
                if (calmSurfaces[i] != null) calmAlphas[i] = calmSurfaces[i].color.a;
            }
            if (surgeSurface != null) surgeColor = surgeSurface.color;
            if (surgeSurface != null) stripFlow = surgeSurface.GetComponent<WaterSurfaceFlow>();
            blend = 0f;
            Apply(blend);
            SetFlow(blend);
            SetSurfacePace(blend);
        }

        private void Update()
        {
            bool surging = false;
            if (tide != null)
            {
                float elapsed = tide.Elapsed;
                float phase = Mathf.Repeat(elapsed, 30f);
                surging = elapsed >= 30f && (phase < 4f || (phase >= 8f && phase < 12f));
            }
            float target = surging ? 1f : 0f;
            float step = transitionSeconds > 0.0001f ? Time.deltaTime / transitionSeconds : 1f;
            blend = Mathf.MoveTowards(blend, target, step);
            float eased = blend * blend * (3f - 2f * blend);
            Apply(eased);
            SetFlow(eased);
            SetSurfacePace(eased);
        }

        private void Apply(float amount)
        {
            for (int i = 0; i < calmSurfaces.Length; i++)
            {
                SpriteRenderer renderer = calmSurfaces[i];
                if (renderer == null) continue;
                Color color = renderer.color;
                color.a = calmAlphas[i] * (1f - amount);
                renderer.color = color;
                renderer.enabled = amount < 0.999f;
            }
            if (surgeSurface != null)
            {
                Color color = surgeColor;
                color.a = surgeColor.a * amount;
                surgeSurface.color = color;
                surgeSurface.enabled = amount > 0.001f;
            }
        }

        private void SetFlow(float amount)
        {
            if (flow == null) return;
            flow.SetPace(Mathf.Lerp(calmSpeedScale, surgeSpeedScale, amount), Mathf.Lerp(calmAlphaScale, surgeAlphaScale, amount));
        }

        private void SetSurfacePace(float amount)
        {
            if (stripFlow != null) stripFlow.SetPace(amount);
        }
    }
}
