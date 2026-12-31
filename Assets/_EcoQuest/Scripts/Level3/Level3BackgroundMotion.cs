using UnityEngine;

namespace EcoQuest
{
    public sealed class Level3BackgroundMotion : MonoBehaviour
    {
        [Header("Clouds")]
        [SerializeField] private Transform[] clouds = new Transform[0];
        [SerializeField] private float[] cloudSpeeds = new float[0];
        [SerializeField] private float cloudWrapMinX = -11.5f;
        [SerializeField] private float cloudWrapMaxX = 11.5f;

        [Header("Lighthouse Beam")]
        [SerializeField] private Transform beamPivot;
        [SerializeField] private SpriteRenderer beamRenderer;
        [SerializeField] private float beamBaseAngle = 6f;
        [SerializeField] private float beamSweepDegrees = 9f;
        [SerializeField] private float beamCycleSeconds = 11f;
        [SerializeField] private float beamMinAlpha = 0.45f;
        [SerializeField] private float beamMaxAlpha = 0.65f;

        [Header("Seagulls")]
        [SerializeField] private Transform[] gulls = new Transform[0];
        [SerializeField] private SpriteRenderer[] gullRenderers = new SpriteRenderer[0];
        [SerializeField] private Sprite[] gullFrames = new Sprite[0];
        [SerializeField] private float[] gullSpeeds = new float[0];
        [SerializeField] private float gullFramesPerSecond = 7.5f;
        [SerializeField] private float gullWrapMinX = -9.5f;
        [SerializeField] private float gullWrapMaxX = 9.5f;
        [SerializeField] private float gullBobAmplitude = 0.06f;
        [SerializeField] private float gullBobFrequency = 0.28f;
        [SerializeField] private float gullPhaseStep = 0.31f;

        private SpriteRenderer[] cloudRenderers;
        private Vector3[] gullBasePositions;
        private float[] gullPhases;

        private void Awake()
        {
            cloudRenderers = new SpriteRenderer[clouds.Length];
            for (int i = 0; i < clouds.Length; i++)
            {
                if (clouds[i] != null) cloudRenderers[i] = clouds[i].GetComponent<SpriteRenderer>();
            }

            gullBasePositions = new Vector3[gulls.Length];
            gullPhases = new float[gulls.Length];
            for (int i = 0; i < gulls.Length; i++)
            {
                if (gulls[i] != null) gullBasePositions[i] = gulls[i].position;
                gullPhases[i] = i * gullPhaseStep;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            MoveClouds(dt);
            MoveBeam();
            AnimateGulls(dt);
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

        private void MoveBeam()
        {
            float phase = (Time.time / Mathf.Max(0.01f, beamCycleSeconds)) * Mathf.PI * 2f;
            float angle = beamBaseAngle + Mathf.Sin(phase) * beamSweepDegrees;
            if (beamPivot != null) beamPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (beamRenderer != null)
            {
                Color c = beamRenderer.color;
                float pulse = 0.5f + 0.5f * Mathf.Sin(phase * 0.7f + 0.9f);
                c.a = Mathf.Lerp(beamMinAlpha, beamMaxAlpha, pulse);
                beamRenderer.color = c;
            }
        }

        private void AnimateGulls(float dt)
        {
            if (gullFrames.Length == 0) return;
            float clock = Time.time * gullFramesPerSecond;
            for (int i = 0; i < gulls.Length; i++)
            {
                if (gulls[i] == null) continue;
                Vector3 p = gulls[i].position;
                float speed = i < gullSpeeds.Length ? gullSpeeds[i] : 0f;
                p.x += speed * dt;
                if (speed >= 0f && p.x > gullWrapMaxX) p.x = gullWrapMinX;
                else if (speed < 0f && p.x < gullWrapMinX) p.x = gullWrapMaxX;
                p.y = gullBasePositions[i].y
                    + Mathf.Sin((Time.time + gullPhases[i]) * gullBobFrequency * 2f * Mathf.PI) * gullBobAmplitude;
                gulls[i].position = p;

                if (i < gullRenderers.Length && gullRenderers[i] != null)
                {
                    int frame = Mathf.FloorToInt(clock + gullPhases[i] * 10f) % gullFrames.Length;
                    if (frame < 0) frame += gullFrames.Length;
                    gullRenderers[i].sprite = gullFrames[frame];
                }
            }
        }
    }
}
