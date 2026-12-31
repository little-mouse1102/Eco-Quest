using UnityEngine;

namespace EcoQuest
{
    public sealed class Level1BackgroundMotion : MonoBehaviour
    {
        [Header("Clouds")]
        [SerializeField] private Transform[] clouds = new Transform[0];
        [SerializeField] private float[] cloudSpeeds = new float[0];
        [SerializeField] private float cloudWrapMinX = -9.5f;
        [SerializeField] private float cloudWrapMaxX = 9.5f;

        [Header("Sun")]
        [SerializeField] private Transform sun;
        [SerializeField] private SpriteRenderer sunRenderer;
        [SerializeField] private float sunAlphaMin = 0.56f;
        [SerializeField] private float sunAlphaMax = 0.86f;
        [SerializeField] private float sunScalePulse = 0.035f;
        [SerializeField] private float sunCycleSeconds = 5.5f;

        [Header("Windmill")]
        [SerializeField] private Transform rotor;
        [SerializeField] private float rotorDegreesPerSecond = 24f;

        [Header("Birds")]
        [SerializeField] private Transform[] birds = new Transform[0];
        [SerializeField] private SpriteRenderer[] birdRenderers = new SpriteRenderer[0];
        [SerializeField] private float[] birdSpeeds = new float[0];
        [SerializeField] private Sprite[] birdFrames = new Sprite[0];
        [SerializeField] private float birdFramesPerSecond = 9f;
        [SerializeField] private float birdWrapMinX = -9.5f;
        [SerializeField] private float birdWrapMaxX = 9.5f;
        [SerializeField] private float birdBobAmplitude = 0.05f;
        [SerializeField] private float birdBobFrequency = 0.45f;

        private SpriteRenderer[] cloudRenderers;
        private Vector3 sunBaseScale;
        private Color sunBaseColor;
        private Vector3[] birdBasePositions;
        private float[] birdPhases;

        private void Awake()
        {
            if (sun != null)
            {
                sunBaseScale = sun.localScale;
                if (sunRenderer != null) sunBaseColor = sunRenderer.color;
            }

            cloudRenderers = new SpriteRenderer[clouds.Length];
            for (int i = 0; i < clouds.Length; i++)
                cloudRenderers[i] = clouds[i] != null ? clouds[i].GetComponent<SpriteRenderer>() : null;

            birdBasePositions = new Vector3[birds.Length];
            birdPhases = new float[birds.Length];
            for (int i = 0; i < birds.Length; i++)
            {
                if (birds[i] != null) birdBasePositions[i] = birds[i].position;
                birdPhases[i] = i * 0.31f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            MoveClouds(dt);
            PulseSun();
            if (rotor != null) rotor.Rotate(0f, 0f, rotorDegreesPerSecond * dt, Space.Self);
            AnimateBirds(dt);
        }

        private void MoveClouds(float dt)
        {
            for (int i = 0; i < clouds.Length; i++)
            {
                if (clouds[i] == null || cloudRenderers[i] == null) continue;
                float speed = i < cloudSpeeds.Length ? cloudSpeeds[i] : 0f;
                Vector3 p = clouds[i].position;
                p.x += speed * dt;

                Bounds bounds = cloudRenderers[i].bounds;
                if (speed < 0f && bounds.max.x < cloudWrapMinX) p.x = cloudWrapMaxX + bounds.extents.x;
                else if (speed > 0f && bounds.min.x > cloudWrapMaxX) p.x = cloudWrapMinX - bounds.extents.x;
                clouds[i].position = p;
            }
        }

        private void PulseSun()
        {
            if (sun == null) return;
            float phase = (Time.time / Mathf.Max(0.01f, sunCycleSeconds)) * Mathf.PI * 2f;
            float wave = 0.5f - 0.5f * Mathf.Cos(phase);
            float eased = wave * wave * (3f - 2f * wave);
            sun.localScale = sunBaseScale * (1f + Mathf.Lerp(-sunScalePulse, sunScalePulse, eased));
            if (sunRenderer != null)
            {
                Color c = sunBaseColor;
                c.a = Mathf.Lerp(sunAlphaMin, sunAlphaMax, eased);
                sunRenderer.color = c;
            }
        }

        private void AnimateBirds(float dt)
        {
            if (birdFrames.Length == 0) return;
            float clock = Time.time * birdFramesPerSecond;
            for (int i = 0; i < birds.Length; i++)
            {
                if (birds[i] == null) continue;
                Vector3 p = birds[i].position;
                float speed = i < birdSpeeds.Length ? birdSpeeds[i] : 0f;
                p.x += speed * dt;
                if (speed >= 0f && p.x > birdWrapMaxX) p.x = birdWrapMinX;
                else if (speed < 0f && p.x < birdWrapMinX) p.x = birdWrapMaxX;
                p.y = birdBasePositions[i].y
                    + Mathf.Sin((Time.time + birdPhases[i]) * birdBobFrequency * 2f * Mathf.PI) * birdBobAmplitude;
                birds[i].position = p;

                if (i < birdRenderers.Length && birdRenderers[i] != null)
                {
                    int frame = Mathf.FloorToInt(clock + birdPhases[i] * 10f) % birdFrames.Length;
                    if (frame < 0) frame += birdFrames.Length;
                    birdRenderers[i].sprite = birdFrames[frame];
                }
            }
        }
    }
}
