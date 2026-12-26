using System.Collections;
using UnityEngine;

namespace EcoQuest
{
    // The ending (part A). Order:
    //   1. the portal lights up, then charges: glow beats, sparkles spiral in, the screen shakes
    //   2. Tayin's shadow grows, flash, she spins out and leans toward the portal to wait;
    //      Ashi's shadow, flash, he tumbles out and bounces; they meet and cheer-jump together
    //   3. "World Saved!" drops in, fireworks start, confetti / ribbons / flowers / leaves fall
    //   4. after a while "World Saved!" makes way for "Thank You for Playing!"
    public class EndingDirector : MonoBehaviour
    {
        [Header("Portal and characters")]
        public Transform portalCenter;       // where they come out
        public SpriteRenderer tayin;
        public SpriteRenderer ashi;
        public Vector3 tayinLand = new Vector3(-2.1f, -2.4f, 0f);
        public Vector3 ashiLand = new Vector3(2.1f, -2.85f, 0f);
        public Sprite tayinFirst;             // how they look coming out (Tayin normal, Ashi eyes open)
        public Sprite ashiFirst;              // the pictures on tayin / ashi are the cheering ones they switch to
        public Sprite ashiFly;                // Ashi's leaping pose while he flies out of the portal
        public float ashiFlyHeight = 1.45f;   // height of the leaping picture (units)
        public float ashiFlyTilt = 0f;
        public Sprite[] ashiFlyFrames;        // running frames shown in turn while he flies (front view)
        public float ashiFlyFrameTime = 0.1f;        // 0 = stays level while leaping; 1 = nose follows the path
        public float tayinFirstRatio = 0.94f; // size of the first picture compared with the cheering one
        public float ashiFirstRatio = 1f;
        public float tayinJumpTime = 1.05f;
        public float tayinJumpHeight = 3.0f;  // how high above the portal Tayin's arc goes
        public float ashiJumpTime = 0.75f;
        public float ashiJumpHeight = 1.6f;   // Ashi tumbles out lower and faster
        public float buildUpTime = 1.4f;      // the portal charging up before anyone comes out

        [Header("Titles")]
        public Transform worldSaved;
        public Transform thankYou;
        public float titleDrop = 8f;
        public float showWorldSaved = 5f;    // seconds before "Thank You for Playing!" takes over

        [Header("Effects")]
        public FireworkShow fireworks;
        public Sprite homeButton;
        public CreditsRoll credits;          // part C: the team walks in after Thank You
        public float creditsAfter = 2.2f;     // seconds after Thank You appears
        public Vector3 thanksTopPlace = new Vector3(0f, 3.85f, 0f);
        public float thanksTopScale = 0.68f;
        public float sideX = 6.55f;           // where Tayin and Ashi move to, to make room
        public FallingStuff falling;
        public ConfettiPopper[] poppers;     // party poppers on the ground
        public float glowAmount = 0.12f;     // how much brighter the scene gets at the end (0 = none)
        public float darkTime = 0.8f;        // how long the portal stays dark at the start
        public float lightUpTime = 1.3f;     // how long the portal takes to light up
        public float portalLightSize = 7.5f; // width of the portal's glow (units)

        [Header("Sounds")]
        public AudioClip jumpSound;
        public AudioClip landSound;
        public float musicFadeIn = 2.5f;     // the music starts when Tayin comes out and rises over this time

        Sprite tayinCheer, ashiCheer;
        Vector3 tayinFirstScale, ashiFirstScale, ashiFlyScale, tayinFirstLand, ashiFirstLand;
        Vector3 tayinScale, ashiScale, savedPlace, savedScale, thanksPlace, thanksScale;
        AudioSource audioSource;
        MusicPlayer music;
        AudioClip portalOutSound;
        AudioClip stonesGlowSound;
        SpriteRenderer glow, dim, portalDark, portalLight;
        Vector3 lightBase;
        bool pulsing, charging;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            foreach (var m in FindObjectsOfType<MusicPlayer>())   // only this scene's music, not one left from the Map
                if (m.gameObject.scene == gameObject.scene) music = m;
            if (music != null) music.Hold();            // quiet while the portal is still dark
            portalOutSound = Resources.Load<AudioClip>("EndingPortalOut");
            stonesGlowSound = Resources.Load<AudioClip>("EndingStonesGlow");
            var newJump = Resources.Load<AudioClip>("EndingJump");
            if (newJump != null) jumpSound = newJump;   // replace the old jump clip in the ending
            tayinScale = tayin.transform.localScale;
            ashiScale = ashi.transform.localScale;
            tayinCheer = tayin.sprite; ashiCheer = ashi.sprite;
            if (tayinFirst == null) tayinFirst = tayinCheer;
            if (ashiFirst == null) ashiFirst = ashiCheer;
            tayinFirstScale = tayinScale * tayinFirstRatio;
            ashiFlyScale = ashiFly != null ? Vector3.one * (ashiFlyHeight / ashiFly.bounds.size.y) : Vector3.zero;
            ashiFirstScale = ashiScale * ashiFirstRatio;
            // keep the feet on the same ground line for both pictures
            tayinFirstLand = tayinLand + Vector3.up * (tayinFirst.bounds.extents.y * tayinFirstScale.y - tayinCheer.bounds.extents.y * tayinScale.y);
            ashiFirstLand = ashiLand + Vector3.up * (ashiFirst.bounds.extents.y * ashiFirstScale.y - ashiCheer.bounds.extents.y * ashiScale.y);
            savedPlace = worldSaved.position; savedScale = worldSaved.localScale;
            thanksPlace = thankYou.position; thanksScale = thankYou.localScale;
            tayin.gameObject.SetActive(false);
            ashi.gameObject.SetActive(false);
            worldSaved.gameObject.SetActive(false);
            thankYou.gameObject.SetActive(false);
            MakeGlow();
        }

        void Start()
        {
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(darkTime);          // the portal is dark and quiet
            if (stonesGlowSound != null) audioSource.PlayOneShot(stonesGlowSound, 0.08f);
            yield return StartCoroutine(LightUp());              // ...then it lights up
            // Reverse of Login's pull sound: its whoosh peaks as Tayin is thrown out of the hole.
            if (portalOutSound != null) Play(portalOutSound);
            yield return StartCoroutine(BuildUp());              // A + C: it charges up, sparkles circle in, the screen shakes

            // D + E: Tayin's shadow grows in the portal, a flash, then a big spinning jump out (not cheering yet)
            tayin.sprite = tayinFirst;
            yield return StartCoroutine(Shadow(tayin, tayinFirstScale, 0.75f));
            if (music != null) music.FadeIn(musicFadeIn);   // the happy music comes in slowly with her
            yield return StartCoroutine(JumpOut(tayin, tayinFirstScale, tayinFirstLand, tayinJumpTime, tayinJumpHeight, 1f, false));
            yield return new WaitForSeconds(0.6f);         // G: she waits for her friend

            // H: Ashi comes out differently: a quick shadow, then tumbles out and bounces (eyes open)
            ashi.sprite = ashiFly != null ? ashiFly : ashiFirst;
            yield return StartCoroutine(Shadow(ashi, ashiFly != null ? ashiFlyScale : ashiFirstScale, 0.4f));
            yield return StartCoroutine(JumpOut(ashi, ashiFirstScale, ashiFirstLand, ashiJumpTime, ashiJumpHeight, 0f, true, ashiFly, ashiFlyScale, ashiFirst));

            // I: they meet, crouch, and spring into cheering: arms up, happy closed eyes
            yield return new WaitForSeconds(0.35f);
            StartCoroutine(Cheer(tayin, tayinFirstScale, tayinFirstLand, tayinCheer, tayinScale, tayinLand));
            yield return StartCoroutine(Cheer(ashi, ashiFirstScale, ashiFirstLand, ashiCheer, ashiScale, ashiLand));
            tayinHops = StartCoroutine(HappyHops(tayin.transform, tayinScale, tayinLand));
            yield return new WaitForSeconds(0.15f);
            ashiHops = StartCoroutine(HappyHops(ashi.transform, ashiScale, ashiLand));
            yield return new WaitForSeconds(0.3f);

            if (fireworks != null) fireworks.Play();
            if (falling != null) falling.Play();
            yield return StartCoroutine(Drop(worldSaved, savedPlace, savedScale));
            StartCoroutine(FirePoppers());

            yield return new WaitForSeconds(showWorldSaved);
            yield return StartCoroutine(SwapTitles());

            if (credits != null)
            {
                yield return new WaitForSeconds(creditsAfter);
                if (fireworks != null) fireworks.interval *= 1.7f;              // calmer while names show
                StartCoroutine(MoveTitle(thankYou, thanksTopPlace, thanksScale * thanksTopScale, 0.8f));
                StartCoroutine(MoveAside(tayin, tayinScale, ref tayinLand, -sideX, true));
                yield return StartCoroutine(MoveAside(ashi, ashiScale, ref ashiLand, sideX, false));
                yield return StartCoroutine(credits.Play());
            }
        }

        Coroutine tayinHops, ashiHops;

        IEnumerator MoveTitle(Transform t, Vector3 to, Vector3 toScale, float time)
        {
            Vector3 from = t.position, fromScale = t.localScale;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, e / time);
                t.position = Vector3.Lerp(from, to, k);
                t.localScale = Vector3.Lerp(fromScale, toScale, k);
                yield return null;
            }
            t.position = to; t.localScale = toScale;
        }

        // stop cheering, hop over to the side, then cheer again there
        IEnumerator MoveAside(SpriteRenderer who, Vector3 size, ref Vector3 land, float x, bool isTayin)
        {
            Vector3 from = land, to = new Vector3(x, land.y, land.z);
            land = to;
            return MoveAsideRun(who, size, from, to, isTayin);
        }

        IEnumerator MoveAsideRun(SpriteRenderer who, Vector3 size, Vector3 from, Vector3 to, bool isTayin)
        {
            var hops = isTayin ? tayinHops : ashiHops;
            if (hops != null) StopCoroutine(hops);
            Transform t = who.transform;
            t.localScale = size; t.rotation = Quaternion.identity; t.position = from;
            float half = Half(who, size);
            yield return StartCoroutine(Bend(t, size, from, half, 0.1f, 0.12f));
            const float time = 0.6f, h = 1.1f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float k = e / time;
                t.position = Vector3.Lerp(from, to, k) + new Vector3(0f, 4f * h * k * (1f - k), 0f);
                yield return null;
            }
            t.position = to;
            yield return StartCoroutine(Bend(t, size, to, half, 0.14f, 0.15f));
            var again = StartCoroutine(HappyHops(t, size, to));
            if (isTayin) tayinHops = again; else ashiHops = again;
        }

        // ---------- the portal charges up ----------
        IEnumerator BuildUp()
        {
            charging = true;
            Vector3 c = portalCenter != null ? portalCenter.position : Vector3.zero;
            var cam = Camera.main;
            var dots = new SpriteRenderer[10];
            float[] start = new float[dots.Length];
            for (int i = 0; i < dots.Length; i++)
            {
                dots[i] = Layer("ChargeDot", SoftCircle(), c, Vector3.one * 0.28f, new Color(1f, 0.95f, 0.7f, 0f), 6);
                start[i] = i * Mathf.PI * 2f / dots.Length;
            }
            float lastX = 0f, angle = 0f, beat = 0f;
            for (float e = 0f; e < buildUpTime; e += Time.deltaTime)
            {
                float k = e / buildUpTime;
                // glow beats faster and bigger
                beat += Time.deltaTime * Mathf.Lerp(3f, 14f, k);
                float w = 0.5f + 0.5f * Mathf.Sin(beat);
                portalLight.transform.localScale = lightBase * (1f + (0.05f + 0.18f * k) * w);
                portalLight.color = new Color(1f, 1f, 0.75f, Mathf.Lerp(0.4f, 0.8f, k) + 0.1f * w);
                // sparkles circle round and spiral into the centre, faster and faster
                angle += Time.deltaTime * Mathf.Lerp(1.5f, 9f, k * k);
                float r = Mathf.Lerp(portalLightSize * 0.75f, 0.2f, k * k);
                for (int i = 0; i < dots.Length; i++)
                {
                    float a = start[i] + angle;
                    dots[i].transform.position = c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
                    dots[i].color = new Color(1f, 0.95f, 0.7f, Mathf.Min(1f, k * 4f));
                }
                // the screen shakes more and more
                if (cam != null)
                {
                    float amp = 0.07f * k;
                    float x = (Mathf.PerlinNoise(e * 25f, 0f) - 0.5f) * 2f * amp;
                    cam.transform.position += new Vector3(x - lastX, 0f, 0f);
                    cam.transform.rotation = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(0f, e * 25f) - 0.5f) * 1.2f * k);
                    lastX = x;
                }
                yield return null;
            }
            if (cam != null)
            {
                cam.transform.position -= new Vector3(lastX, 0f, 0f);
                cam.transform.rotation = Quaternion.identity;
            }
            foreach (var d in dots) Destroy(d.gameObject);
            charging = false;
        }

        // a dark shape of the character grows in the portal, like someone coming closer, then a flash
        IEnumerator Shadow(SpriteRenderer who, Vector3 size, float time)
        {
            Vector3 c = portalCenter != null ? portalCenter.position : Vector3.zero;
            var sh = Layer("Shadow", who.sprite, c, size * 0.05f, new Color(0.08f, 0.1f, 0.18f, 0f), 6);
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float k = e / time;
                sh.transform.localScale = size * Mathf.Lerp(0.05f, 0.4f, k * k);
                sh.color = new Color(0.08f, 0.1f, 0.18f, Mathf.Min(0.85f, k * 2f));
                yield return null;
            }
            Destroy(sh.gameObject);
            StartCoroutine(Flash(c, portalLightSize * 0.6f, 0.3f));
        }

        IEnumerator Flash(Vector3 at, float size, float time)
        {
            var f = Layer("Flash", SoftCircle(), at, Vector3.one * size * 0.5f, Color.white, 7);
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float k = e / time;
                f.transform.localScale = Vector3.one * size * Mathf.Lerp(0.5f, 1.3f, k);
                f.color = new Color(1f, 1f, 0.95f, 1f - k);
                yield return null;
            }
            Destroy(f.gameObject);
        }

        // little stars that burst out where someone lands
        void LandSparkles(Vector3 at)
        {
            Color[] cols = { new Color(1f, 0.9f, 0.4f), new Color(1f, 0.6f, 0.7f), new Color(0.6f, 0.9f, 1f), Color.white };
            for (int i = 0; i < 12; i++)
            {
                float ang = Mathf.Lerp(15f, 165f, i / 11f) * Mathf.Deg2Rad;
                var p = FlyingPiece.Spawn(SoftCircle(), at, Random.Range(0.12f, 0.22f), 7, transform);
                p.GetComponent<SpriteRenderer>().color = cols[i % cols.Length];
                p.velocity = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(2.2f, 3.6f);
                p.drag = 2f; p.gravity = 3f; p.life = Random.Range(0.5f, 0.8f); p.fadeFrom = 0.3f; p.twinkle = 0.5f;
            }
        }

        float Half(SpriteRenderer sr, Vector3 size)
        {
            return sr != null && sr.sprite != null ? sr.sprite.bounds.extents.y * size.y : 1f;
        }

        // crouch down, then pop up into the cheering picture with a little stretch
        IEnumerator Cheer(SpriteRenderer who, Vector3 firstSize, Vector3 firstGround, Sprite cheer, Vector3 size, Vector3 ground)
        {
            Transform t = who.transform;
            float half = Half(who, firstSize);
            for (float e = 0f; e < 0.22f; e += Time.deltaTime)                     // crouch and hold low
            {
                float s = 0.16f * Mathf.Sin(Mathf.Min(1f, e / 0.14f) * Mathf.PI * 0.5f);
                t.localScale = new Vector3(firstSize.x * (1f + s), firstSize.y * (1f - s), firstSize.z);
                t.position = firstGround - new Vector3(0f, half * s, 0f);
                yield return null;
            }
            who.sprite = cheer;                                                   // arms up / eyes close
            half = Half(who, size);
            for (float e = 0f; e < 0.25f; e += Time.deltaTime)                     // pop up, stretched, then settle
            {
                float k = e / 0.25f;
                float st = 0.12f * Mathf.Sin(k * Mathf.PI);
                t.localScale = new Vector3(size.x * (1f - st), size.y * (1f + st), size.z);
                t.position = ground + new Vector3(0f, half * st, 0f);
                yield return null;
            }
            t.localScale = size;
            t.position = ground;
        }

        // ---------- characters ----------
        // fly: an optional pose used in the air (it tilts with the path), then "after" is shown on landing
        IEnumerator JumpOut(SpriteRenderer who, Vector3 size, Vector3 land, float time, float height, float turns, bool bounce,
                            Sprite fly = null, Vector3 flySize = default, Sprite after = null)
        {
            Vector3 airSize = fly != null ? flySize : size;
            if (fly != null) who.sprite = fly;
            Vector3 last = portalCenter != null ? portalCenter.position : Vector3.zero;
            Transform t = who.transform;
            Vector3 from = portalCenter != null ? portalCenter.position : Vector3.zero;
            int order = who.sortingOrder;
            who.sortingOrder = 1;                       // starts inside the portal, behind the stones
            who.gameObject.SetActive(true);
            Play(jumpSound);
            float peak = Mathf.Max(from.y, land.y) + height;
            float dir = land.x < from.x ? 1f : -1f;     // spin the way it is flying
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float k = e / time;
                float x = Mathf.Lerp(from.x, land.x, k);
                float y = (1 - k) * (1 - k) * from.y + 2 * (1 - k) * k * (2 * peak - (from.y + land.y) / 2f) + k * k * land.y;
                t.position = new Vector3(x, y, 0f);
                t.localScale = airSize * Mathf.Lerp(0.4f, 1f, Mathf.Min(1f, k * 1.6f));   // grows as it comes out
                if (fly != null)                                                            // nose follows the path, like a running leap
                {
                    Vector3 v = t.position - last;
                    if (v.sqrMagnitude > 1e-6f)
                    {
                        float ang = Mathf.Atan2(v.y, Mathf.Abs(v.x)) * Mathf.Rad2Deg;
                        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(ang, -35f, 35f) * (v.x >= 0f ? 1f : -1f) * ashiFlyTilt);
                    }
                    if (who == ashi && ashiFlyFrames != null && ashiFlyFrames.Length > 0)
                    {
                        who.sprite = ashiFlyFrames[(int)(e / ashiFlyFrameTime) % ashiFlyFrames.Length];   // legs run in the air
                        who.flipX = false;
                    }
                    else who.flipX = v.x < 0f;
                    last = t.position;
                }
                else
                {
                    float spin = Mathf.SmoothStep(0f, 1f, k);                               // spins in the air, upright again to land
                    t.rotation = Quaternion.Euler(0f, 0f, dir * 360f * turns * spin);
                }
                if (k > 0.2f) who.sortingOrder = order;  // now in front
                yield return null;
            }
            t.position = land;
            t.rotation = Quaternion.identity;
            if (after != null) { who.sprite = after; who.flipX = false; }
            t.localScale = size;
            Play(landSound);
            LandSparkles(land - new Vector3(0f, Half(who, size) * 0.9f, 0f));
            float half = Half(who, size);
            yield return StartCoroutine(Bend(t, size, land, half, 0.18f, 0.18f));
            if (bounce)                                  // two little bounces, smaller each time
            {
                foreach (float h in new[] { 0.6f, 0.25f })
                {
                    float up = 0.22f + h * 0.25f;
                    for (float e = 0f; e < up; e += Time.deltaTime)
                    {
                        float k = e / up;
                        t.position = land + new Vector3(0f, 4f * h * k * (1f - k), 0f);
                        yield return null;
                    }
                    t.position = land;
                    yield return StartCoroutine(Bend(t, size, land, half, 0.1f, 0.1f));
                }
            }
        }

        // cheering jumps: crouch, spring up high with a little tilt, land with a squash, again and again
        IEnumerator HappyHops(Transform t, Vector3 size, Vector3 ground)
        {
            var sr = t.GetComponent<SpriteRenderer>();
            float half = sr != null && sr.sprite != null ? sr.sprite.bounds.extents.y * size.y : 1f;   // half height in the world
            float side = Random.value < 0.5f ? 1f : -1f;
            while (true)
            {
                yield return StartCoroutine(Bend(t, size, ground, half, 0.1f, 0.13f));          // crouch
                float h = Random.Range(0.75f, 1.05f), up = 0.6f;
                side = -side;
                for (float e = 0f; e < up; e += Time.deltaTime)
                {
                    float k = e / up;
                    float st = 0.09f * (1f - Mathf.Sin(k * Mathf.PI));                     // stretched at take-off and landing
                    t.localScale = new Vector3(size.x * (1f - st), size.y * (1f + st), size.z);
                    t.position = ground + new Vector3(0f, 4f * h * k * (1f - k) + half * st, 0f);
                    t.rotation = Quaternion.Euler(0f, 0f, side * 7f * Mathf.Sin(k * Mathf.PI));
                    yield return null;
                }
                t.position = ground;
                t.rotation = Quaternion.identity;
                yield return StartCoroutine(Bend(t, size, ground, half, 0.14f, 0.15f));         // land
                yield return new WaitForSeconds(Random.Range(0.45f, 0.8f));
            }
        }

        // squash down while the feet stay on the ground
        IEnumerator Bend(Transform t, Vector3 size, Vector3 ground, float half, float time, float amount)
        {
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float s = Mathf.Sin(e / time * Mathf.PI) * amount;
                t.localScale = new Vector3(size.x * (1f + s), size.y * (1f - s), size.z);
                t.position = ground - new Vector3(0f, half * s, 0f);
                yield return null;
            }
            t.localScale = size;
            t.position = ground;
        }

        IEnumerator Squash(Transform t, Vector3 size, float time)
        {
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float s = Mathf.Sin(e / time * Mathf.PI);
                t.localScale = new Vector3(size.x * (1f + 0.12f * s), size.y * (1f - 0.12f * s), size.z);
                yield return null;
            }
            t.localScale = size;
        }

        // ---------- titles ----------
        IEnumerator Drop(Transform word, Vector3 place, Vector3 size)
        {
            word.gameObject.SetActive(true);
            Vector3 start = place + Vector3.up * titleDrop;
            for (float e = 0f; e < 0.55f; e += Time.deltaTime)
            {
                float k = e / 0.55f;
                word.position = Vector3.Lerp(start, place, k * k);
                yield return null;
            }
            word.position = place;
            Play(landSound);
            yield return StartCoroutine(Squash(word, size, 0.22f));
        }

        IEnumerator SwapTitles()
        {
            var a = worldSaved.GetComponent<SpriteRenderer>();
            for (float e = 0f; e < 0.35f; e += Time.deltaTime)
            {
                float k = e / 0.35f;
                worldSaved.localScale = savedScale * (1f + 0.15f * k);
                if (a != null) a.color = new Color(1f, 1f, 1f, 1f - k);
                yield return null;
            }
            worldSaved.gameObject.SetActive(false);

            thankYou.gameObject.SetActive(true);
            thankYou.position = thanksPlace;
            for (float e = 0f; e < 0.45f; e += Time.deltaTime)
            {
                float k = e / 0.45f;
                float s = 1f + 2.7f * Mathf.Pow(k - 1f, 3) + 1.7f * Mathf.Pow(k - 1f, 2);   // small overshoot
                thankYou.localScale = thanksScale * s;
                yield return null;
            }
            thankYou.localScale = thanksScale;
            StartCoroutine(FirePoppers());
        }

        IEnumerator FirePoppers()
        {
            if (poppers == null) yield break;
            foreach (var p in poppers)
            {
                if (p != null) p.Fire();
                yield return new WaitForSeconds(0.18f);
            }
        }

        // ---------- portal: dark -> bright ----------
        static Sprite softCircle;

        static Sprite SoftCircle()
        {
            if (softCircle != null) return softCircle;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    px[y * n + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));   // soft edge
                }
            tex.SetPixels(px); tex.Apply();
            softCircle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);   // 1 unit wide
            return softCircle;
        }

        SpriteRenderer Layer(string name, Sprite sprite, Vector3 pos, Vector3 scale, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.color = color; sr.sortingOrder = order;
            return sr;
        }

        void MakeGlow()
        {
            var tex = new Texture2D(2, 2);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            var square = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
            Vector3 p = portalCenter != null ? portalCenter.position : Vector3.zero;
            // whole scene a bit dim at the start, the portal much darker; both fade when it lights up
            dim = Layer("Dim", square, new Vector3(0f, 1f, 0f), new Vector3(40f, 30f, 1f), new Color(0.05f, 0.08f, 0.12f, 0.35f), 4);
            portalDark = Layer("PortalDark", SoftCircle(), p, Vector3.one * portalLightSize * 1.1f, new Color(0.02f, 0.05f, 0.08f, 0.7f), 4);
            portalLight = Layer("PortalLight", SoftCircle(), p, Vector3.zero, new Color(1f, 1f, 0.75f, 0f), 5);
            lightBase = Vector3.one * portalLightSize;
            glow = Layer("Glow", square, new Vector3(0f, 1f, 0f), new Vector3(40f, 30f, 1f), new Color(1f, 1f, 0.9f, 0f), 1);
        }

        IEnumerator LightUp()
        {
            for (float e = 0f; e < lightUpTime; e += Time.deltaTime)
            {
                float k = e / lightUpTime;
                float swell = 1f - (1f - k) * (1f - k);                       // fast, then easing out
                portalLight.transform.localScale = lightBase * Mathf.Lerp(0.1f, 1.15f, swell);
                portalLight.color = new Color(1f, 1f, 0.75f, Mathf.Lerp(0f, 0.85f, swell));
                portalDark.color = new Color(0.02f, 0.05f, 0.08f, 0.7f * (1f - k));
                dim.color = new Color(0.05f, 0.08f, 0.12f, 0.35f * (1f - k));
                glow.color = new Color(1f, 1f, 0.9f, glowAmount * k);
                yield return null;
            }
            dim.gameObject.SetActive(false);
            portalDark.gameObject.SetActive(false);
            StartCoroutine(Pulse());
        }

        IEnumerator Pulse()
        {
            // settle from the bright flash into a soft, gently pulsing glow
            for (float e = 0f; e < 0.8f && !charging; e += Time.deltaTime)
            {
                float k = e / 0.8f;
                portalLight.color = new Color(1f, 1f, 0.75f, Mathf.Lerp(0.85f, 0.35f, k));
                portalLight.transform.localScale = lightBase * Mathf.Lerp(1.15f, 1f, k);
                yield return null;
            }
            for (float e = 0f; ; e += Time.deltaTime)
            {
                if (charging) { yield return null; continue; }
                float w = Mathf.Sin(e * 2.2f);
                portalLight.color = new Color(1f, 1f, 0.75f, 0.35f + 0.08f * w);
                portalLight.transform.localScale = lightBase * (1f + 0.04f * w);
                yield return null;
            }
        }

        void Play(AudioClip clip)
        {
            if (clip != null) audioSource.PlayOneShot(clip, 0.7f);
        }
    }
}
