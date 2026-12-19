using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Turns the Garbage Book icon's page. The drawings are stacked on top of each other
    // (frames[0] = closed book, last = page lifted the most). The script runs a playhead
    // up through the frames and back down, blending between neighbours, and rocks the book
    // a little while the page moves, so the turn carries through instead of just fading.
    public class BookIconFlip : MonoBehaviour
    {
        public Image[] frames = new Image[0];
        public RectTransform rock;      // the icon, tilted slightly while the page moves

        public float restTime = 1.3f;   // book lies still
        public float upTime = 0.55f;    // corner is peeled up
        public float hangTime = 0.25f;  // held up for a moment
        public float downTime = 0.55f;  // page falls back, like paper settling
        public float rockAngle = -1.0f;
        public float rockScale = 0.015f;

        float t;

        void Start()
        {
            if (rock == null) rock = transform as RectTransform;
            Apply(0f);
        }

        void Update()
        {
            if (frames == null || frames.Length == 0) return;
            float cycle = restTime + upTime + hangTime + downTime;
            t += Time.unscaledDeltaTime;
            if (t >= cycle) t -= cycle;

            float p;                                   // 0 = flat, 1 = page lifted the most
            if (t < restTime) p = 0f;
            else if (t < restTime + upTime)
            {
                float k = (t - restTime) / upTime;
                p = 1f - (1f - k) * (1f - k);          // fast away from the page, easing in
            }
            else if (t < restTime + upTime + hangTime) p = 1f;
            else
            {
                float k = (t - restTime - upTime - hangTime) / downTime;
                p = 1f - k * k;                        // falls slowly at first, then drops
            }

            Apply(Mathf.Clamp01(p));
        }

        void Apply(float p)
        {
            int last = frames.Length - 1;
            float pos = p * last;                      // where the playhead sits between drawings
            int lo = Mathf.Clamp(Mathf.FloorToInt(pos), 0, last);
            int hi = Mathf.Min(lo + 1, last);
            float f = pos - lo;

            // the lower picture stays fully opaque and only the next one fades in over it,
            // so the book never turns see-through in the middle of a blend
            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] == null) continue;
                float a = 0f;
                if (i == lo) a = 1f;
                if (i == hi && hi != lo) a = f;
                var c = frames[i].color;
                frames[i].color = new Color(c.r, c.g, c.b, a);
            }

            if (rock != null)
            {
                rock.localRotation = Quaternion.Euler(0f, 0f, rockAngle * p);
                float s = 1f + rockScale * p;
                rock.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
