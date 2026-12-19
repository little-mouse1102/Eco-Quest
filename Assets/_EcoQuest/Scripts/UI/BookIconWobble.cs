using UnityEngine;

namespace EcoQuest
{
    // Gives the Garbage Book icon a small wobble every couple of seconds, so it looks alive.
    public class BookIconWobble : MonoBehaviour
    {
        public float restTime = 1.8f;    // still
        public float wobbleTime = 0.8f;  // shaking
        public float angle = 6f;         // biggest tilt in degrees
        public float shakes = 3f;        // swings back and forth in one wobble

        float t;

        void Update()
        {
            float cycle = restTime + wobbleTime;
            t += Time.unscaledDeltaTime;
            if (t >= cycle) t -= cycle;

            float z = 0f;
            if (t >= restTime)
            {
                float k = (t - restTime) / wobbleTime;                       // 0..1
                z = Mathf.Sin(k * Mathf.PI * 2f * shakes) * (1f - k) * angle; // swings, dying out
            }
            transform.localRotation = Quaternion.Euler(0f, 0f, z);
        }
    }
}
