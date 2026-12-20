using UnityEngine;

namespace EcoQuest
{
    // Makes a stone float gently: it bobs up and down and tilts a little.
    // Put it on each stone. For the heart, set Pulse above 0 so it also grows and shrinks.
    public class FloatingStone : MonoBehaviour
    {
        public float floatHeight = 0.08f;   // how far it moves up and down (in units)
        public float floatSide = 0f;        // how far it drifts left and right (in units)
        public float floatSpeed = 1.2f;     // how fast it moves
        public float swingAngle = 4f;       // how much it tilts left and right (degrees)
        public float pulse = 0f;            // heart only: 0.04 = grows and shrinks by 4%

        private Vector3 startPos;
        private Vector3 startScale;
        private float offset;
        private float startAngle;

        void Start()
        {
            startPos = transform.position;
            startScale = transform.localScale;
            startAngle = transform.eulerAngles.z;   // keep the piece's own tilt
            // A fixed starting moment per stone (from its name and place) instead of a random one:
            // every stone still swings at its own pace, but Login and Ending show exactly the same motion.
            float h = 0f;
            foreach (char c in name) h = Mathf.Repeat(h * 31f + c, 97f);
            offset = h * 0.1f + Mathf.Abs(startPos.x) * 0.37f + Mathf.Abs(startPos.y) * 0.61f;
        }

        void Update()
        {
            float t = Time.time * floatSpeed + offset;
            transform.position = startPos + new Vector3(Mathf.Sin(t * 0.6f) * floatSide, Mathf.Sin(t) * floatHeight, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, startAngle + Mathf.Sin(t * 0.7f) * swingAngle);
            transform.localScale = startScale * (1f + Mathf.Sin(t * 2f) * pulse);
        }
    }
}
