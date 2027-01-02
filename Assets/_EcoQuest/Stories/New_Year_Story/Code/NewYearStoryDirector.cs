using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace EcoQuest
{
    // The New Year story (scene "New_Year_Story"). It opens from the notice board on Home and plays every time.
    // The five designers have a small party on a rooftop on the last evening of the year. After midnight Xiao Jiayi's phone
    // buzzes: Eco Quest has a new ranking challenge. She asks the others to try it together, and they all want to play.
    //
    // This story is a film without sound: Stories/New_Year_Story/Resources/New_Year_Story/New_Year_Film.mp4
    // To change the story, replace that file with a new film of the same name, and write its new length into FilmLength.
    // The black start, the black end and the Skip button come from TownStory, the same as in the other stories.
    public class NewYearStoryDirector : TownStory
    {
        public const string SceneName = "New_Year_Story";
        const string LevelScene = "level_new";
        const float FilmLength = 72f;                 // in seconds

        // Follow the actual video end even if the device needed time to prepare it.
        float finishAt = FilmLength + 12f, lastTime;
        protected override float End => broken ? 1f : finishAt;
        [SerializeField] AudioClip rooftopMusic, countdownTick;
        AudioSource score, ticks;

        // the sound effects: every one is a clip of its own, see the file New_Year_Sounds
        class Voice { public AudioSource source; public float volume, left; }
        readonly List<Voice> voices = new List<Voice>();
        NewYearSounds effects;
        float heard = -1f;                   // the second of the film up to which the sounds have played
        bool audioStarted, exiting;
        float fade = 1f;

        // TownStory begins the same short fade on Skip and on a normal ending.
        protected override void MarkSeen(PlayerProfile p) { exiting = true; }

        AudioSource Track(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = clip;
            return source;
        }

        // The music follows the film, not the loading of the scene. So do the sound effects.
        void UpdateSound()
        {
            if (exiting || broken) fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime / .32f);
            score.volume = .20f * GameSettings.Music * fade;
            foreach (var voice in voices)
            {
                if (!voice.source.isPlaying) continue;
                voice.left -= Time.unscaledDeltaTime;
                if (voice.left <= 0f) voice.source.Stop();
                else voice.source.volume = voice.volume * fade * Mathf.Clamp01(voice.left / .05f);      // a soft end, no click
            }
            if (exiting || broken || film.frame < 0 || !film.isPlaying) return;

            float seconds = (float)film.time;
            Sync(score, seconds, !audioStarted);
            audioStarted = true;
            if (effects == null || seconds <= heard) return;
            foreach (var sound in effects.sounds)
                if (sound.clip != null && sound.time > heard && sound.time <= seconds && seconds - sound.time < .5f) Play(sound);
            heard = seconds;
        }

        void Play(NewYearSounds.Sound sound)
        {
            var voice = voices.Find(v => !v.source.isPlaying);
            if (voice == null)
            {
                voice = new Voice { source = Track(null) };
                voices.Add(voice);
            }
            float skip = Mathf.Clamp(sound.skip, 0f, sound.clip.length - .01f), pitch = Mathf.Max(.1f, sound.pitch);
            voice.volume = sound.volume;
            voice.left = sound.length > 0f ? sound.length : (sound.clip.length - skip) / pitch + 1f;
            voice.source.clip = sound.clip;
            voice.source.pitch = pitch;
            voice.source.panStereo = sound.side;
            voice.source.volume = sound.volume * fade;
            voice.source.time = skip;
            voice.source.Play();
        }

        static void Sync(AudioSource source, float seconds, bool start)
        {
            if (!source.clip || seconds < 0f || seconds >= source.clip.length) return;
            // Leave normal frame jitter alone. Recover after a video stall or a seek.
            if (start || Mathf.Abs(source.time - seconds) > .12f)
                source.timeSamples = Mathf.Min((int)(seconds * source.clip.frequency), source.clip.samples - 1);
            if (start) source.Play();
        }

        protected override void LoadPictures() { }
        protected override void NewWords(Font font) { }

        VideoPlayer film;
        bool playing, broken;

        protected override void Prepare()
        {
            // Keep the New Year story pinned to its current music even if the
            // scene still has an older serialized AudioClip reference.
            var freshMusic = Resources.Load<AudioClip>("HolidayNewYear");
            if (freshMusic != null) rooftopMusic = freshMusic;
            score = Track(rooftopMusic);
            ticks = Track(null);
            effects = Resources.Load<NewYearSounds>("New_Year_Story/New_Year_Sounds");
            if (effects == null) Debug.LogWarning("The sounds of the New Year film are missing.");
            else foreach (var sound in effects.sounds) if (sound.clip != null) sound.clip.LoadAudioData();      // ready before the film starts
            film = gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.isLooping = false;
            film.skipOnDrop = true;                      // a slow computer leaves out pictures, so the film is not late
            film.audioOutputMode = VideoAudioOutputMode.None;
            film.renderMode = VideoRenderMode.CameraFarPlane;           // behind everything, so the black cover lies on top of it
            film.targetCamera = Camera.main;
            film.aspectRatio = VideoAspectRatio.FitOutside;             // always fills the window
            film.errorReceived += (player, message) => { broken = true; Debug.LogWarning("The New Year film does not play: " + message); };
            film.loopPointReached += _ => finishAt = lastTime + .1f;
            film.clip = Resources.Load<VideoClip>("New_Year_Story/New_Year_Film");
            if (film.clip == null) { broken = true; Debug.LogWarning("The New Year film is missing."); }
            else film.Prepare();
        }

        protected override void Draw(float t)
        {
            lastTime = t;
            LookAt(PageW / 2f, PageH / 2f, 1f);
            if (playing) { UpdateSound(); return; }
            if (exiting || broken || t < 0f || !film.isPrepared) return;
            playing = true;
            finishAt = t + FilmLength + 1f;
            film.Play();
        }

        protected override void OpenNext()
        {
            score.Stop();
            foreach (var voice in voices) voice.source.Stop();
            film.Stop();
            StartCoroutine(Countdown());
        }

        Material stars;

        IEnumerator Countdown()
        {
            var root = new GameObject("New Year countdown", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var scale = root.GetComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1920, 1080);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var sky = new GameObject("Midnight", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            sky.transform.SetParent(root.transform, false);
            sky.rectTransform.anchorMin = Vector2.zero;
            sky.rectTransform.anchorMax = Vector2.one;
            sky.rectTransform.sizeDelta = Vector2.zero;
            stars = NewYearFinale.Sky(sky);

            // Load behind the countdown. No movement, tide or challenge time starts early.
            var load = SceneManager.LoadSceneAsync(LevelScene);
            load.allowSceneActivation = false;
            var ring = new RectTransform[60];
            for (int i = 0; i < ring.Length; ++i)
            {
                var tick = new GameObject("Tick", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var tr = ring[i] = tick.rectTransform;
                tr.SetParent(root.transform, false);
                tr.localRotation = Quaternion.Euler(0, 0, -6f*i);
                tr.anchoredPosition = tr.localRotation * Vector3.up * 224f;
                tr.sizeDelta = i%5 == 0 ? new Vector2(10,38) : new Vector2(5,17);
                tick.color = i%5 == 0 ? new Color32(255,210,104,255) : new Color32(162,209,255,235);
            }
            var number = new GameObject("Seconds", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            number.transform.SetParent(root.transform, false);
            number.rectTransform.sizeDelta = new Vector2(600,600);
            number.font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            number.fontSize = 320;
            number.alignment = TextAnchor.MiddleCenter;
            number.color = new Color32(255,235,158,255);
            var shadow = number.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(191,113,26,255);
            shadow.effectDistance = new Vector2(0,-9);

            while (load.progress < .9f) yield return null;
            for (int n = 3; n > 0; --n)
            {
                number.text = n.ToString();
                if (countdownTick)
                {
                    ticks.volume = .62f;
                    ticks.pitch = n == 3 ? 1f : n == 2 ? 1.12246f : 1.33484f;
                    ticks.PlayOneShot(countdownTick);
                }
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime)
                {
                    stars.SetFloat("_Aspect", Screen.width / (float)Screen.height);
                    number.rectTransform.localScale = Vector3.one * (1f + .21f * Mathf.Exp(-9f*t));
                    int left = Mathf.CeilToInt(20*(n-t));
                    for (int i = 0; i < ring.Length; ++i)
                        if (ring[i].gameObject.activeSelf != (i < left)) ring[i].gameObject.SetActive(i < left);
                    yield return null;
                }
            }
            load.allowSceneActivation = true;
        }

        void OnDestroy()
        {
            if (stars) Destroy(stars);
        }
    }
}
