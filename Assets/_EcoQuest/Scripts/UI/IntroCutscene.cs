using System.Collections;
using UnityEngine;

public class IntroCutscene : MonoBehaviour
{
    public Transform tayin;          // the girl
    public Animator tayinAnimator;   // her Animator (switched off during the intro, the script swaps pictures itself)
    public Transform portalCenter;   // the invisible point on the heart
    public float walkSpeed = 3f;     // how fast she walks
    public float suckTime = 0.6f;    // how long the "sucked in" part takes (smaller = faster)
    public EcoQuest.TitleReveal titleReveal;   // the title that falls in after she disappears

    [Header("Pictures")]
    public Sprite[] walkFrames;      // 12-frame walk cycle (legs and arm swing forward and back)
    public Sprite standSprite;       // legs straight
    public Sprite backSprite;        // seen from behind, looking at the portal
    public Sprite surprisedSprite;   // seen from behind, with "!"
    public float frameTime = 0.06f;  // how long each walking frame shows (0.06 = about 16 frames per second)

    [Header("Portal before she is pulled in (same timing as the ending, light reversed)")]
    public float portalLightSize = 7.5f;    // width of the portal's glow (same as the ending)
    public float holdTime = 0.8f;           // lit and quiet (same as the ending's darkTime hold)
    public float darkenTime = 1.3f;         // bright -> dark (same as the ending's lightUpTime, reversed)
    public float buildUpTime = 1.4f;        // sparkles swirl + screen shake (same as the ending's buildUpTime)
    public float restoreTime = 0.9f;        // fade the darkness away, back to the normal scene
    public float reactionDelay = 0.9f;      // seconds after the portal starts until she is surprised
    public float suckAfterSwirl = 0.4f;     // seconds after the swirl starts until she is pulled in

    [Header("Audio")]
    [SerializeField] private AudioClip walkSound, surpriseSound, portalPullSound, rockImpactSound;

    private SpriteRenderer sr;
    static Sprite softCircleSprite, squareSprite;

    // The opening plays only when the game is opened. Coming back to Login later (Log out)
    // shows the finished title at once, so changing accounts is quick.
    static bool gameStarted;
    bool skipIntro;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void NewGame() { gameStarted = false; }

    // runs once, just after the first page of the game has loaded
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstPageLoaded() { gameStarted = true; }

    void Awake()
    {
        skipIntro = gameStarted;      // still false while the first page is loading
    }

    IEnumerator Start()
    {
        if (skipIntro)
        {
            tayin.gameObject.SetActive(false);
            if (titleReveal != null) titleReveal.ShowAtOnce();
            yield break;
        }

        sr = tayin.GetComponent<SpriteRenderer>();
        AudioSource introAudio = null;
        if (surpriseSound != null || portalPullSound != null)
        {
            introAudio = gameObject.AddComponent<AudioSource>();
            introAudio.playOnAwake = false;
            introAudio.spatialBlend = 0f;
        }

        AudioSource walkAudio = null;
        if (walkSound != null)
        {
            walkAudio = gameObject.AddComponent<AudioSource>();
            walkAudio.playOnAwake = false;
            walkAudio.spatialBlend = 0f;
            walkAudio.clip = walkSound;
            walkAudio.loop = false;
            walkAudio.volume = .36f;
            walkAudio.Play();
        }

        bool usePictures = walkFrames != null && walkFrames.Length > 0 && standSprite != null;
        if (usePictures && tayinAnimator != null) tayinAnimator.enabled = false;

        // 1. Walk to the spot under the heart, playing the walk cycle frame by frame
        if (!usePictures)
        {
            tayinAnimator.SetBool("IsGrounded", true);
            tayinAnimator.SetFloat("Speed", 1f);
        }
        Vector3 stop = new Vector3(portalCenter.position.x, tayin.position.y, 0f);
        float baseY = tayin.position.y;
        float walked = 0f;
        while (Mathf.Abs(tayin.position.x - stop.x) > 0.05f)
        {
            float x = Mathf.MoveTowards(tayin.position.x, stop.x, walkSpeed * Time.deltaTime);
            walked += Time.deltaTime;
            if (usePictures)
            {
                int frame = Mathf.FloorToInt(walked / frameTime) % walkFrames.Length;
                sr.sprite = walkFrames[frame];   // the frames already include the up-and-down body movement
            }
            tayin.position = new Vector3(x, baseY, 0f);
            yield return null;
        }
        tayin.position = new Vector3(stop.x, baseY, 0f);
        if (usePictures) sr.sprite = standSprite;
        else tayinAnimator.SetFloat("Speed", 0f);
        if (walkAudio != null)
        {
            // The grass clip is longer than the intro walk; fade it quickly when she stops.
            float walkVolume = walkAudio.volume;
            for (float t = 0f; t < .18f; t += Time.deltaTime)
            {
                walkAudio.volume = Mathf.Lerp(walkVolume, 0f, t / .18f);
                yield return null;
            }
            walkAudio.Stop();
        }
        yield return new WaitForSeconds(0.2f);

        // 2. Turn around to face the portal
        if (backSprite != null)
        {
            SetSprite(backSprite);
            yield return new WaitForSeconds(0.6f);
        }

        // the portal starts to glow; she is surprised right away and stays surprised while
        // the light changes, then is pulled in as soon as the swirl begins
        Coroutine portal = StartCoroutine(PortalDimming());
        // The portal sound has a 2.5 s low-drone lead-in, then the reverse-whoosh suction hit.
        // Start it with the portal effect so the audio builds into the exact moment she is pulled in.
        if (portalPullSound != null) introAudio.PlayOneShot(portalPullSound, 0.75f);
        AudioClip impacts = Resources.Load<AudioClip>("MeteorImpact");
        if (impacts == null) impacts = rockImpactSound;
        if (impacts != null && introAudio != null) StartCoroutine(MeteorImpact(introAudio, impacts));
        float swirlAt = holdTime + darkenTime;   // seconds from the portal start until the swirl begins
        float seqStart = Time.time;
        yield return new WaitForSeconds(reactionDelay);

        // 3. Surprised: "!" and a small jump (the pose is held until the swirl starts)
        if (surprisedSprite != null)
        {
            SetSprite(surprisedSprite);
            if (surpriseSound != null) introAudio.PlayOneShot(surpriseSound, 0.40f);
            Vector3 p = tayin.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
            {
                tayin.position = p + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.3f;
                yield return null;
            }
            tayin.position = p;
        }

        // stay surprised a little longer; turn back just before the swirl starts so that she is pulled in
        // at exactly the moment the light dots begin to swirl
        float waitBeforeTurn = seqStart + swirlAt + suckAfterSwirl - 0.1f - Time.time;
        if (waitBeforeTurn > 0f) yield return new WaitForSeconds(waitBeforeTurn);
        if (backSprite != null) SetSprite(backSprite);
        yield return new WaitForSeconds(0.1f);

        // 4. Sucked in: fly to the heart, spin, shrink and fade out
        Vector3 from = tayin.position;
        Vector3 startScale = tayin.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / suckTime)
        {
            float e = t * t;   // slow at first, then faster
            tayin.position = Vector3.Lerp(from, portalCenter.position, e);
            tayin.localScale = Vector3.Lerp(startScale, Vector3.zero, e);
            tayin.Rotate(0f, 0f, 720f * Time.deltaTime);
            sr.color = new Color(1f, 1f, 1f, 1f - e);
            yield return null;
        }
        tayin.gameObject.SetActive(false);

        // let the portal finish going dark and returning to normal before the title drops in
        yield return portal;

        // 5. Show the title: words fall in, then the characters and flowers appear
        if (titleReveal != null) titleReveal.Play();
    }

    // One heavy meteor impact at 1.5 s, with small stones landing after it; the black-hole hit
    // follows at 2.5 s.
    IEnumerator MeteorImpact(AudioSource source, AudioClip clip)
    {
        yield return new WaitForSeconds(1.50f);
        if (source != null && clip != null) source.PlayOneShot(clip, 0.92f);
    }

    // ---------- portal: bright -> dark (shaking) -> normal ----------
    IEnumerator PortalDimming()
    {
        Vector3 c = portalCenter != null ? portalCenter.position : Vector3.zero;
        Camera cam = Camera.main;
        float size = portalLightSize;
        Vector3 lightBase = Vector3.one * size;
        if (sr != null) sr.sortingOrder = Mathf.Max(sr.sortingOrder, 7);   // keep her in front of the effect

        var dim = Layer("PortalDim", Square(), new Vector3(0f, 1f, 0f), new Vector3(40f, 30f, 1f),
                        new Color(0.05f, 0.08f, 0.12f, 0f), 4);
        var dark = Layer("PortalDark", SoftCircle(), c, Vector3.one * size * 1.1f,
                         new Color(0.02f, 0.05f, 0.08f, 0f), 4);
        var light = Layer("PortalLight", SoftCircle(), c, lightBase, new Color(1f, 1f, 0.75f, 0f), 5);

        // 0. lit and quiet: same hold as the ending's darkTime, but bright
        for (float e = 0f; e < holdTime; e += Time.deltaTime)
        {
            float w = Mathf.Sin(e * 2.2f);
            light.color = new Color(1f, 1f, 0.75f, 0.35f + 0.08f * w);
            light.transform.localScale = lightBase * (1f + 0.04f * w);
            yield return null;
        }

        // 1. bright -> dark: the ending's LightUp reversed, same 1.3 s length
        for (float e = 0f; e < darkenTime; e += Time.deltaTime)
        {
            float k = e / darkenTime;
            float shrink = k * k;
            light.transform.localScale = lightBase * Mathf.Lerp(1f, 0.1f, shrink);
            light.color = new Color(1f, 1f, 0.75f, Mathf.Lerp(0.35f, 0f, shrink));
            dark.color = new Color(0.02f, 0.05f, 0.08f, 0.7f * shrink);
            dim.color = new Color(0.05f, 0.08f, 0.12f, 0.35f * shrink);
            yield return null;
        }
        light.transform.localScale = lightBase * 0.1f;
        light.color = new Color(1f, 1f, 0.75f, 0f);
        dark.color = new Color(0.02f, 0.05f, 0.08f, 0.7f);
        dim.color = new Color(0.05f, 0.08f, 0.12f, 0.35f);

        // 2. charge-up: the same sparkles and camera shake as the ending's BuildUp (same 1.4 s);
        //    here the darkness beats instead of the light
        var dots = new SpriteRenderer[10];
        float[] start = new float[dots.Length];
        for (int i = 0; i < dots.Length; i++)
        {
            dots[i] = Layer("ChargeDot", SoftCircle(), c, Vector3.one * 0.28f, new Color(1f, 0.95f, 0.7f, 0f), 6);
            start[i] = i * Mathf.PI * 2f / dots.Length;
        }
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        Quaternion camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
        float angle = 0f, beat = 0f;
        for (float e = 0f; e < buildUpTime; e += Time.deltaTime)
        {
            float k = e / buildUpTime;
            beat += Time.deltaTime * Mathf.Lerp(3f, 14f, k);
            float w = 0.5f + 0.5f * Mathf.Sin(beat);
            dark.color = new Color(0.02f, 0.05f, 0.08f, Mathf.Clamp01(0.7f + (0.10f * w - 0.05f) * k));

            angle += Time.deltaTime * Mathf.Lerp(1.5f, 9f, k * k);
            float r = Mathf.Lerp(size * 0.75f, 0.2f, k * k);
            for (int i = 0; i < dots.Length; i++)
            {
                float a = start[i] + angle;
                dots[i].transform.position = c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
                dots[i].color = new Color(1f, 0.95f, 0.7f, Mathf.Min(1f, k * 4f));
            }

            if (cam != null)
            {
                float amp = 0.07f * k;
                float x = (Mathf.PerlinNoise(e * 25f, 0f) - 0.5f) * 2f * amp;
                cam.transform.position = camPos + new Vector3(x, 0f, 0f);
                cam.transform.rotation = camRot * Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(0f, e * 25f) - 0.5f) * 1.2f * k);
            }
            yield return null;
        }
        if (cam != null) { cam.transform.position = camPos; cam.transform.rotation = camRot; }
        foreach (var d in dots) if (d != null) Destroy(d.gameObject);
        dark.color = new Color(0.02f, 0.05f, 0.08f, 0.7f);

        // 3. the darkness fades away: back to the normal scene
        for (float e = 0f; e < restoreTime; e += Time.deltaTime)
        {
            float k = e / restoreTime;
            float s = k * k * (3f - 2f * k);
            dark.color = new Color(0.02f, 0.05f, 0.08f, 0.7f * (1f - s));
            dim.color = new Color(0.05f, 0.08f, 0.12f, 0.35f * (1f - s));
            yield return null;
        }
        Destroy(dim.gameObject);
        Destroy(dark.gameObject);
        Destroy(light.gameObject);
    }

    static Sprite SoftCircle()
    {
        if (softCircleSprite != null) return softCircleSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                px[y * n + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            }
        tex.SetPixels(px); tex.Apply();
        softCircleSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return softCircleSprite;
    }

    static Sprite Square()
    {
        if (squareSprite != null) return squareSprite;
        var tex = new Texture2D(2, 2);
        tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
        tex.Apply();
        squareSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        return squareSprite;
    }

    SpriteRenderer Layer(string name, Sprite sprite, Vector3 pos, Vector3 scale, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(null, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite; r.color = color; r.sortingOrder = order;
        return r;
    }

    // Change the picture but keep her feet on the same spot (pictures have different sizes)
    void SetSprite(Sprite s)
    {
        float feet = sr.bounds.min.y;
        float centreX = sr.bounds.center.x;
        sr.sprite = s;
        tayin.position += new Vector3(centreX - sr.bounds.center.x, feet - sr.bounds.min.y, 0f);
    }
}
