using System;
using System.Collections;
using UnityEngine;

namespace EcoQuest
{
    // One moving piece (a spark, a bit of confetti, a ribbon, a flower...).
    // It moves by its speed, slows down (drag), falls (gravity), sways, spins, flutters and fades out.
    public class FlyingPiece : MonoBehaviour
    {
        public Vector2 velocity;
        public float gravity;            // units per second per second, pulls down
        public float drag;               // how fast it slows down (0 = never)
        public float spin;               // degrees per second
        public float swayAmp;            // side-to-side swing (units)
        public float swayFreq;           // swings per second
        public float flutter;            // flips per second (paper turning over); 0 = no flip
        public float life = 2f;          // seconds before it is gone
        public float fadeFrom = 0.65f;   // starts to fade after this part of its life
        public float twinkle;            // 0..1: flickers near the end, like a firework spark
        public float bottom = -9f;       // removed when it falls below this

        SpriteRenderer sr;
        Vector3 basePos, baseScale;
        float age, phase, angle;
        Color baseColor;

        public static FlyingPiece Spawn(Sprite sprite, Vector3 pos, float size, int order, Transform parent)
        {
            var go = new GameObject(sprite != null ? sprite.name : "Piece");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            float big = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) : 1f;
            go.transform.localScale = Vector3.one * (size / Mathf.Max(big, 0.0001f));
            return go.AddComponent<FlyingPiece>();
        }

        void Start()
        {
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr.color;
            basePos = transform.position;
            baseScale = transform.localScale;
            phase = UnityEngine.Random.Range(0f, 10f);
            angle = UnityEngine.Random.Range(0f, 360f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            velocity *= Mathf.Exp(-drag * dt);
            velocity.y -= gravity * dt;
            basePos += (Vector3)(velocity * dt);
            float sway = swayAmp * Mathf.Sin((age * swayFreq + phase) * Mathf.PI * 2f);
            transform.position = basePos + new Vector3(sway, 0f, 0f);

            angle += spin * dt;
            // swaying things also tilt with the swing, like a falling leaf
            float tilt = swayAmp > 0f ? 25f * Mathf.Cos((age * swayFreq + phase) * Mathf.PI * 2f) : 0f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle + tilt);

            if (flutter > 0f)
            {
                float f = Mathf.Cos((age * flutter + phase) * Mathf.PI * 2f);
                transform.localScale = new Vector3(baseScale.x * Mathf.Lerp(0.15f, 1f, Mathf.Abs(f)), baseScale.y, 1f);
            }

            float k = Mathf.InverseLerp(life * fadeFrom, life, age);
            float a = 1f - k * k;
            if (twinkle > 0f && k > 0f) a *= 1f - twinkle * (0.5f + 0.5f * Mathf.Sin(age * 40f + phase * 7f)) * k;
            sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * a);

            if (age >= life || basePos.y < bottom) Destroy(gameObject);
        }
    }
}
