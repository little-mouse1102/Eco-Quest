using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Loading screen: Tayin and Ashi walk on top of the Earth while it turns.
    // As loading goes on, the dirty Earth turns green, rubbish disappears, plants grow and the sky clears.
    // Use LoadingScreen.Load("SceneName") from any button to go through this screen.
    // Opened on its own (nothing to load), it plays a demo that repeats, so it can be checked in Play mode.
    public class LoadingScreen : MonoBehaviour
    {
        private static string nextScene;
        private static LoadingScreen cached;
        private static AsyncOperation pending;
        private GameObject presentation;
        private Coroutine tipsRoutine;
        private AudioSource footstepAudio, meadowAudio;
        private int lastTayinStep = -1;
        public static bool Busy => pending != null && !pending.isDone;

        // Enter the full loading page once after login. For later slow transitions,
        // reuse its camera, UI and artwork without starting a second scene load.
        public static void Load(string sceneName)
        {
            if (Busy) return;
            Time.timeScale = 1f;
            if (cached != null)
            {
                cached.StartCoroutine(cached.Transition(sceneName, true));
                return;
            }
            nextScene = sceneName;
            pending = SceneManager.LoadSceneAsync("Loading");
        }

        public static void Go(string sceneName)
        {
            if (Busy) return;
            Time.timeScale = 1f;
            if (cached == null)
            {
                // first transition after starting a scene directly in the editor: enter the Loading scene first
                nextScene = sceneName;
                pending = SceneManager.LoadSceneAsync("Loading");
                return;
            }
            // every page switch shows the full loading page (Earth turns clean and bar reaches 100%)
            cached.StartCoroutine(cached.Transition(sceneName, true));
        }

        // Save? -> Yes: go through the Saving page (saving word artwork), then into sceneName.
        // The Saving page's own LoadingScreen cleans itself up after the transition, so later
        // No / Loading transitions still get the normal Loading page.
        public static void GoSaving(string sceneName)
        {
            if (Busy) return;
            Time.timeScale = 1f;
            nextScene = sceneName;
            pending = SceneManager.LoadSceneAsync("Saving");
        }

        [Header("World")]
        public Transform earth;               // turns; rubbish and plants are its children
        public SpriteRenderer earthClean;     // fades in over the dirty one
        public SpriteRenderer earthDirty;     // fades away near the end, so no dirty edge peeks out
        public SpriteRenderer sky;            // clear blue sky (underneath)
        public SpriteRenderer skyDirty;       // grey cloudy sky on top, fades away
        public float spinSpeed = 7f;          // degrees per second (top of the Earth moves left)
        public Color skyDirtyTint = new Color(0.74f, 0.72f, 0.70f);   // only used if there is no grey sky picture
        public Color skyClean = Color.white;
        public Transform[] trash;             // shrink away as loading goes on
        public Transform[] plants;            // pop up as loading goes on

        [Header("Characters")]
        public SpriteRenderer tayin;
        public Sprite[] tayinFrames;
        public float tayinFps = 20f;
        public SpriteRenderer ashi;
        public Sprite[] ashiFrames;
        public float ashiFps = 6f;

        [Header("UI")]
        public RectTransform barFill;
        public float barWidth = 740f;
        public Text percentText;
        public Text loadingText;
        public RectTransform[] dots;          // the three bubbles after "Loading"; they hop one after another
        public Text tipText;
        [TextArea] public string[] tips;
        public float tipTime = 3.5f;

        [Header("Timing")]
        public float minTime = 2.5f;            // the bar takes at least this long, so the animation can be seen
        public float demoTime = 3f;           // demo mode: one full load

        [Header("Audio")]
        public AudioClip grassStep, alternateGrassStep, meadow;

        [Header("Left-to-right change")]
        public float edgeSoft = 0.5f;         // width of the soft edge (smaller = sharper line, less mixing of the two Earths)
        public float wipeWave = 0.35f;        // how wavy the edge is
        public float dirtyShrink = 0.995f;    // dirty Earth size, so its rim never peeks out from the green one

        float shown;                          // progress shown on screen, 0..1
        Vector3[] trashScale, plantScale;
        Vector3 ashiBase;
        Vector2[] dotBase;
        Quaternion earthStart;
        int tip;
        Material cleanMat, dirtyMat, skyMat;            // wipe materials (null if the shader is missing: then it just fades)
        float wipeFrom, wipeTo;               // x where the line starts (off screen left) and ends (off screen right)

        void Awake()
        {
            if (earth != null) earthStart = earth.rotation;
            trashScale = Keep(trash);
            plantScale = Keep(plants);
            if (ashi != null) ashiBase = ashi.transform.localPosition;
            dotBase = new Vector2[dots != null ? dots.Length : 0];
            for (int i = 0; i < dotBase.Length; i++) if (dots[i] != null) dotBase[i] = dots[i].anchoredPosition;
            SetupWipe();
            Apply(0f);

            // Loading / Saving play only the classical music: no walking footsteps, and never the
            // old meadow ambience if a scene still carries the previous references.
            grassStep = null;
            alternateGrassStep = null;
            var classical = Resources.Load<AudioClip>("LoadingClassical");
            if (classical != null) meadow = classical;

            if (grassStep != null)
            {
                footstepAudio = gameObject.AddComponent<AudioSource>();
                footstepAudio.playOnAwake = false;
                footstepAudio.spatialBlend = 0f;
            }

            if (meadow != null)
            {
                meadowAudio = gameObject.AddComponent<AudioSource>();
                meadowAudio.clip = meadow;
                meadowAudio.playOnAwake = false;
                meadowAudio.spatialBlend = 0f;
                meadowAudio.loop = true;
                meadowAudio.volume = 0f;
            }
        }

        void SetupWipe()
        {
            var shader = Shader.Find("EcoQuest/Wipe");
            if (shader == null) return;
            var cam = Camera.main;
            float half = cam != null ? cam.orthographicSize * cam.aspect : 10f;
            float extra = edgeSoft + wipeWave + 0.5f;
            wipeFrom = -half - extra;
            wipeTo = half + extra;
            if (earthClean != null) { cleanMat = new Material(shader); earthClean.material = cleanMat; cleanMat.SetFloat("_Side", 1f); }
            // the dirty Earth is made a tiny bit smaller, so its dark rim always stays hidden inside the green Earth
            if (earthDirty != null) earthDirty.transform.localScale *= dirtyShrink;
            if (earthDirty != null) { dirtyMat = new Material(shader); earthDirty.material = dirtyMat; dirtyMat.SetFloat("_Side", -1f); }
            if (skyDirty != null) { skyMat = new Material(shader); skyDirty.material = skyMat; skyMat.SetFloat("_Side", -1f); }
        }

        static Vector3[] Keep(Transform[] list)
        {
            var s = new Vector3[list != null ? list.Length : 0];
            for (int i = 0; i < s.Length; i++) if (list[i] != null) s[i] = list[i].localScale;
            return s;
        }

        IEnumerator Start()
        {
            if (string.IsNullOrEmpty(nextScene))
            {
                StartCoroutine(Tips());
                while (true)                   // demo: fill, wait, start again
                {
                    shown = 0f;
                    if (meadowAudio != null) meadowAudio.Play();
                    if (earth != null) earth.rotation = earthStart;   // same view every time the demo starts
                    while (shown < 1f)
                    {
                        shown = Mathf.MoveTowards(shown, 1f, Time.deltaTime / demoTime);
                        yield return null;
                    }
                    yield return new WaitForSeconds(1.5f);
                }
            }

            string pageSceneName = gameObject.scene.name;
            cached = this;
            presentation = new GameObject("Loading presentation");
            foreach (var root in gameObject.scene.GetRootGameObjects())
                if (root != gameObject && root != presentation)
                    root.transform.SetParent(presentation.transform, true);
            presentation.transform.SetParent(transform, true);
            DontDestroyOnLoad(gameObject);
            string target = nextScene;
            nextScene = null;
            yield return Transition(target, true);
            if (pageSceneName == "Saving")
            {
                // the Saving artwork must not become the cached Loading artwork for later No transitions
                cached = null;
                // The Saving page destroys itself right after the transition. Stop listening for
                // sceneUnloaded first: otherwise the queued HidePage callback can run after this
                // object/presentation has already been destroyed (MissingReferenceException).
                SceneManager.sceneUnloaded -= HidePage;
                // Keep this camera/page alive until the target scene is actually active. Destroying
                // it right when allowSceneActivation was set leaves a frame with no camera, which
                // makes Unity's Game view show "Display 1 No cameras rendering".
                while (SceneManager.GetActiveScene().name != target) yield return null;
                yield return null;
                if (meadowAudio != null) meadowAudio.Stop();
                if (presentation != null) presentation.SetActive(false);
                Destroy(gameObject);
            }
        }

        private IEnumerator Transition(string targetScene, bool full)
        {
            float start = Time.realtimeSinceStartup;
            StopOtherSceneAudio();
            // Start the Loading music as soon as the transition begins, at its normal volume.
            // This avoids waiting for the old scene to be hidden / the progress bar to animate,
            // and avoids a noticeable slow fade-in on first entry or slower machines.
            if (meadowAudio != null)
            {
                meadowAudio.time = 0f;
                meadowAudio.volume = 0.40f;
                meadowAudio.Play();
            }
            // Capture every loaded scene before the target starts loading; the Victory page is
            // additive, so hiding only the active scene would leave it visible on the Loading page.
            Scene[] oldScenes = SceneManager.GetAllScenes();
            var op = pending = SceneManager.LoadSceneAsync(targetScene);
            op.allowSceneActivation = false;
            if (!full)
            {
                while (op.progress < .9f && Time.realtimeSinceStartup - start < .35f)
                    yield return null;
            }
            if (full || op.progress < .9f)
            {
                // Hide all previously loaded scenes, including additive ones such as Victory.
                foreach (var oldScene in oldScenes)
                {
                    if (!oldScene.isLoaded || oldScene == gameObject.scene || oldScene.name == "DontDestroyOnLoad") continue;
                    foreach (var root in oldScene.GetRootGameObjects())
                        root.SetActive(false);
                }
                Time.timeScale = 1f;
                shown = 0f;
                lastTayinStep = -1;
                presentation.SetActive(true);
                if (earth != null) earth.rotation = earthStart;
                tipsRoutine = StartCoroutine(Tips());
                while (shown < 1f)
                {
                    float target = Mathf.Clamp01(op.progress / .9f);
                    shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / (full ? minTime : .55f));
                    yield return null;
                }
                if (full) yield return new WaitForSecondsRealtime(.4f);
                StopCoroutine(tipsRoutine);
                // Hide the old camera before the destination looks for its MainCamera.
                SceneManager.sceneUnloaded += HidePage;
            }
            Time.timeScale = 1f;
            op.allowSceneActivation = true;
        }

        private void StopOtherSceneAudio()
        {
            // Loading is a clean page: anything still sounding from the previous scene is stopped.
            // The LoadingScreen's own music source lives in DontDestroyOnLoad and is kept.
            foreach (var audio in FindObjectsOfType<AudioSource>(true))
            {
                if (audio == null) continue;
                if (audio.gameObject.scene != gameObject.scene) audio.Stop();
            }
        }

        private void HidePage(Scene scene)
        {
            SceneManager.sceneUnloaded -= HidePage;
            if (footstepAudio != null) footstepAudio.Stop();
            if (meadowAudio != null) meadowAudio.Stop();
            if (presentation != null) presentation.SetActive(false);
        }

        void Update()
        {
            if (presentation != null && !presentation.activeSelf) return;
            // Ease the ambience into the loading page and let it trail off as the bar fills.
            if (meadowAudio != null)
            {
                float targetVolume = 0.40f * Mathf.Clamp01((1f - shown) / 0.13f);
                meadowAudio.volume = Mathf.MoveTowards(meadowAudio.volume, targetVolume, 0.9f * Time.unscaledDeltaTime);
            }
            if (earth != null) earth.Rotate(0f, 0f, spinSpeed * Time.deltaTime);

            float t = Time.time;
            if (tayin != null && tayinFrames != null && tayinFrames.Length > 0)
            {
                int frame = (int)(t * tayinFps);
                tayin.sprite = tayinFrames[frame % tayinFrames.Length];
                // Each half of the walk cycle starts with a shoe landing.
                int step = frame / Mathf.Max(1, tayinFrames.Length / 2);
                if (grassStep != null && lastTayinStep >= 0 && step != lastTayinStep)
                {
                    AudioClip clip = step % 2 == 1 && alternateGrassStep != null ? alternateGrassStep : grassStep;
                    footstepAudio.PlayOneShot(clip, 0.29f);
                }
                lastTayinStep = step;
            }
            if (ashi != null && ashiFrames != null && ashiFrames.Length > 0)
            {
                int f = (int)(t * ashiFps) % ashiFrames.Length;
                ashi.sprite = ashiFrames[f];
                float inStep = (t * ashiFps) % 1f;                              // 0..1 inside this picture
                float lift = f % 2 == 1 ? Mathf.Sin(inStep * Mathf.PI) : 0f;  // up a little while the legs pass
                ashi.transform.localPosition = ashiBase + Vector3.up * lift * 0.07f;
            }
            if (loadingText != null)
                loadingText.text = "Loading" + new string('.', 1 + (int)(t * 2.5f) % 3);
            for (int i = 0; i < dotBase.Length; i++)
                if (dots[i] != null)
                    dots[i].anchoredPosition = dotBase[i] + Vector2.up * Mathf.Max(0f, Mathf.Sin(t * 5f - i * 0.9f)) * 14f;

            Apply(shown);
        }

        void Apply(float p)
        {
            // the Earth / sky finish turning clean exactly when the progress bar reaches 100%
            float green = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 1f, p));
            if (cleanMat != null)
            {
                // the green Earth and the blue sky spread from left to right
                var cam = Camera.main;                       // read every frame: the Game view size can change
                if (cam != null)
                {
                    float half = cam.orthographicSize * cam.aspect + edgeSoft + wipeWave * 2f + 1f;
                    wipeFrom = cam.transform.position.x - half;
                    wipeTo = cam.transform.position.x + half;
                }
                float soft = Mathf.Max(edgeSoft, 0.05f);     // one soft edge for sky and Earth together
                float x = green >= 1f ? 10000f : Mathf.Lerp(wipeFrom, wipeTo, green);   // fully done: nothing left half-see-through
                earthClean.color = Color.white;
                cleanMat.SetFloat("_WipeX", x); cleanMat.SetFloat("_Soft", soft); cleanMat.SetFloat("_Wave", wipeWave);
                if (skyMat != null)
                {
                    skyDirty.color = Color.white;
                    skyMat.SetFloat("_WipeX", x); skyMat.SetFloat("_Soft", soft); skyMat.SetFloat("_Wave", wipeWave);   // same line as the Earth
                }
                if (dirtyMat != null)
                {
                    // the dirty Earth is cut away just behind the green edge, only where the green is already solid,
                    // so no dirty edge shows behind the green and nothing is see-through
                    earthDirty.color = green < 1f ? Color.white : new Color(1f, 1f, 1f, 0f);
                    dirtyMat.SetFloat("_WipeX", x - soft * 0.5f); dirtyMat.SetFloat("_Soft", 0.05f); dirtyMat.SetFloat("_Wave", wipeWave);   // gone exactly where the green is solid
                }
            }
            else
            {
                if (earthClean != null) earthClean.color = new Color(1f, 1f, 1f, green);
                if (earthDirty != null) earthDirty.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.6f, p)));
                if (skyDirty != null) skyDirty.color = new Color(1f, 1f, 1f, 1f - green);
                else if (sky != null) sky.color = Color.Lerp(this.skyDirtyTint, skyClean, green);
            }

            for (int i = 0; trash != null && i < trash.Length; i++)
            {
                if (trash[i] == null) continue;
                float at = 0.08f + 0.6f * i / Mathf.Max(1, trash.Length - 1);   // each one goes at its own moment
                float k = Mathf.Clamp01((p - at) / 0.08f);
                float pop = 1f + 0.25f * Mathf.Sin(Mathf.Min(k * 2f, 1f) * Mathf.PI);   // a little puff, then gone
                trash[i].localScale = trashScale[i] * pop * (1f - k);
            }
            for (int i = 0; plants != null && i < plants.Length; i++)
            {
                if (plants[i] == null) continue;
                float at = 0.15f + 0.75f * i / Mathf.Max(1, plants.Length - 1);
                float k = Mathf.Clamp01((p - at) / 0.1f);
                plants[i].localScale = plantScale[i] * BackOut(k);
            }

            if (barFill != null) barFill.sizeDelta = new Vector2(barWidth * p, barFill.sizeDelta.y);
            if (percentText != null) percentText.text = Mathf.RoundToInt(p * 100f) + "%";
        }

        static float BackOut(float k)          // grows a bit past full size, then settles
        {
            if (k <= 0f) return 0f;
            const float s = 1.7f;
            k -= 1f;
            return k * k * ((s + 1f) * k + s) + 1f;
        }

        IEnumerator Tips()
        {
            if (tipText == null || tips == null || tips.Length == 0) yield break;
            tip = Random.Range(0, tips.Length);
            while (true)
            {
                tipText.text = tips[tip];
                yield return Fade(0f, 1f);
                yield return new WaitForSeconds(tipTime);
                yield return Fade(1f, 0f);
                tip = (tip + 1) % tips.Length;
            }
        }

        IEnumerator Fade(float from, float to)
        {
            for (float e = 0f; e < 0.35f; e += Time.deltaTime)
            {
                var c = tipText.color;
                c.a = Mathf.Lerp(from, to, e / 0.35f);
                tipText.color = c;
                yield return null;
            }
            var d = tipText.color; d.a = to; tipText.color = d;
        }
    }
}
