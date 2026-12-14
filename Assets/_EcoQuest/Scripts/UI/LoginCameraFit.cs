using UnityEngine;

namespace EcoQuest
{
    // Login camera: always shows the full width of the background (tree door on the left, rock arch on the right).
    // In a squarer window (like the levels' 1280 x 905) it zooms out a little; the background is taller,
    // so there is still sky above and ground below. In a 16:9 window it stays at the normal size.
    [RequireComponent(typeof(Camera))]
    public class LoginCameraFit : MonoBehaviour
    {
        public float backgroundWidth = 19.2f;    // world width of the Login background
        public float minSize = 5.4f;             // the normal camera size (same as the levels)
        public float maxSize = 6.78f;            // half the height of the tall background
        public float liftPerZoom = 0.64f;        // when zoomed out, move up so the extra space is mostly sky, not ground

        Camera cam;

        void Awake()
        {
            cam = GetComponent<Camera>();
            Fit();
        }

        void Update()
        {
            Fit();                               // keeps working if the window size changes
        }

        void Fit()
        {
            if (cam == null || cam.aspect <= 0f) return;
            float size = backgroundWidth / 2f / cam.aspect;
            cam.orthographicSize = Mathf.Clamp(size, minSize, maxSize);
            Vector3 p = transform.position;
            p.y = (cam.orthographicSize - minSize) * liftPerZoom;
            transform.position = p;
        }
    }
}
