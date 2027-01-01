using UnityEngine;

namespace EcoQuest
{
    // The lower lever closes the circuit once for this playthrough.
    public sealed class SnowLampCircuit : InteractableBase
    {
        [SerializeField] private SpriteRenderer switchHandle;
        [SerializeField] private Sprite connectedHandle;
        [SerializeField] private SpriteRenderer[] lamps;
        [SerializeField] private Sprite lampOn;
        [SerializeField] private Sprite lampOff;
        [SerializeField] private Transform bulb;

        private SpriteRenderer shade;
        private Texture2D falloff;
        private Sprite mask;
        private SpriteRenderer blackout;
        private static readonly Color32 Night = new Color32(3, 7, 22, 238);
        private float elapsed;
        public bool Connected { get; private set; }
        public override string GetPrompt() => "E   Restore power";

        private void Awake()
        {
            // A single world-space overlay leaves the inventory and pause controls usable.
            // Generate the soft edge once. Both opaque borders extend beyond the camera.
            const int width = 768, height = 540;
            const float pixelsPerUnit = 49f;
            Vector2 center = new Vector2(0f, .82f);
            Vector2 light = (Vector2)bulb.position - center;
            falloff = new Texture2D(width, height, TextureFormat.RGBA32, false);
            falloff.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; ++y)
            for (int x = 0; x < width; ++x)
            {
                var point = new Vector2(x - width / 2f, y - height / 2f) / pixelsPerUnit;
                float d = Vector2.Distance(point, light);
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.48f, 5.45f, d));
                pixels[y * width + x] = new Color32(Night.r, Night.g, Night.b, (byte)(8 + (Night.a - 8) * edge));
            }
            falloff.SetPixels32(pixels);
            falloff.Apply(false, true);
            mask = Sprite.Create(falloff, new Rect(0, 0, width, height),
                new Vector2(.5f, .5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            shade = new GameObject("Unpowered area").AddComponent<SpriteRenderer>();
            shade.transform.SetParent(transform, true);
            shade.transform.position = center;
            shade.sortingOrder = 90;
            shade.sprite = mask;
            blackout = new GameObject("Blackout").AddComponent<SpriteRenderer>();
            blackout.transform.SetParent(shade.transform, false);
            blackout.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(.5f, .5f), Texture2D.whiteTexture.width, 0, SpriteMeshType.FullRect);
            blackout.transform.localScale = new Vector3(16, 11, 1);
            blackout.color = Night;
            blackout.sortingOrder = 91;
            SetPilot(true);
        }

        private void Update()
        {
            if (Connected) return;
            elapsed = Mathf.Repeat(elapsed + Time.deltaTime, 6f);
            bool dark = elapsed >= 5f;
            if (blackout.enabled != dark) SetPilot(!dark);
        }

        private void SetPilot(bool lit)
        {
            lamps[0].sprite = lit ? lampOn : lampOff;
            shade.enabled = lit;
            blackout.enabled = !lit;
        }

        public override void Interact(GameObject interactor)
        {
            if (!Connected && interactor.CompareTag("Player")) Connect();
        }

        public void Connect()
        {
            Connected = true;
            SetCanInteract(false);
            switchHandle.sprite = connectedHandle;
            foreach (var lamp in lamps) lamp.sprite = lampOn;
            shade.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (blackout != null) Destroy(blackout.sprite);
            Destroy(mask);
            Destroy(falloff);
        }
    }
}
