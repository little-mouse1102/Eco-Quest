using UnityEngine;

namespace EcoQuest
{
    public sealed class WaterSplashFx : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer foam;
        [SerializeField] private SpriteRenderer rippleA;
        [SerializeField] private SpriteRenderer rippleB;
        [SerializeField] private SpriteRenderer[] drops = new SpriteRenderer[0];
        [SerializeField] private float effectScale = 0.64f;
        [SerializeField] private float lifeSeconds = 0.85f;

        public static WaterSplashFx Current { get; private set; }

        private Vector3 home;
        private Vector3 foamHome;
        private Vector3 rippleAHome;
        private Vector3 rippleBHome;
        private Vector3[] dropHomes;
        private Color foamBase;
        private Color rippleABase;
        private Color rippleBBase;
        private Color[] dropBases;
        private float[] dropVx;
        private float[] dropVy;
        private float[] dropDelay;
        private float[] dropScale;
        private float clock;
        private float activeSize;
        private bool playing;

        private void OnEnable()
        {
            Current = this;
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
        }

        private void Awake()
        {
            home = transform.localPosition;
            if (foam != null)
            {
                foamHome = foam.transform.localPosition;
                foamBase = foam.color;
            }
            if (rippleA != null)
            {
                rippleAHome = rippleA.transform.localPosition;
                rippleABase = rippleA.color;
            }
            if (rippleB != null)
            {
                rippleBHome = rippleB.transform.localPosition;
                rippleBBase = rippleB.color;
            }
            int count = drops.Length;
            dropHomes = new Vector3[count];
            dropBases = new Color[count];
            dropVx = new float[count];
            dropVy = new float[count];
            dropDelay = new float[count];
            dropScale = new float[count];
            for (int i = 0; i < count; i++)
            {
                if (drops[i] == null) continue;
                dropHomes[i] = drops[i].transform.localPosition;
                dropBases[i] = drops[i].color;
            }
            Hide();
        }

        public static void Show(Vector3 worldPosition, float strength = 1f)
        {
            WaterSplashFx instance = Current;
            if (instance == null) instance = FindObjectOfType<WaterSplashFx>();
            if (instance != null) instance.PlayAt(worldPosition, strength);
        }

        private void PlayAt(Vector3 worldPosition, float strength)
        {
            if (playing && clock < 0.08f) return;
            float localX = home.x;
            if (transform.parent != null) localX = transform.parent.InverseTransformPoint(worldPosition).x;
            Vector3 position = home;
            position.x = localX;
            transform.localPosition = position;
            activeSize = effectScale * Mathf.Max(0.5f, strength);
            int count = drops.Length;
            for (int i = 0; i < count; i++)
            {
                float spread = count > 1 ? Mathf.Lerp(-1f, 1f, (i + 0.5f) / count) : 0f;
                dropVx[i] = spread * Random.Range(0.62f, 0.9f) + Random.Range(-0.08f, 0.08f);
                dropVy[i] = Random.Range(1.55f, 2.15f);
                dropDelay[i] = Random.Range(0f, 0.05f);
                dropScale[i] = Random.Range(0.25f, 0.34f);
            }
            clock = 0f;
            playing = true;
            Apply(0f);
        }

        private void Update()
        {
            if (!playing) return;
            clock += Time.deltaTime;
            Apply(clock);
            if (clock >= lifeSeconds) Hide();
        }

        private void Apply(float elapsed)
        {
            float size = activeSize;
            float foamT = elapsed / 0.55f;
            if (foam != null)
            {
                bool visible = foamT < 1f;
                foam.enabled = visible;
                if (visible)
                {
                    float grow = 0.62f + 0.43f * EaseOut(foamT);
                    foam.transform.localPosition = new Vector3(foamHome.x, 0.37f * size, foamHome.z);
                    foam.transform.localScale = Vector3.one * (size * grow);
                    float alpha = EaseOut(elapsed / 0.1f) * (1f - Mathf.SmoothStep(0.42f, 1f, Mathf.Clamp01(foamT)));
                    SetAlpha(foam, foamBase, alpha);
                }
            }
            ApplyRipple(rippleA, rippleAHome, rippleABase, elapsed, 0f, 0.5f, 1.05f, 0.8f, 1.35f, 1f, size);
            ApplyRipple(rippleB, rippleBHome, rippleBBase, elapsed, 0.08f, 0.42f, 1f, 0.75f, 1.5f, 0.7f, size);
            for (int i = 0; i < drops.Length; i++)
            {
                SpriteRenderer drop = drops[i];
                if (drop == null) continue;
                float t = elapsed - dropDelay[i];
                bool visible = t > 0f && t < 0.85f;
                drop.enabled = visible;
                if (!visible) continue;
                float y = 0.06f + dropVy[i] * t - 2.5f * t * t;
                drop.transform.localPosition = new Vector3(dropHomes[i].x + dropVx[i] * t, y, dropHomes[i].z);
                float shrink = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(t / 0.85f));
                drop.transform.localScale = Vector3.one * (dropScale[i] * shrink);
                float alpha = Mathf.Clamp01(t * 14f) * Mathf.Clamp01((0.85f - t) / 0.22f);
                SetAlpha(drop, dropBases[i], alpha);
            }
        }

        private static void ApplyRipple(SpriteRenderer ripple, Vector3 rippleHome, Color baseColor, float elapsed,
            float delay, float startScale, float growScale, float life, float fadePower, float opacity, float size)
        {
            if (ripple == null) return;
            float t = (elapsed - delay) / life;
            bool visible = t > 0f && t < 1f;
            ripple.enabled = visible;
            if (!visible) return;
            ripple.transform.localPosition = new Vector3(rippleHome.x, -0.02f * size, rippleHome.z);
            ripple.transform.localScale = Vector3.one * (size * (startScale + growScale * EaseOut(t)));
            float alpha = Mathf.Clamp01((elapsed - delay) * 12f) * Mathf.Pow(1f - Mathf.Clamp01(t), fadePower) * opacity;
            SetAlpha(ripple, baseColor, alpha);
        }

        private static void SetAlpha(SpriteRenderer renderer, Color baseColor, float amount)
        {
            Color color = baseColor;
            color.a = baseColor.a * Mathf.Clamp01(amount);
            renderer.color = color;
        }

        private void Hide()
        {
            playing = false;
            clock = 0f;
            if (foam != null) foam.enabled = false;
            if (rippleA != null) rippleA.enabled = false;
            if (rippleB != null) rippleB.enabled = false;
            for (int i = 0; i < drops.Length; i++)
            {
                if (drops[i] != null) drops[i].enabled = false;
            }
        }

        private static float EaseOut(float value)
        {
            float t = Mathf.Clamp01(value);
            float inverse = 1f - t;
            return 1f - inverse * inverse * inverse;
        }
    }
}
