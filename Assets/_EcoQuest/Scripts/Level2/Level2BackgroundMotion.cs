using UnityEngine;

namespace EcoQuest
{
    public sealed class Level2BackgroundMotion : MonoBehaviour
    {
        [Header("Clouds")]
        [SerializeField] private Transform[] clouds = new Transform[0];
        [SerializeField] private float[] cloudSpeeds = new float[0];
        [SerializeField] private float cloudWrapMinX = -11.5f;
        [SerializeField] private float cloudWrapMaxX = 11.5f;

        [Header("Tree Branch")]
        [SerializeField] private Transform branchPivot;
        [SerializeField] private SpriteRenderer branchCalm;
        [SerializeField] private SpriteRenderer branchWind;
        [SerializeField] private float idleSwayDegrees = 0.25f;
        [SerializeField] private float idleSwayCycleSeconds = 5.6f;
        [SerializeField] private float gustSwayDegrees = 1.15f;
        [SerializeField] private float gustIntervalMinSeconds = 7.5f;
        [SerializeField] private float gustIntervalMaxSeconds = 11.5f;
        [SerializeField] private float gustDurationMinSeconds = 1.6f;
        [SerializeField] private float gustDurationMaxSeconds = 2.6f;
        [SerializeField] private float firstGustDelayMinSeconds = 2.5f;
        [SerializeField] private float firstGustDelayMaxSeconds = 4.5f;
        [SerializeField] private float branchWindMinAlpha = 0f;
        [SerializeField] private float branchWindMaxAlpha = 0.95f;

        [Header("Falling Leaves")]
        [SerializeField] private Sprite[] leafSprites = new Sprite[0];
        [SerializeField] private float leafSpawnMinX = 2.4f;
        [SerializeField] private float leafSpawnMaxX = 7.2f;
        [SerializeField] private float leafSpawnMinY = 2.4f;
        [SerializeField] private float leafSpawnMaxY = 4.0f;
        [SerializeField] private float leafLandingY = -4.02f;
        [SerializeField] private float leafFallSpeedMin = 0.5f;
        [SerializeField] private float leafFallSpeedMax = 0.8f;
        [SerializeField] private float leafScaleMin = 0.03f;
        [SerializeField] private float leafScaleMax = 0.042f;
        [SerializeField] private float gustLeafIntervalMin = 0.35f;
        [SerializeField] private float gustLeafIntervalMax = 0.65f;
        [SerializeField] private int leavesPerGustMin = 2;
        [SerializeField] private int leavesPerGustMax = 3;
        [SerializeField] private int maxLeaves = 14;
        [SerializeField] private int fallingLeafSortingOrder = -180;
        [SerializeField] private float leafSwayAmplitude = 0.22f;
        [SerializeField] private float leafSwayMinFrequency = 0.35f;
        [SerializeField] private float leafSwayMaxFrequency = 0.6f;

        private SpriteRenderer[] cloudRenderers;
        private Color windBaseColor = Color.white;
        private Transform leafPool;
        private PooledLeaf[] leaves;
        private float gustCooldown;
        private float gustTimeLeft;
        private float gustElapsed;
        private float gustDuration;
        private int leavesLeftInGust;
        private float leafTimer;

        private sealed class PooledLeaf
        {
            public GameObject gameObject;
            public Transform transform;
            public SpriteRenderer renderer;
            public bool active;
            public float baseX;
            public float fallSpeed;
            public float swayPhase;
            public float swayFrequency;
            public float swayAmplitude;
            public float rotationSpeed;
        }

        private void Awake()
        {
            cloudRenderers = new SpriteRenderer[clouds.Length];
            for (int i = 0; i < clouds.Length; i++)
            {
                if (clouds[i] != null) cloudRenderers[i] = clouds[i].GetComponent<SpriteRenderer>();
            }
            if (branchCalm != null)
            {
                Color calmColor = branchCalm.color;
                calmColor.a = 1f;
                branchCalm.color = calmColor;
            }
            if (branchWind != null) windBaseColor = branchWind.color;

            leafPool = new GameObject("Leaf Pool").transform;
            leafPool.SetParent(transform, false);
            leaves = new PooledLeaf[maxLeaves];
            for (int i = 0; i < maxLeaves; i++)
            {
                var go = new GameObject("Leaf " + (i + 1));
                go.transform.SetParent(leafPool, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = fallingLeafSortingOrder;
                go.SetActive(false);
                leaves[i] = new PooledLeaf { gameObject = go, transform = go.transform, renderer = sr };
            }

            gustCooldown = Random.Range(firstGustDelayMinSeconds, firstGustDelayMaxSeconds);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            UpdateGusts(dt);
            MoveClouds(dt);
            MoveBranch();
            UpdateLeaves(dt);
        }

        private void UpdateGusts(float dt)
        {
            if (gustTimeLeft > 0f)
            {
                gustTimeLeft -= dt;
                gustElapsed += dt;
                if (gustTimeLeft <= 0f)
                {
                    gustTimeLeft = 0f;
                    leavesLeftInGust = 0;
                    gustCooldown = Random.Range(gustIntervalMinSeconds, gustIntervalMaxSeconds);
                    return;
                }
                leafTimer -= dt;
                if (leafTimer <= 0f && leavesLeftInGust > 0)
                {
                    if (SpawnLeaf()) leavesLeftInGust--;
                    leafTimer = Random.Range(gustLeafIntervalMin, gustLeafIntervalMax);
                }
                return;
            }

            gustCooldown -= dt;
            if (gustCooldown <= 0f)
            {
                gustDuration = Random.Range(gustDurationMinSeconds, gustDurationMaxSeconds);
                gustTimeLeft = gustDuration;
                gustElapsed = 0f;
                leavesLeftInGust = Random.Range(leavesPerGustMin, leavesPerGustMax + 1);
                leafTimer = 0.15f;
            }
        }

        private float GustEnvelope()
        {
            if (gustTimeLeft <= 0f || gustDuration <= 0.001f) return 0f;
            float t = Mathf.Clamp01(gustElapsed / gustDuration);
            return Mathf.Sin(t * Mathf.PI);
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

        private void MoveBranch()
        {
            float idlePhase = (Time.time / Mathf.Max(0.01f, idleSwayCycleSeconds)) * Mathf.PI * 2f;
            float idle = Mathf.Sin(idlePhase) * 0.7f + Mathf.Sin(idlePhase * 0.47f + 1.3f) * 0.3f;
            float gust = GustEnvelope();
            float angle = idle * idleSwayDegrees + gust * gustSwayDegrees;
            if (branchPivot != null) branchPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (branchWind != null)
            {
                Color c = windBaseColor;
                c.a = Mathf.Lerp(branchWindMinAlpha, branchWindMaxAlpha, gust);
                branchWind.color = c;
            }
        }

        private void UpdateLeaves(float dt)
        {
            if (leaves == null) return;
            for (int i = 0; i < leaves.Length; i++)
            {
                PooledLeaf leaf = leaves[i];
                if (!leaf.active) continue;
                leaf.swayPhase += dt * leaf.swayFrequency * Mathf.PI * 2f;
                Vector3 p = leaf.transform.position;
                p.x = leaf.baseX + Mathf.Sin(leaf.swayPhase) * leaf.swayAmplitude;
                p.y -= leaf.fallSpeed * dt;
                if (p.y <= leafLandingY)
                {
                    WaterLeafRippleFx.Show(new Vector3(p.x, leafLandingY, 0f), 1f);
                    DeactivateLeaf(leaf);
                    continue;
                }
                leaf.transform.position = p;
                leaf.transform.Rotate(0f, 0f, leaf.rotationSpeed * dt, Space.World);
            }
        }

        private bool SpawnLeaf()
        {
            if (leafSprites.Length == 0 || leaves == null) return false;
            PooledLeaf leaf = null;
            for (int i = 0; i < leaves.Length; i++)
            {
                if (!leaves[i].active) { leaf = leaves[i]; break; }
            }
            if (leaf == null) return false;

            float x = Random.Range(leafSpawnMinX, leafSpawnMaxX);
            float y = Random.Range(leafSpawnMinY, leafSpawnMaxY);
            leaf.active = true;
            leaf.baseX = x;
            leaf.transform.position = new Vector3(x, y, 0f);
            leaf.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float scale = Random.Range(leafScaleMin, leafScaleMax);
            leaf.transform.localScale = new Vector3(scale, scale, 1f);
            leaf.fallSpeed = Random.Range(leafFallSpeedMin, leafFallSpeedMax);
            leaf.swayPhase = Random.Range(0f, Mathf.PI * 2f);
            leaf.swayFrequency = Random.Range(leafSwayMinFrequency, leafSwayMaxFrequency);
            leaf.swayAmplitude = Random.Range(0.12f, leafSwayAmplitude);
            leaf.rotationSpeed = Random.Range(-40f, 40f);
            leaf.renderer.sprite = leafSprites[Random.Range(0, leafSprites.Length)];
            leaf.renderer.color = new Color(1f, 1f, 1f, 1f);
            leaf.renderer.sortingOrder = fallingLeafSortingOrder;
            leaf.gameObject.SetActive(true);
            return true;
        }

        private void DeactivateLeaf(PooledLeaf leaf)
        {
            leaf.active = false;
            leaf.gameObject.SetActive(false);
        }
    }
}
