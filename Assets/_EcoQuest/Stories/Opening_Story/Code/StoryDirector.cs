using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // The first story scene (scene "Opening_Story"). It plays once for each new account, after the first Enter:
    //   1. Tayin opens her eyes          2. she sits up, dizzy, and sees the dead meadow
    //   3. she uses her power            4. the power is gone and everything falls down
    //   5. she hears a noise             6. Ashi is already cleaning; Tayin helps him
    //   7. black: her thoughts, and then Home opens
    //
    // How it works: "clock" is the time in seconds. Every frame, DrawStory(clock) places all the pictures for that
    // moment, from back to front. All positions are pixels of the background picture (x to the right, y down),
    // and (x, y) of a character is the place of its feet. To change something, find its second in DrawStory.
    public class StoryDirector : MonoBehaviour
    {
        public const string SceneName = "Opening_Story";
        const float End = 36.2f;
        const float WindStart = 1f, WindEnd = 3f;
        const float MusicStart = 3f, MusicEnd = 30f;
        const float EndingMusicStart = 30f, EndingMusicEnd = End;   // 1 s quiet lead-in before the black thoughts at 31 s
        const float EndingMusicOffset = 40f;   // start in the climax lead-in
        const float DizzyStart = 4.75f, DizzyEnd = 6.25f;
        const float MagicStart = 11.6f, MagicEnd = 14.4f;
        const float DropStart = 14.4f;
        const float ItemFallStart = 14f, ItemFallStep = .035f;
        const float RustleStart = 17.9f, RustleEnd = 21.1f;   // keep it through the black gap; stop when Ashi appears
        const float RustleFadeIn = 1.5f, RustleFadeOut = 0.4f;
        const float JunkDropEnd = 15.52f, CardboardDropEnd = 15.00f, CanDropEnd = 15.16f;
        const float JunkDropOffset = 0.70f, CardboardDropOffset = 1.81f, CanDropOffset = 4.74f;
        const float SparkStart = 16.7f, SparkEnd = 17.95f;
        const float TayinFootstepsStart = 19f, TayinFootstepsEnd = 20.5f;
        const float AshiFootstepsStart = 21.2f, AshiFootstepsEnd = 25f;
        const float LateFootstepsStart = 27f, LateFootstepsEnd = 28f;
        const float TayinFootstepsOffset = 0.25f, AshiFootstepsOffset = 0.25f, LateFootstepsOffset = 0.25f;
        const float BarkStart = 26f, BarkEnd = 27.5f;
        const float BinDropStart = 25.7f, BinDropEnd = 26f;
        const float BinDropOffset = 0.09f;
        const float WindFadeIn = 0.15f, WindFadeOut = 0.3f;
        const float MusicFadeIn = 0.4f, MusicFadeOut = 1.5f;
        const float EndingMusicFadeIn = 1f, EndingMusicFadeOut = 1f;
        const float DizzyFadeIn = 0.05f, DizzyFadeOut = 0.2f;
        const float MagicFadeIn = 0.15f, MagicFadeOut = 0.4f;
        const float SparkFadeIn = 0.02f, SparkFadeOut = 0.08f;
        const float DropFadeIn = 0.01f, DropFadeOut = 0.06f;
        const float FootstepsFadeIn = 0.03f, FootstepsFadeOut = 0.12f;
        const float BarkFadeIn = 0.01f, BarkFadeOut = 0.12f;
        const float BinDropFadeIn = 0.005f, BinDropFadeOut = 0.08f;
        const float MusicDuckVolume = 0.35f;
        const float MusicDuckIn = 0.15f, MusicDuckOut = 0.25f;

        // where Tayin is in the meadow, and her height
        const float TX = 1620f, TY = 1035f, TH = 330f;

        class Item
        {
            public string pic; public float x, y, h, rise;      // rise: how high her power lifts it
            public Item(string pic, float x, float y, float h, float rise) { this.pic = "Trash_" + pic; this.x = x; this.y = y; this.h = h; this.rise = rise; }
        }

        static readonly Item[] Items =
        {
            new Item("greybagf", 1010f, 985f, 150f, 190f), new Item("news", 1235f, 1150f, 92f, 250f),
            new Item("can1f", 1430f, 1162f, 47f, 170f), new Item("bottleB", 1790f, 1168f, 50f, 200f),
            new Item("boxf", 1905f, 972f, 128f, 215f), new Item("bottle1f", 1290f, 972f, 52f, 260f),
            new Item("blackbagf", 2230f, 968f, 150f, 230f), new Item("canB", 2075f, 1160f, 47f, 190f),
            new Item("tire", 1120f, 1190f, 112f, 180f), new Item("bottleC", 1480f, 960f, 40f, 270f)
        };

        // ---------- when does the story play? ----------

        // only for a new account that has not seen the story and has not played yet
        public static bool ShouldPlay()
        {
            if (string.IsNullOrEmpty(AccountManager.CurrentUser)) return false;
            var p = PlayerProfile.Current;
            if (p.seenStory || p.seenHomeTutorial || p.profileSaved || p.levelsCleared > 0) return false;
            return Application.CanStreamedLevelBeLoaded(SceneName);
        }

        // ---------- set up ----------

        readonly Dictionary<string, Sprite> pictures = new Dictionary<string, Sprite>();
        readonly List<SpriteRenderer> pool = new List<SpriteRenderer>();
        int used;                       // pictures drawn in this frame
        Camera cam;
        AudioClip windClip, musicClip, dizzyClip, magicClip, sparkClip;
        AudioClip endingMusicClip;
        AudioClip smallJunkClip, cardboardClip, canClip;
        AudioClip heavyDropClip, glassDropClip;
        AudioClip rustleClip;
        AudioClip footstepsClip;
        AudioClip barkClip;
        [SerializeField, Range(0f, 1f)] private float windVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float musicVolume = .5f;
        [SerializeField, Range(0f, 1f)] private float endingMusicVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float dizzyVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float magicVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float sparkVolume = .8f;
        [SerializeField, Range(0f, 1f)] private float smallJunkVolume = .35f;
        [SerializeField, Range(0f, 1f)] private float cardboardVolume = .85f;
        [SerializeField, Range(0f, 1f)] private float canVolume = .22f;
        [SerializeField, Range(0f, 1f)] private float heavyDropVolume = .65f;
        [SerializeField, Range(0f, 1f)] private float glassDropVolume = .55f;
        [SerializeField, Range(0f, 1f)] private float rustleVolume = .30f;
        [SerializeField, Range(0f, 1f)] private float footstepsVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float barkVolume = .7f;
        [SerializeField, Range(0f, 1f)] private float binDropVolume = .25f;
        AudioSource windSource, musicSource, dizzySource, magicSource, sparkSource;
        AudioSource endingMusicSource;
        AudioSource smallJunkSource, cardboardSource, canSource;
        AudioSource dropFxSource;
        AudioSource tayinFootstepsSource, ashiFootstepsSource, lateFootstepsSource;
        AudioSource barkSource;
        AudioSource binDropSource;
        AudioSource rustleSource;
        struct DropCue { public float time; public AudioClip clip; public float volume; }
        readonly List<DropCue> dropCues = new List<DropCue>();
        int nextDropCue;
        float clock;
        int frames;
        bool finished;
        float cx, cy, zoom, halfW, halfH;          // the camera, in background pixels
        CanvasGroup captionGroup, skipGroup;
        Text captionText, thoughtA, thoughtB;

        void Awake()
        {
            Time.timeScale = 1f;
            GameSettings.Apply();
            var library = Resources.Load<StoryAudioLibrary>("StoryAudioLibrary");
            windClip = FindClip(library, "short wind sound");
            musicClip = FindClip(library, "i_want_to_go_home");
            endingMusicClip = FindClip(library, "leberch-heartwarming-story-519358");
            dizzyClip = FindClip(library, "413390__flood-mix__dizzy");
            magicClip = FindClip(library, "519415__iridiuss__magical-focus-energy");
            sparkClip = FindClip(library, "880770__qvantor__cartoon-wink-sparkle");
            smallJunkClip = FindClip(library, "174631__altfuture__small-junk-dropped");
            cardboardClip = FindClip(library, "215474__thewavlab__cardboardboxes_02");
            canClip = FindClip(library, "875198__cb9382__empty-metal-can-falling-on-mic");
            heavyDropClip = FindClip(library, "mixkit-wood-hard-hit-2182");
            glassDropClip = FindClip(library, "mixkit-glass-break-with-hammer-thud-759");
            rustleClip = FindClip(library, "freesound_community-empty_trash_bag_rustling-34486");
            footstepsClip = FindClip(library, "800337__foleymakers__foley-footsteps-grass-foley-makers");
            barkClip = FindClip(library, "dog_barking_mono");
            PrepareClip(windClip);
            PrepareClip(musicClip);
            PrepareClip(endingMusicClip);
            PrepareClip(dizzyClip);
            PrepareClip(magicClip);
            PrepareClip(sparkClip);
            PrepareClip(smallJunkClip);
            PrepareClip(cardboardClip);
            PrepareClip(canClip);
            PrepareClip(heavyDropClip);
            PrepareClip(glassDropClip);
            PrepareClip(rustleClip);
            PrepareClip(footstepsClip);
            PrepareClip(barkClip);
#if UNITY_EDITOR
            Debug.Log("Story audio: master=" + AudioListener.volume.ToString("0.00")
                + ", clips=" + ClipState(windClip) + "/" + ClipState(musicClip) + "/"
                + ClipState(dizzyClip) + "/" + ClipState(magicClip) + "/" + ClipState(sparkClip)
                + "/" + ClipState(smallJunkClip) + "/" + ClipState(cardboardClip) + "/" + ClipState(canClip)
                + "/" + ClipState(heavyDropClip) + "/" + ClipState(glassDropClip)
                + "/" + ClipState(footstepsClip) + "/" + ClipState(barkClip) + "/" + ClipState(endingMusicClip));
#endif
            foreach (var folder in new[] { "Shared_Story", "Opening_Story" })
                foreach (var s in Resources.LoadAll<Sprite>(folder)) pictures[s.name] = s;
            PortalStones.AddPictures(pictures, "Story_");
            cam = Camera.main;
            if (cam == null) cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var bars = new GameObject("Black bars").AddComponent<Camera>();      // clears the part of the window outside the story
            bars.depth = cam.depth - 1f;
            bars.cullingMask = 0;
            bars.clearFlags = CameraClearFlags.SolidColor;
            bars.backgroundColor = Color.black;
            windSource = gameObject.AddComponent<AudioSource>();
            windSource.playOnAwake = false;
            windSource.clip = windClip;
            windSource.spatialBlend = 0f;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.clip = musicClip;
            musicSource.spatialBlend = 0f;
            endingMusicSource = gameObject.AddComponent<AudioSource>();
            endingMusicSource.playOnAwake = false;
            endingMusicSource.clip = endingMusicClip;
            endingMusicSource.spatialBlend = 0f;
            dizzySource = gameObject.AddComponent<AudioSource>();
            dizzySource.playOnAwake = false;
            dizzySource.clip = dizzyClip;
            dizzySource.spatialBlend = 0f;
            magicSource = gameObject.AddComponent<AudioSource>();
            magicSource.playOnAwake = false;
            magicSource.clip = magicClip;
            magicSource.spatialBlend = 0f;
            sparkSource = gameObject.AddComponent<AudioSource>();
            sparkSource.playOnAwake = false;
            sparkSource.clip = sparkClip;
            sparkSource.spatialBlend = 0f;
            smallJunkSource = gameObject.AddComponent<AudioSource>();
            smallJunkSource.playOnAwake = false;
            smallJunkSource.clip = smallJunkClip;
            smallJunkSource.spatialBlend = 0f;
            cardboardSource = gameObject.AddComponent<AudioSource>();
            cardboardSource.playOnAwake = false;
            cardboardSource.clip = cardboardClip;
            cardboardSource.spatialBlend = 0f;
            canSource = gameObject.AddComponent<AudioSource>();
            canSource.playOnAwake = false;
            canSource.clip = canClip;
            canSource.spatialBlend = 0f;
            dropFxSource = gameObject.AddComponent<AudioSource>();
            dropFxSource.playOnAwake = false;
            dropFxSource.spatialBlend = 0f;
            BuildDropCues();
            tayinFootstepsSource = gameObject.AddComponent<AudioSource>();
            tayinFootstepsSource.playOnAwake = false;
            tayinFootstepsSource.clip = footstepsClip;
            tayinFootstepsSource.spatialBlend = 0f;
            ashiFootstepsSource = gameObject.AddComponent<AudioSource>();
            ashiFootstepsSource.playOnAwake = false;
            ashiFootstepsSource.clip = footstepsClip;
            ashiFootstepsSource.spatialBlend = 0f;
            lateFootstepsSource = gameObject.AddComponent<AudioSource>();
            lateFootstepsSource.playOnAwake = false;
            lateFootstepsSource.clip = footstepsClip;
            lateFootstepsSource.spatialBlend = 0f;
            barkSource = gameObject.AddComponent<AudioSource>();
            barkSource.playOnAwake = false;
            barkSource.clip = barkClip;
            barkSource.spatialBlend = 0f;
            binDropSource = gameObject.AddComponent<AudioSource>();
            binDropSource.playOnAwake = false;
            binDropSource.clip = canClip;
            binDropSource.spatialBlend = 0f;
            rustleSource = gameObject.AddComponent<AudioSource>();
            rustleSource.playOnAwake = false;
            rustleSource.clip = rustleClip;
            rustleSource.loop = true;
            rustleSource.spatialBlend = 0f;
            BuildWords();
            DrawStory(0f);
        }

        void Update()
        {
            if (finished)
            {
                FadeOutSource(windSource);
                FadeOutSource(musicSource);
                FadeOutSource(endingMusicSource);
                FadeOutSource(dizzySource);
                FadeOutSource(magicSource);
                FadeOutSource(sparkSource);
                FadeOutSource(smallJunkSource);
                FadeOutSource(cardboardSource);
                FadeOutSource(canSource);
                FadeOutSource(tayinFootstepsSource);
                FadeOutSource(ashiFootstepsSource);
                FadeOutSource(lateFootstepsSource);
                FadeOutSource(barkSource);
                FadeOutSource(binDropSource);
                FadeOutSource(rustleSource);
                if (dropFxSource != null) dropFxSource.Stop();
                return;
            }
            frames++;
            if (frames < 3) return;                              // let the scene finish loading first
            clock += Mathf.Min(Time.deltaTime, 0.1f);
            if (clock >= End) { Finish(); return; }
            UpdateStoryAudio();
            DrawStory(clock);
        }

        void SyncClip(AudioSource source, AudioClip clip, float start, float end, float volume, float fadeIn, float fadeOut, float clipOffset = 0f)
        {
            if (source == null) return;
            if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
            {
                if (clip.loadState != AudioDataLoadState.Loading) clip.LoadAudioData();
                if (source.isPlaying) source.Stop();
                return;
            }
            if (clip == null || clock < start || clock >= end)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            float target = clock - start;
            if (target < 0f || target >= clip.length - clipOffset)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            source.volume = volume * Mathf.Clamp01(target / fadeIn) * Mathf.Clamp01((end - clock) / fadeOut);
            float sourceTime = clipOffset + target;
            if (!source.isPlaying)
            {
                source.time = sourceTime;
                source.Play();
            }
            else if (Mathf.Abs(source.time - sourceTime) > 0.15f)
            {
                source.time = sourceTime;
            }
        }

        static AudioClip FindClip(StoryAudioLibrary library, string name)
        {
            if (library != null && library.clips != null)
            {
                foreach (var clip in library.clips)
                    if (clip != null && clip.name == name) return clip;
            }
            // Fallback for the moment before the editor has created the generated library.
#if UNITY_EDITOR
            foreach (var folder in StoryAudioLibrary.SourceFolders)
            {
                foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
                {
                    var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                        return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }
#endif
            Debug.LogWarning("Story audio clip missing: " + name);
            return null;
        }

        static void PrepareClip(AudioClip clip)
        {
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded || clip.loadState == AudioDataLoadState.Failed)
                clip.LoadAudioData();
        }

        static string ClipState(AudioClip clip)
        {
            return clip == null ? "missing" : clip.loadState.ToString();
        }

        // Heavy objects use the wood hit when their individual picture reaches the ground.
        // Glass bottles use the glass-break clip at their own hit time; the existing generic
        // small-junk / cardboard / can beds remain underneath.
        void BuildDropCues()
        {
            dropCues.Clear();
            nextDropCue = 0;
            for (int i = 0; i < Items.Length; i++)
            {
                var it = Items[i];
                AudioClip clip = null;
                float volume = 0f;
                if (it.pic == "Trash_boxf" || it.pic.EndsWith("tire"))
                {
                    clip = heavyDropClip; volume = heavyDropVolume;
                }
                else if (it.pic.Contains("bottle"))
                {
                    clip = glassDropClip; volume = glassDropVolume;
                }
                if (clip == null) continue;

                float fall = ItemFallStart + i * ItemFallStep;
                float hit = fall + Mathf.Sqrt(2f * it.rise / 2600f);
                dropCues.Add(new DropCue { time = hit, clip = clip, volume = volume });
            }
            dropCues.Sort((a, b) => a.time.CompareTo(b.time));
        }

        void PlayDropCues()
        {
            if (dropFxSource == null) return;
            while (nextDropCue < dropCues.Count && clock >= dropCues[nextDropCue].time)
            {
                var cue = dropCues[nextDropCue];
                if (cue.clip == null)
                {
                    nextDropCue++;
                    continue;
                }
                if (cue.clip.loadState != AudioDataLoadState.Loaded)
                {
                    if (cue.clip.loadState != AudioDataLoadState.Loading) cue.clip.LoadAudioData();
                    break;
                }
                nextDropCue++;
                dropFxSource.PlayOneShot(cue.clip, cue.volume);
            }
        }

        // The bag rustle starts under the "Clink... clank..." noise, slowly comes in, then
        // fades out with the picture before the black thoughts section.
        void SyncRustle()
        {
            if (rustleSource == null) return;
            if (rustleClip == null || clock < RustleStart || clock >= RustleEnd)
            {
                if (rustleSource.isPlaying) rustleSource.Stop();
                return;
            }
            if (rustleClip.loadState != AudioDataLoadState.Loaded)
            {
                if (rustleClip.loadState != AudioDataLoadState.Loading) rustleClip.LoadAudioData();
                if (rustleSource.isPlaying) rustleSource.Stop();
                return;
            }
            if (!rustleSource.isPlaying)
            {
                rustleSource.time = 0f;
                rustleSource.Play();
            }
            float fadeIn = Mathf.Clamp01((clock - RustleStart) / RustleFadeIn);
            float fadeOut = Mathf.Clamp01((RustleEnd - clock) / RustleFadeOut);
            rustleSource.volume = rustleVolume * fadeIn * fadeOut;
        }

        void UpdateStoryAudio()
        {
            SyncClip(windSource, windClip, WindStart, WindEnd, windVolume, WindFadeIn, WindFadeOut);
            float musicGain = musicVolume * GameSettings.Music * MusicGainAt(clock);
            SyncClip(musicSource, musicClip, MusicStart, MusicEnd, musicGain, MusicFadeIn, MusicFadeOut);
            float endingMusicGain = endingMusicVolume * GameSettings.Music;
            SyncClip(endingMusicSource, endingMusicClip, EndingMusicStart, EndingMusicEnd, endingMusicGain, EndingMusicFadeIn, EndingMusicFadeOut, EndingMusicOffset);
            SyncClip(dizzySource, dizzyClip, DizzyStart, DizzyEnd, dizzyVolume, DizzyFadeIn, DizzyFadeOut);
            SyncClip(magicSource, magicClip, MagicStart, MagicEnd, magicVolume, MagicFadeIn, MagicFadeOut);
            SyncClip(sparkSource, sparkClip, SparkStart, SparkEnd, sparkVolume, SparkFadeIn, SparkFadeOut);
            SyncClip(smallJunkSource, smallJunkClip, DropStart, JunkDropEnd, smallJunkVolume, DropFadeIn, DropFadeOut, JunkDropOffset);
            SyncClip(cardboardSource, cardboardClip, DropStart, CardboardDropEnd, cardboardVolume, DropFadeIn, DropFadeOut, CardboardDropOffset);
            SyncClip(canSource, canClip, DropStart, CanDropEnd, canVolume, DropFadeIn, DropFadeOut, CanDropOffset);
            SyncClip(tayinFootstepsSource, footstepsClip, TayinFootstepsStart, TayinFootstepsEnd, footstepsVolume, FootstepsFadeIn, FootstepsFadeOut, TayinFootstepsOffset);
            SyncClip(ashiFootstepsSource, footstepsClip, AshiFootstepsStart, AshiFootstepsEnd, footstepsVolume, FootstepsFadeIn, FootstepsFadeOut, AshiFootstepsOffset);
            SyncClip(lateFootstepsSource, footstepsClip, LateFootstepsStart, LateFootstepsEnd, footstepsVolume, FootstepsFadeIn, FootstepsFadeOut, LateFootstepsOffset);
            SyncClip(barkSource, barkClip, BarkStart, BarkEnd, barkVolume, BarkFadeIn, BarkFadeOut);
            SyncClip(binDropSource, canClip, BinDropStart, BinDropEnd, binDropVolume, BinDropFadeIn, BinDropFadeOut, BinDropOffset);
            PlayDropCues();
            SyncRustle();
        }

        // lower the music under the dizzy effect, then bring it back up
        static float MusicGainAt(float time)
        {
            float duck = Mathf.Min(
                Mathf.Clamp01((time - (DizzyStart - MusicDuckIn)) / MusicDuckIn),
                Mathf.Clamp01((DizzyEnd + MusicDuckOut - time) / MusicDuckOut));
            return Mathf.Lerp(1f, MusicDuckVolume, Mathf.SmoothStep(0f, 1f, duck));
        }

        void FadeOutSource(AudioSource source)
        {
            if (source == null || !source.isPlaying) return;
            source.volume = Mathf.MoveTowards(source.volume, 0f, Time.deltaTime * 3f);
            if (source.volume <= 0f) source.Stop();
        }

        // the end of the story, or the player pressed Skip. Both count as seen.
        void Finish()
        {
            if (finished) return;
            finished = true;
            if (!string.IsNullOrEmpty(AccountManager.CurrentUser))
            {
                PlayerProfile.Current.seenStory = true;
                PlayerProfile.Current.Save();
            }
            StoryFade.OpenFromBlack("Home", clock >= End ? 0f : 0.4f);
        }

        // ---------- the story ----------

        void DrawStory(float t)
        {
            used = 0;
            Caption(null, 0f);
            Thoughts(0f, 0f);
            ShowSkip(Ease(t, 3.0f, 4.2f));                 // comes in softly while she opens her eyes
            if (t < 4.4f) EyesOpen(t);
            else if (t < 17.6f) Meadow(t);
            else if (t < 21.1f) Noise(t);
            else if (t < 31.1f) MeetAshi(t);
            else Black(t - 0.4f);
            for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
        }

        // 1. close-up of her face
        void EyesOpen(float t)
        {
            float open = 0.42f * Ease(t, 1.5f, 2.0f) * (1f - Ease(t, 2.25f, 2.6f));     // half open, closed again
            open = Mathf.Max(open, Ease(t, 3.0f, 3.5f));                                // and open
            float width = Mathf.Lerp(1500f, 1700f, Smooth(t / 4.4f));
            SetCamera(1372f, 810f, 1280f / width, 0f, 0f);
            int eyes = EyePicture(open);
            Flat("Face", 1372f, 810f, 1f);
            Flat("Eyes_" + eyes.ToString("00"), 1375f, 800f, 1f);
            float blur = 1f - Ease(t, 1.4f, 3.4f);
            if (blur > 0f) Flat("Blur_" + eyes.ToString("00"), 1372f, 810f, blur, 976f);
            Dark(0.35f, 1f - Ease(t, 0.35f, 1.6f));
        }

        static readonly float[] EyeSteps = { 0f, 0.08f, 0.17f, 0.25f, 0.33f, 0.42f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 0.96f, 1f };

        static int EyePicture(float open)
        {
            int best = 0;
            for (int i = 1; i < EyeSteps.Length; i++)
                if (Mathf.Abs(EyeSteps[i] - open) < Mathf.Abs(EyeSteps[best] - open)) best = i;
            return best;
        }

        // 2 - 4. the dead meadow
        void Meadow(float t)
        {
            float x, y, z, u;
            if (t < 9.6f) { u = Ease(t, 5.6f, 8.7f); x = Mathf.Lerp(1650f, 1619f, u); y = Mathf.Lerp(925f, 760f, u); z = Mathf.Lerp(1.75f, 0.572f, u); }
            else if (t < 15f) { u = Ease(t, 10.2f, 12f); x = 1619f; y = Mathf.Lerp(760f, 900f, u); z = Mathf.Lerp(0.572f, 0.86f, u); }
            else { u = Ease(t, 15f, 15.7f); x = Mathf.Lerp(1619f, 1640f, u); y = Mathf.Lerp(900f, 868f, u); z = Mathf.Lerp(0.86f, 2.05f, u); }
            float shake = t > 14.35f ? 9f * Mathf.Exp(-(t - 14.35f) * 4f) : 0f;
            Background("Meadow", x, y, z, shake * Mathf.Sin(t * 71f), shake * Mathf.Cos(t * 57f));
            Smoke(t, 0.24f);

            // her power: grows, flickers, and is gone
            float power = Ease(t, 11.2f, 12.2f) * (1f - Part(t, 13.75f, 14.05f));
            if (t > 13.2f && t < 14.05f) power *= Mathf.Sin(t * 46f) > -0.2f ? 1f : 0.45f;
            if (power > 0f) Glow(TX, TY - 150f, 560f, new Color(0.75f, 1f, 0.59f), 0.42f * power);
            Heart(t);
            Garbage(t, false);

            if (t < 9.4f)
            {
                float dizzy = 1f - Part(t, 7.6f, 8.2f);
                float headX = TX - 18f + 4f * Mathf.Sin(t * 3.4f), headY = TY - TH * 0.76f - 22f;
                Swirls(headX, headY, t, dizzy, false);
                Draw("Tayin_Sit", TX, TY + 8f, TH * 0.76f, rot: 2.2f * Mathf.Sin(t * 3.4f) * dizzy, sy: 1f + 0.012f * Mathf.Sin(t * 3.2f));
                Swirls(headX, headY, t, dizzy, true);
            }
            else if (t < 11f)
            {
                float j = Part(t, 9.4f, 9.75f), s = 1f + 0.10f * Mathf.Sin(j * Mathf.PI * 2f) * (1f - j);
                Draw("Tayin_Idle", TX, TY, TH, flip: t > 9.95f && t < 10.45f, sx: 1f / s, sy: s);
            }
            else if (t < 14.15f)
            {
                float j = Part(t, 11f, 11.3f), s = 1f + 0.09f * Mathf.Sin(j * Mathf.PI * 2f) * (1f - j) + 0.008f * Mathf.Sin(t * 24f) * power;
                Draw("Tayin_Power", TX, TY, TH * 1.02f, sx: 1f / s, sy: s);
            }
            else
            {
                float j = Part(t, 14.15f, 14.5f), s = 1f - 0.10f * Mathf.Sin(j * Mathf.PI) + 0.008f * Mathf.Sin(t * 2.6f) - 0.03f * Ease(t, 15.8f, 16.6f);
                Draw("Tayin_NoPower", TX, TY, TH * 1.01f, sx: 1f / s, sy: s);
            }

            if (power > 0f)
            {
                Glow(TX + 6f, TY - 175f, 95f, new Color(0.94f, 1f, 0.75f), 0.95f * power);
                foreach (var it in Items)
                    Glow(it.x, it.y - it.rise * Ease(t, 11.4f, 13.4f) - it.h / 2f, it.h * 1.1f, new Color(0.80f, 1f, 0.69f), 0.34f * power);
                for (int i = 0; i < 26; i++)
                {
                    float a = Mathf.Repeat(t * 0.55f + i * 0.137f, 1f), q = i * 2.4f;
                    Glow(TX + Mathf.Cos(q + t) * Mathf.Lerp(330f, 30f, a), TY - 170f + Mathf.Sin(q * 1.3f + t) * Mathf.Lerp(190f, 20f, a), 15f,
                        new Color(0.94f, 1f, 0.84f), power * Mathf.Sin(a * Mathf.PI));
                }
            }
            Garbage(t, true);

            float spark = Part(t, 16.2f, 16.8f);                  // one last tiny spark in her hand
            if (spark > 0f && spark < 1f && Mathf.Sin(t * 60f) > -0.4f)
                Glow(TX + 92f, TY - 160f - 26f * spark, 20f, new Color(1f, 0.96f, 0.67f), 1f - spark);

            Dark(0.42f, 0.30f * Ease(t, 14f, 14.4f));
            Say(t, "Where... am I?", 7.4f, 9.3f);
            Say(t, "So much garbage!", 9.7f, 11.2f);
            Say(t, "Let me clean it up!", 11.5f, 13.3f);
            Say(t, "My power... it is gone.", 15.6f, 17.6f);
        }

        // 5. a noise: she walks towards it
        void Noise(float t)
        {
            float walked = Mathf.Max(0f, t - 18.7f), x = TX + 235f * walked;
            float camX = t < 18.7f ? Mathf.Lerp(1660f, x + 130f, Ease(t, 18.4f, 19.4f)) : x + Mathf.Lerp(59f, 130f, Ease(t, 18.7f, 19.4f));
            Background("Meadow", camX, 905f, Mathf.Lerp(1f, 1.2f, Ease(t, 17.6f, 19.4f)), 0f, 0f);
            Smoke(t, 0.22f);
            Heart(t);
            Garbage(0f, false);
            if (walked <= 0f)
            {
                float j = Part(t, 18f, 18.3f);                    // a small jump when she hears it
                Draw(t < 18f ? "Tayin_NoPower" : "Tayin_Idle", TX, TY, TH, lift: 26f * Mathf.Sin(j * Mathf.PI));
            }
            else Walk(x, TY, TH, walked * 14.5f);
            Garbage(0f, true);
            Dark(0.40f, 1f - 0.86f * (1f - Ease(t, 20.1f, 20.7f)));
            Say(t, "Clink... clank...", 17.9f, 20f);
        }

        // 6. inside the garbage piles
        void MeetAshi(float t)
        {
            const float ground = 1300f, ashi = 200f, binX = 1790f, girl = TH * 1.18f;
            const float speed = 118f, atBin = 21.1f + 430f / speed;                 // Ashi: pixels per second, and when he reaches the bin
            float ashiX = Mathf.Min(1130f + speed * (t - 21.1f), 1560f);

            float u = Ease(t, 25.9f, 27.3f), v = Ease(t, 28f, 30f);
            float x = Mathf.Lerp(Mathf.Lerp(1290f, 1560f, Ease(t, 21.4f, 25f)), 1400f, u), y = Mathf.Lerp(1165f, 1085f, u), z = Mathf.Lerp(1.5f, 1f, u);
            Background("Dump", Mathf.Lerp(x, 1085f, v), Mathf.Lerp(y, 1150f, v), Mathf.Lerp(z, 1.75f, v), 0f, 0f);     // at last, only Tayin
            Smoke(t, 0.20f);
            Draw("Trash_bottle1f_Grey", 940f, 1205f, 50f);
            Draw("Trash_blackbagf_Grey", 2010f, 1235f, 190f);
            Draw("Bin_White", binX, ground - 16f, 262f);

            // the bottle flies into the bin
            if (t > atBin + 0.1f && t < atBin + 0.95f)
            {
                float a = Part(t, atBin + 0.1f, atBin + 0.85f);
                Draw("Bottle_Clear", Mathf.Lerp(1650f, binX, a), ground - Mathf.Lerp(110f, 235f, a) - 130f * Mathf.Sin(a * Mathf.PI), 76f * (1f - 0.35f * a),
                    rot: 80f + 300f * a, alpha: 1f - Part(t, atBin + 0.8f, atBin + 0.95f), shadow: false);
            }

            if (t < atBin + 0.1f)
            {
                // The opening uses its own walk cycle: Ashi is muddy and carrying the bottle.
                float walkTime = Mathf.Clamp(t - 21.1f, 0f, atBin - 21.1f);
                int frame = Mathf.FloorToInt(walkTime / 0.16f) % 6;
                Draw("Opening_Ashi_Walk_" + frame.ToString("00"), ashiX, ground, ashi);
            }
            else if (t < 26f)
            {
                float j = Part(t, atBin + 0.1f, atBin + 0.5f);
                Draw("Opening_Ashi_Stand", ashiX - 6f, ground, ashi, rot: t > atBin + 0.9f ? 2f * Mathf.Sin(t * 14f) : 0f, lift: 40f * Mathf.Sin(j * Mathf.PI));
            }
            else
            {
                bool bark = t < 27.6f && Mathf.Repeat(t, 0.5f) < 0.28f;             // he barks, then only looks at her
                Draw(bark ? "Opening_Ashi_Bark" : "Opening_Ashi_Stand", ashiX - 6f, ground, ashi, flip: true,
                    lift: t < 27.2f ? 26f * Mathf.Abs(Mathf.Sin((t - 26f) * 7f)) : 0f);
            }

            if (t > 25.9f)
            {
                float girlX = Mathf.Min(560f + 300f * (t - 25.9f), 1130f);
                if (girlX < 1130f) Walk(girlX, ground, girl, (t - 25.9f) * 15f);
                else if (t < 28.7f) Draw("Tayin_Idle", 1130f, ground, girl);
                else Draw("Tayin_Collect", 1140f, ground, TH * 0.95f, sy: 1f - 0.07f * Mathf.Sin(Part(t, 28.7f, 29.05f) * Mathf.PI));
            }
            Draw("Trash_can1f_Grey", 1300f, ground + 36f, 50f);
            Draw("Trash_news_Grey", 870f, ground + 75f, 100f);
            Draw("Trash_bottleB_Grey", 1455f, ground + 80f, 50f);

            Dark(0.40f, Ease(t, 30.4f, 31f));
            float flash = 1f - Part(t, 21.1f, 21.4f);
            if (flash > 0f) Cover("White", new Color(0.94f, 0.94f, 0.92f), flash * flash * 0.85f);
            Say(t, "Woof! Woof!", 26.05f, 27.6f);
        }

        // 7. black: her thoughts and one small light
        void Black(float t)
        {
            SetCamera(0f, 0f, 1f, 0f, 0f);
            float p = Ease(t, 31f, 32.4f) * (1f - Ease(t, 34.9f, 35.6f));
            float r = Mathf.Lerp(30f, 120f, Ease(t, 31f, 35f)) * (1f + 0.10f * Mathf.Sin(t * 4f));
            Glow(0f, -72f, r * 1.1f, new Color(0.75f, 0.92f, 0.59f), p);
            Glow(0f, -72f, r * 0.42f, new Color(0.94f, 1f, 0.88f), p);
            float end = 1f - Part(t, 35f, 35.5f);
            Thoughts(Mathf.Min(Part(t, 30.9f, 31.5f), end), Mathf.Min(Part(t, 32.6f, 33.2f), end));
        }

        // ---------- things used by several shots ----------

        void Walk(float x, float y, float h, float step)
        {
            Draw("Tayin_Walk_" + (Mathf.FloorToInt(step) % 12).ToString("00"), x, y, h);
        }

        // the heart of her broken portal still floats in the air, grey and without its power (see PortalStones.cs)
        void Heart(float t)
        {
            var s = PortalStones.All[0];
            Draw(s.picture + "_Grey", s.x, s.y + 11f * Mathf.Sin(t * 1.6f), s.h, shadow: false, turnMiddle: true);
        }

        // the garbage (0, 1, 2...) and the stones of the portal (100, 101...) lie on the same ground: what is nearer is drawn later
        int[] ground;
        void SortGround()
        {
            var list = new List<int>();
            for (int i = 0; i < Items.Length; i++) list.Add(i);
            for (int i = 1; i < PortalStones.All.Length; i++) list.Add(100 + i);
            list.Sort((a, b) => GroundY(a) != GroundY(b) ? GroundY(a).CompareTo(GroundY(b)) : a.CompareTo(b));
            ground = list.ToArray();
        }
        static float GroundY(int k) { return k >= 100 ? PortalStones.All[k - 100].y : Items[k].y; }

        // t = 0: the garbage just lies there. front: only the pieces nearer to the camera than Tayin
        void Garbage(float t, bool front)
        {
            if (ground == null) SortGround();
            foreach (int i in ground)
            {
                if ((GroundY(i) > TY) != front) continue;
                if (i >= 100)
                {
                    var s = PortalStones.All[i - 100];
                    Draw(s.picture + "_Grey", s.x, s.y, s.h, rot: s.turn, turnMiddle: true);
                    continue;
                }
                var it = Items[i];
                float up = 0f, turn = 0f;
                if (t > 11f)
                {
                    float a = Part(t, 11.4f + i * 0.09f, 13.9f + i * 0.04f);
                    up = it.rise * (1f - Mathf.Pow(1f - a, 2.2f)) + 8f * Mathf.Sin(t * 4f + i * 1.7f) * Mathf.Min(1f, a * 3f);
                    turn = a * (i % 2 == 1 ? 28f : -28f) * Mathf.Sin(t * 1.1f + i);
                    float fall = ItemFallStart + i * ItemFallStep;
                    if (t > fall)
                    {
                        float time = Mathf.Sqrt(2f * it.rise / 2600f), k = t - fall;
                        if (k < time) up = it.rise - 1300f * k * k;
                        else
                        {
                            k -= time;
                            up = k < 0.26f ? Mathf.Max(0f, 220f * k * (1f - k / 0.26f)) : 0f;     // one small bounce
                            turn = 20f * Mathf.Exp(-k * 5f) * Mathf.Sin(k * 22f);
                            Dust(it.x, it.y, k / 0.7f, it.h * 0.7f, i);
                        }
                    }
                }
                Draw(it.pic + "_Grey", it.x, it.y, it.h, rot: turn, lift: Mathf.Max(0f, up), turnMiddle: true);
            }
        }

        void Dust(float x, float y, float u, float r, int seed)
        {
            if (u <= 0f || u >= 1f) return;
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.Repeat(Mathf.Sin(seed * 12.99f + i * 78.23f) * 437.58f, 1f), b = Mathf.Repeat(Mathf.Sin(seed * 39.35f + i * 11.13f) * 958.55f, 1f);
                float side = i % 2 == 1 ? 1f : -1f;
                float px = x + side * (r * 0.4f + r * 1.3f * Smooth(u) * (0.5f + 0.5f * a)), py = y - 10f - r * 0.5f * u * (0.3f + 0.7f * b);
                Blob("Dust", px, py, r * (0.25f + 0.4f * u) * (0.7f + 0.5f * a), new Color(0.81f, 0.78f, 0.75f), 0.6f * (1f - u));
            }
        }

        // the dizzy circles: they turn around her head, some behind it and some in front
        void Swirls(float x, float y, float t, float alpha, bool front)
        {
            if (alpha <= 0f) return;
            for (int i = 0; i < 3; i++)
            {
                float a = t * 3.4f + i * 2f * Mathf.PI / 3f;
                if ((Mathf.Sin(a) > 0f) != front) continue;
                var r = Next("Swirl");
                float size = (23f + 4f * Mathf.Sin(a)) * 2.5f;
                Place(r, x + Mathf.Cos(a) * 92f, y + Mathf.Sin(a) * 24f, size, size * 0.8f, 0f, false);
                r.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 286f);
                r.transform.localScale = Vector3.one * r.transform.localScale.x;
                r.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        // ---------- drawing ----------

        void SetCamera(float x, float y, float z, float shakeX, float shakeY)
        {
            // the story is made for 16:9. A narrower window shows a little less at the sides;
            // very narrow or very wide windows get black bars.
            float screen = (float)Screen.width / Mathf.Max(1, Screen.height), shape = Mathf.Clamp(screen, 1.32f, 1.7778f);
            cam.rect = screen < shape ? new Rect(0f, 0.5f - screen / shape / 2f, 1f, screen / shape) : new Rect(0.5f - shape / screen / 2f, 0f, shape / screen, 1f);
            zoom = z; halfH = 360f / z; halfW = halfH * shape;
            cx = x + shakeX; cy = y + shakeY;
            cam.orthographicSize = halfH / 100f;
            cam.transform.position = new Vector3(cx / 100f, -cy / 100f, -10f);
        }

        void Background(string picture, float x, float y, float z, float shakeX, float shakeY)
        {
            var s = Picture(picture);
            float w = s != null ? s.bounds.size.x * 100f : 3238f, h = s != null ? s.bounds.size.y * 100f : 1295f;
            SetCamera(x, y, z, 0f, 0f);
            x = Mathf.Clamp(x, Mathf.Min(halfW + 4f, w / 2f), Mathf.Max(w - halfW - 4f, w / 2f));      // never show the edge
            y = Mathf.Clamp(y, Mathf.Min(halfH + 2f, h / 2f), Mathf.Max(h - halfH - 2f, h / 2f));
            SetCamera(x, y, z, shakeX, shakeY);
            Flat(picture, w / 2f, h / 2f, 1f);
        }

        // a character or a thing: x, y = its feet, h = its height
        void Draw(string picture, float x, float y, float h, float rot = 0f, bool flip = false, float sx = 1f, float sy = 1f,
            float alpha = 1f, float lift = 0f, bool shadow = true, bool turnMiddle = false)
        {
            var s = Picture(picture);
            if (s == null) return;
            float w = h * s.bounds.size.x / s.bounds.size.y;
            if (shadow)
            {
                float r = w * 0.42f * (1f - Mathf.Min(0.5f, lift / 600f)) * 1.13f;
                var sh = Next("Shadow");
                Place(sh, x, y - 3f, r * 2f, r * 0.4f, 0f, false);
                sh.color = new Color(0f, 0f, 0f, 0.38f * (1f - Mathf.Min(0.8f, lift / 350f)) * alpha);
            }
            var p = Next(picture);
            // things turn around their middle, characters around their feet
            float mx = x, my = y - lift - h / 2f;
            if (!turnMiddle)
            {
                float a = rot * Mathf.Deg2Rad, up = h * sy / 2f;
                mx = x - Mathf.Sin(a) * up; my = y - lift - Mathf.Cos(a) * up;
            }
            Place(p, mx, my, w * sx, h * sy, rot, flip);
            p.color = new Color(1f, 1f, 1f, alpha);
        }

        // a picture in its own size (or a given height), centred on x, y
        void Flat(string picture, float x, float y, float alpha, float h = 0f)
        {
            var s = Picture(picture);
            if (s == null) return;
            if (h <= 0f) h = s.bounds.size.y * 100f;
            var r = Next(picture);
            Place(r, x, y, h * s.bounds.size.x / s.bounds.size.y, h, 0f, false);
            r.color = new Color(1f, 1f, 1f, alpha);
        }

        void Glow(float x, float y, float radius, Color c, float alpha) { Blob("Glow", x, y, radius, c, alpha); }

        void Blob(string picture, float x, float y, float radius, Color c, float alpha)
        {
            if (alpha <= 0f) return;
            var r = Next(picture);
            Place(r, x, y, radius * 2f, radius * 2f, 0f, false);
            r.color = new Color(c.r, c.g, c.b, alpha);
        }

        void Smoke(float t, float alpha)
        {
            var r = Next("Smoke");
            float w = halfW * 2f, whole = w * 1400f / 560f, left = cx - halfW - Mathf.Repeat(t * 17f, 700f) * w / 560f;
            Place(r, left + whole / 2f, cy, whole, halfH * 2f, 0f, false);
            r.color = new Color(0.78f, 0.78f, 0.77f, alpha);
        }

        // dark edges, and the whole picture darker (1 = black)
        void Dark(float edges, float all)
        {
            Cover("Vignette", Color.white, edges);
            if (all > 0f) Cover("White", Color.black, all);
        }

        void Cover(string picture, Color c, float alpha)
        {
            var r = Next(picture);
            Place(r, cx, cy, halfW * 2f + 4f, halfH * 2f + 4f, 0f, false);
            r.color = new Color(c.r, c.g, c.b, alpha);
        }

        Sprite Picture(string name)
        {
            Sprite s;
            if (pictures.TryGetValue("Story_" + name, out s)) return s;
            pictures["Story_" + name] = null;
            Debug.LogWarning("Story picture missing: " + name);
            return null;
        }

        // the next free picture; later ones lie on top of earlier ones
        SpriteRenderer Next(string picture)
        {
            if (used == pool.Count)
            {
                var go = new GameObject("Picture" + used);
                go.transform.SetParent(transform, false);
                var n = go.AddComponent<SpriteRenderer>();
                n.sortingOrder = used;
                pool.Add(n);
            }
            var r = pool[used++];
            r.enabled = true;
            r.sprite = Picture(picture);
            return r;
        }

        static void Place(SpriteRenderer r, float x, float y, float w, float h, float rot, bool flip)
        {
            if (r.sprite == null) return;
            var size = r.sprite.bounds.size;
            r.transform.position = new Vector3(x / 100f, -y / 100f, 0f);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            r.transform.localScale = new Vector3((flip ? -1f : 1f) * w / 100f / size.x, h / 100f / size.y, 1f);
        }

        // ---------- words ----------

        void BuildWords()
        {
            var font = Resources.Load<Font>("Settings/Fredoka-SemiBold");
            var go = new GameObject("Words", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var box = new GameObject("Caption", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            box.transform.SetParent(go.transform, false);
            var image = box.GetComponent<Image>();
            var pill = Picture("Caption");
            if (pill != null)
            {
                var tex = pill.texture;
                image.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(96f, 0f, 96f, 0f));
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = tex.height / 62f;
            }
            image.raycastTarget = false;
            image.rectTransform.anchoredPosition = new Vector2(0f, -268f);
            captionGroup = box.GetComponent<CanvasGroup>();
            captionText = NewText(box.transform, font, 34, new Color(0.22f, 0.26f, 0.24f), new Vector2(0f, 1f));
            thoughtA = NewText(go.transform, font, 44, new Color(0.94f, 0.99f, 1f), new Vector2(0f, -86f));
            thoughtB = NewText(go.transform, font, 44, new Color(0.94f, 0.99f, 1f), new Vector2(0f, -151f));
            thoughtA.text = "Even without my power...";
            thoughtB.text = "we can save the Earth together.";
            BuildSkip(go, font);
        }

        // the Skip button, top right
        void BuildSkip(GameObject canvas, Font font)
        {
            var picture = Picture("Skip");
            if (picture == null) return;
            canvas.AddComponent<GraphicRaycaster>();
            if (FindObjectOfType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var root = new GameObject("SkipButton", typeof(RectTransform));
            root.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-18f, -12f);
            rt.sizeDelta = new Vector2(116f, 116f * picture.bounds.size.y / picture.bounds.size.x);

            var art = new GameObject("Art", typeof(RectTransform), typeof(Image));
            art.transform.SetParent(root.transform, false);
            var image = art.GetComponent<Image>();
            image.sprite = picture;
            image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero; image.rectTransform.offsetMax = Vector2.zero;
            var word = NewText(art.transform, font, 27, Color.white, new Vector2(1f, -1.5f));
            word.text = "Skip";
            var edge = word.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.12f, 0.25f, 0.45f); edge.effectDistance = new Vector2(2f, -2f);

            var button = root.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(Finish);
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            skipGroup = root.AddComponent<CanvasGroup>();
            root.AddComponent<ButtonJuice>().art = image.rectTransform;       // grows under the mouse, like the other buttons
        }

        void ShowSkip(float alpha)
        {
            if (skipGroup == null) return;
            skipGroup.alpha = alpha;
            skipGroup.interactable = skipGroup.blocksRaycasts = alpha > 0.5f;      // no click while it cannot be seen
        }

        static Text NewText(Transform parent, Font font, int size, Color colour, Vector2 place)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = colour;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.rectTransform.anchoredPosition = place;
            return t;
        }

        // show words from second a to second b
        void Say(float t, string words, float a, float b)
        {
            if (t > a && t < b) Caption(words, Mathf.Min(Part(t, a, a + 0.25f), 1f - Part(t, b - 0.25f, b)));
        }

        void Caption(string words, float alpha)
        {
            captionGroup.alpha = alpha;
            if (words == null || captionText.text == words) return;
            captionText.text = words;
            ((RectTransform)captionGroup.transform).sizeDelta = new Vector2(captionText.preferredWidth + 68f, 62f);
        }

        void Thoughts(float a, float b)
        {
            var c = thoughtA.color; c.a = a; thoughtA.color = c;
            c.a = b; thoughtB.color = c;
        }

        // ---------- time ----------

        // 0 before second a, 1 after second b, and a straight line between them
        static float Part(float t, float a, float b) { return Mathf.Clamp01((t - a) / (b - a)); }
        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }
        static float Ease(float t, float a, float b) { return Smooth(Part(t, a, b)); }
    }
}
