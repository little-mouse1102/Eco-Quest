using System;
using System.Collections;
using UnityEngine;

namespace EcoQuest
{
    // Things that keep falling from the top: confetti, ribbons, flowers, leaves.
    public class FallingStuff : MonoBehaviour
    {
        [Serializable]
        public class Kind
        {
            public string name;
            public Sprite[] sprites;
            public float perSecond = 4f;
            public Vector2 size = new Vector2(0.3f, 0.5f);       // world size (min, max)
            public Vector2 fallSpeed = new Vector2(1f, 2f);      // units per second (min, max)
            public float sway = 0.3f;
            public float swaySpeed = 0.6f;
            public float spin = 120f;
            public float flutter = 1f;
            public int order = 12;
            [HideInInspector] public float due;
        }

        public Kind[] kinds;
        public float top = 8.2f;
        public float halfWidth = 9.8f;
        public bool playing;

        public void Play() { playing = true; }
        public void Stop() { playing = false; }

        void Update()
        {
            if (!playing || kinds == null) return;
            foreach (var k in kinds)
            {
                if (k.sprites == null || k.sprites.Length == 0) continue;
                k.due += k.perSecond * Time.deltaTime;
                while (k.due >= 1f)
                {
                    k.due -= 1f;
                    var pos = new Vector3(UnityEngine.Random.Range(-halfWidth, halfWidth), top + UnityEngine.Random.Range(0f, 1f), 0f);
                    var p = FlyingPiece.Spawn(k.sprites[UnityEngine.Random.Range(0, k.sprites.Length)], pos,
                                              UnityEngine.Random.Range(k.size.x, k.size.y), k.order, transform);
                    p.velocity = new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f), -UnityEngine.Random.Range(k.fallSpeed.x, k.fallSpeed.y));
                    p.swayAmp = k.sway * UnityEngine.Random.Range(0.6f, 1.4f);
                    p.swayFreq = k.swaySpeed * UnityEngine.Random.Range(0.7f, 1.3f);
                    p.spin = UnityEngine.Random.Range(-k.spin, k.spin);
                    p.flutter = k.flutter * UnityEngine.Random.Range(0.6f, 1.4f);
                    p.life = 30f;
                    p.fadeFrom = 1f;
                    p.bottom = -9f;
                }
            }
        }
    }
}
