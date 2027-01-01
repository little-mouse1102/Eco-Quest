using UnityEngine;

namespace EcoQuest
{
    public sealed class Level4BackgroundMotion : MonoBehaviour
    {
        [Header("Forest States")]
        [SerializeField] private Level1Game game;
        [SerializeField] private SpriteRenderer[] stateLayers = new SpriteRenderer[0];
        [SerializeField] private int thawAt = 4;
        [SerializeField] private int lushAt = 8;
        [SerializeField] private float stateFadeSeconds = 1.35f;

        [Header("Fireflies")]
        [SerializeField] private Transform[] fireflies = new Transform[0];
        [SerializeField] private SpriteRenderer[] fireflyRenderers = new SpriteRenderer[0];
        [SerializeField] private int fewFireflyCount = 6;
        [SerializeField] private float fireflyFadeSeconds = 1.1f;
        [SerializeField] private float fireflyBaseAlpha = 0.95f;

        [Header("Butterflies")]
        [SerializeField] private Transform[] butterflies = new Transform[0];
        [SerializeField] private SpriteRenderer[] butterflyRenderers = new SpriteRenderer[0];
        [SerializeField] private Sprite[] butterflyFrames = new Sprite[0];
        [SerializeField] private Vector2[] butterflyHomes = new Vector2[0];
        [SerializeField] private Vector2[] butterflyStarts = new Vector2[0];
        [SerializeField] private Vector2[] butterflyRects = new Vector2[0];
        [SerializeField] private float[] butterflySpeeds = new float[0];
        [SerializeField] private float[] butterflyDelays = new float[0];
        [SerializeField] private float[] butterflyFlapSpeeds = new float[0];
        [SerializeField] private float butterflyEmergeSeconds = 3.6f;
        [SerializeField] private float butterflyFadeSeconds = 0.9f;

        private Vector3[] fireflyHomes;
        private Vector3[] fireflyBaseScales;
        private float[] fireflyPhases;
        private float[] fireflyFades;
        private float[] butterflyFades;
        private float[] butterflyClocks;
        private float[] butterflyPhases;
        private float[] layerAlphas;
        private int currentState;
        private int fromState;
        private int toState;
        private float transitionT;
        private bool transitioning;
        private bool initialized;

        private void Awake()
        {
            int fireflyCount = fireflies.Length;
            fireflyHomes = new Vector3[fireflyCount];
            fireflyBaseScales = new Vector3[fireflyCount];
            fireflyPhases = new float[fireflyCount];
            fireflyFades = new float[fireflyCount];
            for (int i = 0; i < fireflyCount; i++)
            {
                if (fireflies[i] != null)
                {
                    fireflyHomes[i] = fireflies[i].position;
                    fireflyBaseScales[i] = fireflies[i].localScale;
                }
                fireflyPhases[i] = Hash01(i, 1.7f) * Mathf.PI * 2f;
            }

            int butterflyCount = butterflies.Length;
            butterflyFades = new float[butterflyCount];
            butterflyClocks = new float[butterflyCount];
            butterflyPhases = new float[butterflyCount];
            for (int i = 0; i < butterflyCount; i++)
            {
                butterflyPhases[i] = Hash01(i, 4.1f) * Mathf.PI * 2f;
            }

            layerAlphas = new float[stateLayers.Length];
            if (game == null) game = FindObjectOfType<Level1Game>();
        }

        private void Start()
        {
            int state = ResolveState();
            currentState = state;
            fromState = state;
            toState = state;
            transitionT = 1f;
            transitioning = false;
            for (int i = 0; i < stateLayers.Length; i++)
            {
                layerAlphas[i] = i == state ? 1f : 0f;
                ApplyLayerAlpha(i);
            }
            for (int i = 0; i < fireflies.Length; i++)
            {
                fireflyFades[i] = FireflyShouldShow(i, state) ? 1f : 0f;
                ApplyFirefly(i, 0f);
            }
            for (int i = 0; i < butterflies.Length; i++)
            {
                butterflyClocks[i] = 0f;
                butterflyFades[i] = 0f;
                ApplyButterfly(i, 0f);
            }
            initialized = true;
        }

        private void Update()
        {
            if (!initialized) return;
            float dt = Time.deltaTime;
            float clock = Time.time;
            int state = ResolveState();

            if (state != currentState && (!transitioning || state != toState))
            {
                fromState = transitioning ? toState : currentState;
                toState = state;
                transitionT = 0f;
                transitioning = true;
            }
            if (transitioning)
            {
                transitionT = Mathf.MoveTowards(transitionT, 1f, dt / Mathf.Max(0.01f, stateFadeSeconds));
                if (transitionT >= 1f)
                {
                    currentState = toState;
                    fromState = toState;
                    transitioning = false;
                }
            }
            for (int i = 0; i < stateLayers.Length; i++)
            {
                float alpha = 0f;
                if (!transitioning)
                {
                    alpha = i == currentState ? 1f : 0f;
                }
                else if (toState > fromState)
                {
                    if (i == fromState) alpha = 1f;
                    else if (i == toState) alpha = transitionT;
                }
                else if (toState < fromState)
                {
                    if (i == toState) alpha = 1f;
                    else if (i == fromState) alpha = 1f - transitionT;
                }
                layerAlphas[i] = alpha;
                ApplyLayerAlpha(i);
            }

            for (int i = 0; i < fireflies.Length; i++)
            {
                bool show = FireflyShouldShow(i, state);
                float goal = show ? 1f : 0f;
                fireflyFades[i] = Mathf.MoveTowards(fireflyFades[i], goal, dt / Mathf.Max(0.01f, fireflyFadeSeconds));
                ApplyFirefly(i, clock);
            }

            bool lush = state >= 2;
            for (int i = 0; i < butterflies.Length; i++)
            {
                float fadeGoal = lush ? 1f : 0f;
                butterflyFades[i] = Mathf.MoveTowards(butterflyFades[i], fadeGoal, dt / Mathf.Max(0.01f, butterflyFadeSeconds));
                if (lush) butterflyClocks[i] += dt;
                else if (butterflyFades[i] <= 0f) butterflyClocks[i] = 0f;
                ApplyButterfly(i, clock);
            }
        }

        private int ResolveState()
        {
            int count = game != null ? game.SortedCount : 0;
            if (count >= lushAt) return 2;
            if (count >= thawAt) return 1;
            return 0;
        }

        private bool FireflyShouldShow(int index, int state)
        {
            if (state >= 2) return true;
            return state == 1 && index < fewFireflyCount;
        }

        private void ApplyLayerAlpha(int index)
        {
            if (index < 0 || index >= stateLayers.Length || stateLayers[index] == null) return;
            Color c = stateLayers[index].color;
            c.a = Mathf.Clamp01(layerAlphas[index]);
            stateLayers[index].color = c;
        }

        private void ApplyFirefly(int index, float clock)
        {
            if (index >= fireflies.Length || fireflies[index] == null) return;
            float phase = fireflyPhases[index];
            float fade = fireflyFades[index];
            float speed = 0.20f + Hash01(index, 5.3f) * 0.26f;
            float rangeX = 0.14f + Hash01(index, 9.1f) * 0.22f;
            float rangeY = 0.09f + Hash01(index, 3.3f) * 0.15f;
            float blink = 0.65f + Hash01(index, 7.7f) * 1.05f;
            Vector3 p = fireflyHomes[index];
            p.x += Mathf.Sin(clock * speed + phase) * rangeX + Mathf.Sin(clock * speed * 0.43f + phase * 1.9f) * rangeX * 0.35f;
            p.y += Mathf.Sin(clock * speed * 0.83f + phase * 1.31f) * rangeY + Mathf.Cos(clock * speed * 0.51f + phase) * rangeY * 0.35f;
            fireflies[index].position = p;
            float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(clock * blink + phase * 2.7f), 1.6f);
            float scalePulse = 0.84f + 0.16f * Mathf.Sin(clock * blink * 0.55f + phase * 0.8f);
            fireflies[index].localScale = fireflyBaseScales[index] * scalePulse;
            if (index < fireflyRenderers.Length && fireflyRenderers[index] != null)
            {
                Color c = fireflyRenderers[index].color;
                c.a = Mathf.Clamp01(fireflyBaseAlpha * fade * (0.28f + 0.72f * pulse));
                fireflyRenderers[index].color = c;
            }
        }

        private void ApplyButterfly(int index, float clock)
        {
            if (index >= butterflies.Length || butterflies[index] == null) return;
            float delay = index < butterflyDelays.Length ? butterflyDelays[index] : 0f;
            float emerge = Mathf.Clamp01((butterflyClocks[index] - delay) / Mathf.Max(0.05f, butterflyEmergeSeconds));
            float ease = emerge * emerge * (3f - 2f * emerge);
            float speed = index < butterflySpeeds.Length ? butterflySpeeds[index] : 0.22f;
            float rangeX = index < butterflyRects.Length ? butterflyRects[index].x : 0.8f;
            float rangeY = index < butterflyRects.Length ? butterflyRects[index].y : 0.3f;
            Vector2 home = index < butterflyHomes.Length ? butterflyHomes[index] : Vector2.zero;
            Vector2 start = index < butterflyStarts.Length ? butterflyStarts[index] : home;
            float phase = butterflyPhases[index];
            Vector2 drift = home + new Vector2(
                Mathf.Sin(clock * speed + phase) * rangeX,
                Mathf.Sin(clock * speed * 1.63f + phase * 1.4f) * rangeY);
            Vector2 p = Vector2.Lerp(start, drift, ease);
            p.y += Mathf.Sin(clock * 2.1f + phase) * 0.035f;
            butterflies[index].position = new Vector3(p.x, p.y, butterflies[index].position.z);
            float tilt = Mathf.Sin(clock * speed * 1.1f + phase) * 7f;
            butterflies[index].localRotation = Quaternion.Euler(0f, 0f, tilt);
            if (index < butterflyRenderers.Length && butterflyRenderers[index] != null)
            {
                SpriteRenderer renderer = butterflyRenderers[index];
                Color c = renderer.color;
                c.a = Mathf.Clamp01(butterflyFades[index] * Mathf.Clamp01(emerge * 1.8f));
                renderer.color = c;
                if (butterflyFrames.Length > 0)
                {
                    float flap = index < butterflyFlapSpeeds.Length ? butterflyFlapSpeeds[index] : 7.2f;
                    int frame = Mathf.FloorToInt(clock * flap + index * 1.7f) % butterflyFrames.Length;
                    if (frame < 0) frame += butterflyFrames.Length;
                    renderer.sprite = butterflyFrames[frame];
                }
            }
        }

        private static float Hash01(int index, float salt)
        {
            float v = Mathf.Sin((index + 1) * 12.9898f + salt) * 43758.5453f;
            return v - Mathf.Floor(v);
        }
    }
}
