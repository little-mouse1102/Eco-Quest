using UnityEngine;

namespace EcoQuest
{
    public sealed class WaterSurfaceFlow : MonoBehaviour
    {
        [SerializeField] private float scrollSpeed = 0.018f;

        private Material runtimeMaterial;
        private float scroll;
        private float speedScale = 1f;

        private void Awake()
        {
            SpriteRenderer renderer = GetComponent<SpriteRenderer>();
            if (renderer != null) runtimeMaterial = renderer.material;
        }

        public void SetPace(float pace)
        {
            speedScale = Mathf.Max(0f, pace);
        }

        private void Update()
        {
            if (runtimeMaterial == null) return;
            scroll += scrollSpeed * speedScale * Time.deltaTime;
            if (scroll >= 1f) scroll -= Mathf.Floor(scroll);
            runtimeMaterial.SetFloat("_Scroll", scroll);
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
        }
    }
}
