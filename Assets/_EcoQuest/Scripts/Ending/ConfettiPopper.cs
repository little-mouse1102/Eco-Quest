using System.Collections;
using UnityEngine;

namespace EcoQuest
{
    // A party popper on the ground. Fire(): it kicks back with a bang and a burst of confetti and
    // streamers shoots out of its opening, flies up, then tumbles down.
    // Mirror it (negative X scale) to shoot the other way.
    public class ConfettiPopper : MonoBehaviour
    {
        public Vector2 mouthLocal = new Vector2(0.375f, 0.92f);   // centre of the opening (sprite units)
        public Vector2 tipLocal = new Vector2(-2.495f, -3.17f);   // the pointy end (sprite units)
        public Sprite[] pieces;              // confetti, sparks, small ribbons
        public Sprite flash;                 // little puff at the opening
        public int amount = 42;
        public float spread = 24f;           // degrees either side of the popper's direction
        public Vector2 speed = new Vector2(7f, 11.5f);
        public int order = 12;
        public AudioClip popSound;

        AudioSource audioSource;
        Vector3 homePos, homeScale;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            homePos = transform.position;
            homeScale = transform.localScale;
        }

        public void Fire()
        {
            StopAllCoroutines();
            transform.position = homePos;
            transform.localScale = homeScale;
            StartCoroutine(Kick());

            Vector3 mouth = transform.TransformPoint(mouthLocal);
            Vector3 dir = transform.TransformDirection((Vector3)(mouthLocal - tipLocal)).normalized;
            float baseAng = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            if (flash != null)
            {
                var f = FlyingPiece.Spawn(flash, mouth, 1.0f, order, transform.parent);
                f.life = 0.35f; f.fadeFrom = 0f;
            }
            if (pieces == null || pieces.Length == 0) return;
            for (int i = 0; i < amount; i++)
            {
                float a = (baseAng + Random.Range(-spread, spread)) * Mathf.Deg2Rad;
                var p = FlyingPiece.Spawn(pieces[Random.Range(0, pieces.Length)], mouth, Random.Range(0.22f, 0.45f), order, transform.parent);
                p.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(speed.x, speed.y);
                p.drag = 1.1f;
                p.gravity = 5f;
                p.spin = Random.Range(-360f, 360f);
                p.flutter = Random.Range(0.6f, 1.6f);
                p.life = Random.Range(3f, 4.2f);
                p.fadeFrom = 0.7f;
            }
            if (popSound != null) audioSource.PlayOneShot(popSound, 0.8f);
        }

        IEnumerator Kick()
        {
            // jumps back a little and squashes, then settles
            Vector3 back = -transform.TransformDirection((Vector3)(mouthLocal - tipLocal)).normalized * 0.18f;
            for (float e = 0f; e < 0.3f; e += Time.deltaTime)
            {
                float k = e / 0.3f;
                float s = Mathf.Sin(k * Mathf.PI);
                transform.position = homePos + back * s;
                transform.localScale = new Vector3(homeScale.x * (1f + 0.1f * s), homeScale.y * (1f - 0.1f * s), homeScale.z);
                yield return null;
            }
            transform.position = homePos;
            transform.localScale = homeScale;
        }
    }
}
