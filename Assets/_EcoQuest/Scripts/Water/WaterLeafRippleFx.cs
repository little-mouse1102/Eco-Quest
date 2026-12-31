using UnityEngine;

namespace EcoQuest
{
    public sealed class WaterLeafRippleFx : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer[] ripples = new SpriteRenderer[0];
        [SerializeField] private float effectScale = 0.62f;
        [SerializeField] private float lifeSeconds = 1.35f;

        public static WaterLeafRippleFx Current { get; private set; }

        private Color[] baseColors;
        private float[] ages;
        private float[] scales;
        private bool[] active;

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
            int count = ripples.Length;
            baseColors = new Color[count];
            ages = new float[count];
            scales = new float[count];
            active = new bool[count];
            for (int i = 0; i < count; i++)
            {
                if (ripples[i] != null) baseColors[i] = ripples[i].color;
                Hide(i);
            }
        }

        public static void Show(Vector3 worldPosition, float strength = 1f)
        {
            WaterLeafRippleFx instance = Current;
            if (instance == null) instance = FindObjectOfType<WaterLeafRippleFx>();
            if (instance != null) instance.PlayAt(worldPosition, strength);
        }

        private void PlayAt(Vector3 worldPosition, float strength)
        {
            if (ripples.Length == 0) return;
            int slot = -1;
            float oldest = float.MinValue;
            for (int i = 0; i < ripples.Length; i++)
            {
                if (ripples[i] == null) continue;
                if (!active[i])
                {
                    slot = i;
                    break;
                }
                if (ages[i] > oldest)
                {
                    oldest = ages[i];
                    slot = i;
                }
            }
            if (slot < 0) return;
            float localX = transform.InverseTransformPoint(worldPosition).x;
            ripples[slot].transform.localPosition = new Vector3(localX, 0f, 0f);
            scales[slot] = effectScale * Mathf.Max(0.4f, strength);
            ages[slot] = 0f;
            active[slot] = true;
            ripples[slot].enabled = true;
            Apply(slot);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            for (int i = 0; i < ripples.Length; i++)
            {
                if (!active[i]) continue;
                ages[i] += dt;
                if (ages[i] >= lifeSeconds)
                {
                    Hide(i);
                    continue;
                }
                Apply(i);
            }
        }

        private void Apply(int index)
        {
            float t = Mathf.Clamp01(ages[index] / lifeSeconds);
            float grow = 1f - Mathf.Pow(1f - t, 3f);
            float scale = scales[index] * (0.25f + 0.8f * grow);
            SpriteRenderer ripple = ripples[index];
            ripple.transform.localScale = Vector3.one * scale;
            float alpha = Mathf.Clamp01(ages[index] / 0.12f) * Mathf.Pow(1f - t, 1.5f);
            Color color = baseColors[index];
            color.a = baseColors[index].a * alpha;
            ripple.color = color;
        }

        private void Hide(int index)
        {
            active[index] = false;
            ages[index] = 0f;
            if (ripples[index] == null) return;
            ripples[index].enabled = false;
            ripples[index].transform.localScale = Vector3.one * effectScale;
        }
    }
}
