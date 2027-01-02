using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // Fireworks: a small spark shoots up, then bursts into pieces that fly out, slow down, droop and fade.
    public class FireworkShow : MonoBehaviour
    {
        public Sprite[] sparks;              // the coloured streaks and dots
        public Sprite flash;                 // the whole burst picture, used as the bright pop
        public Sprite[] bursts;              // not empty = each burst opens a firework of small lights (Bloom)
        public Vector2 burstSize = new Vector2(3.4f, 4.6f);   // width of an opened firework (world units)
        public Vector2 xRange = new Vector2(-7f, 7f);
        public Vector2 yRange = new Vector2(2.6f, 6.2f);
        public float interval = 0.9f;        // seconds between fireworks (a bit random)
        public int piecesPerBurst = 26;
        public float launchFrom = -6.5f;     // where the rocket starts (below the screen)
        public int order = 2;
        public bool useNightColors;          // soft, light colours for the dark ending sky
        public AudioClip popSound;
        public float popVolume = 0.35f;
        public bool playing;

        AudioSource audioSource;
        AudioClip launchSound, popHitSound;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            launchSound = Resources.Load<AudioClip>("FireworkLaunch");
            popHitSound = Resources.Load<AudioClip>("FireworkPop");
        }

        public void Play()
        {
            if (playing) return;
            playing = true;
            StartCoroutine(Loop());
        }

        public void Stop() { playing = false; }

        IEnumerator Loop()
        {
            while (playing)
            {
                StartCoroutine(Launch());
                yield return new WaitForSeconds(UnityEngine.Random.Range(interval * 0.6f, interval * 1.4f));
            }
        }

        static Sprite dot;                   // a soft round glow, made once in code

        static Sprite Dot()
        {
            if (dot != null) return dot;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
                }
            tex.Apply();
            dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return dot;
        }

        static readonly Color rocketColor = new Color(1f, 0.93f, 0.75f);
        static readonly Color trailColor = new Color(1f, 0.8f, 0.45f);

        // the rocket goes straight up from below the screen, slowing down near the top, with a sparkling tail
        IEnumerator Launch()
        {
            Vector3 target = new Vector3(UnityEngine.Random.Range(xRange.x, xRange.y), UnityEngine.Random.Range(yRange.x, yRange.y), 0f);
            Vector3 start = new Vector3(target.x, launchFrom, 0f);
            if (launchSound != null) audioSource.PlayOneShot(launchSound, 0.25f);
            float t = 0f, time = UnityEngine.Random.Range(0.85f, 1.15f), trail = 0f, wob = UnityEngine.Random.Range(0f, 6f);
            var rocket = FlyingPiece.Spawn(Dot(), start, 0.26f, order, transform);
            rocket.enabled = false;                                        // moved by this script, not by itself
            var rsr = rocket.GetComponent<SpriteRenderer>();
            rsr.color = rocketColor;
            while (t < time)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / time);
                float e = 1f - (1f - k) * (1f - k);                        // fast at first, slows near the top
                Vector3 p = Vector3.Lerp(start, target, e);
                p.x += Mathf.Sin(wob + t * 18f) * 0.025f;                  // a tiny shake, like a real rocket
                rocket.transform.position = p;
                trail += Time.deltaTime;
                if (trail > 0.018f)                                        // sparks left behind that fall and fade
                {
                    trail = 0f;
                    var d = FlyingPiece.Spawn(Dot(), p + new Vector3(UnityEngine.Random.Range(-0.03f, 0.03f), -0.05f, 0f), UnityEngine.Random.Range(0.09f, 0.15f), order, transform);
                    d.GetComponent<SpriteRenderer>().color = trailColor;
                    d.velocity = new Vector2(UnityEngine.Random.Range(-0.15f, 0.15f), UnityEngine.Random.Range(-0.9f, -0.4f));
                    d.gravity = 0.6f;
                    d.life = UnityEngine.Random.Range(0.35f, 0.6f);
                    d.fadeFrom = 0f;
                    d.twinkle = 0.5f;
                }
                yield return null;
            }
            Destroy(rocket.gameObject);
            StartCoroutine(Pop(target));
            Burst(target);
        }

        // a quick bright flash at the moment it bursts
        IEnumerator Pop(Vector3 at)
        {
            var go = new GameObject("Pop");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Dot();
            sr.sortingOrder = order;
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                float k = t / 0.22f;
                go.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.8f, k);
                sr.color = new Color(1f, 0.97f, 0.88f, 1f - k);
                yield return null;
            }
            Destroy(go);
        }

        void Burst(Vector3 at)
        {
            if (bursts != null && bursts.Length > 0) StartCoroutine(Bloom(at));
            else if (flash != null) StartCoroutine(Flash(at));
            int n = piecesPerBurst > 0 ? piecesPerBurst + UnityEngine.Random.Range(-4, 5) : 0;
            float speedScale = UnityEngine.Random.Range(0.85f, 1.2f);
            for (int i = 0; i < n && sparks.Length > 0; i++)
            {
                float ang = (i / (float)n) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.15f, 0.15f);
                float speed = UnityEngine.Random.Range(4.0f, 6.5f) * speedScale;
                var p = FlyingPiece.Spawn(sparks[UnityEngine.Random.Range(0, sparks.Length)], at, UnityEngine.Random.Range(0.32f, 0.55f), order, transform);
                p.velocity = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed;
                p.drag = 2.6f;
                p.gravity = 1.6f;
                p.spin = UnityEngine.Random.Range(-90f, 90f);
                p.life = UnityEngine.Random.Range(1.3f, 2.0f);
                p.fadeFrom = 0.45f;
                p.twinkle = 0.6f;
            }
            // Real firework burst; the old magic pop is only a fallback when the real clip is missing.
            if (popHitSound != null) audioSource.PlayOneShot(popHitSound, popVolume);
            else if (popSound != null) audioSource.PlayOneShot(popSound, popVolume);
        }

        // a firework of small lights opens, falls a little and goes out. The look is in FireworkLook, drawn 100 times bigger
        IEnumerator Bloom(Vector3 at)
        {
            int color = nextColor++;
            var go = new GameObject("Bloom", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * .01f;
            if (lightMaterial == null)
            {
                lightMaterial = new Material(Shader.Find("Sprites/Default"));
                lightMaterial.mainTexture = FireworkLook.Light;
            }
            var view = go.GetComponent<MeshRenderer>();
            view.sharedMaterial = lightMaterial;
            view.sortingOrder = order;
            var mesh = new Mesh();
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;

            float radius = UnityEngine.Random.Range(burstSize.x, burstSize.y) * 50f;
            var dots = new List<SparkSheet.Dot>();
            for (float t = 0f; t < FireworkLook.Life; t += Time.deltaTime)
            {
                dots.Clear();
                Color outside = useNightColors ? FireworkLook.NightOutside(color) : FireworkLook.Outside(color);
                Color inside = useNightColors ? FireworkLook.NightInside(color) : FireworkLook.Inside(color);
                FireworkLook.Burst(dots, Vector2.zero, radius, t, outside, inside, true);
                Fill(mesh, dots);
                yield return null;
            }
            Destroy(mesh);
            Destroy(go);
        }

        static Material lightMaterial;
        int nextColor;
        readonly List<Vector3> corners = new List<Vector3>();
        readonly List<Vector2> places = new List<Vector2>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> triangles = new List<int>();

        void Fill(Mesh mesh, List<SparkSheet.Dot> dots)
        {
            corners.Clear();
            places.Clear();
            colors.Clear();
            triangles.Clear();
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < dots.Count; i++)
            {
                var d = dots[i];
                Color c = linear ? d.color.linear : d.color;
                int v = corners.Count;
                corners.Add(new Vector3(d.at.x - d.radius, d.at.y - d.radius));
                corners.Add(new Vector3(d.at.x - d.radius, d.at.y + d.radius));
                corners.Add(new Vector3(d.at.x + d.radius, d.at.y + d.radius));
                corners.Add(new Vector3(d.at.x + d.radius, d.at.y - d.radius));
                places.Add(new Vector2(0f, 0f));
                places.Add(new Vector2(0f, 1f));
                places.Add(new Vector2(1f, 1f));
                places.Add(new Vector2(1f, 0f));
                for (int k = 0; k < 4; k++) colors.Add(c);
                triangles.Add(v);
                triangles.Add(v + 1);
                triangles.Add(v + 2);
                triangles.Add(v);
                triangles.Add(v + 2);
                triangles.Add(v + 3);
            }
            mesh.Clear();
            mesh.SetVertices(corners);
            mesh.SetUVs(0, places);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        IEnumerator Flash(Vector3 at)
        {
            var go = new GameObject("Flash");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = flash;
            sr.sortingOrder = order;
            float big = Mathf.Max(flash.bounds.size.x, flash.bounds.size.y);
            float size = UnityEngine.Random.Range(2.2f, 3.0f) / big;
            go.transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                float k = t / 0.6f;
                go.transform.localScale = Vector3.one * size * Mathf.Lerp(0.2f, 1f, 1f - (1f - k) * (1f - k) * (1f - k));
                sr.color = new Color(1f, 1f, 1f, k < 0.25f ? 1f : 1f - (k - 0.25f) / 0.75f);
                yield return null;
            }
            Destroy(go);
        }
    }
}
