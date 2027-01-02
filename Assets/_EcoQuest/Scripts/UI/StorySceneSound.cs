using UnityEngine;
using System.Collections.Generic;
using System.Globalization;

namespace EcoQuest
{
    // which story is playing
    public enum StoryScene { BeachBefore, BeachAfter, PortalBefore, PortalAfter }

    // Only the four Level 3 and Level 4 story directors install this component.
    // The story's own clock drives every cue, including the fade-out when Skip is pressed.
    // Footsteps, the dog bark, the voices, the jumps, the garbage pops and the magic glints are the same clips as
    // Level 1 and Level 2; the beach and the portal only add their own warm background beds and their own big moments.
    public sealed class StorySceneSound : MonoBehaviour
    {
        public StoryScene scene;

        StorySceneSoundBank clips;
        AudioSource sea, gulls, wind, birds, music;
        AudioSource feet, magic, sparkle, bark, splash, wash, meteor, stones, portalOut, bigJump, shootingStar;
        AudioSource jumpFx, landingFx, bubbleFx, voiceFx, vanishFx, growthFx, clothFx, cheerFx;
        AudioSource colorWhooshFx, trashPopFx, lifeBellsFx;
        float previous = -10f, voiceUntil = -1f;
        bool ready;
        int triggeredCues;

        bool After { get { return scene == StoryScene.BeachAfter || scene == StoryScene.PortalAfter; } }
        bool Beach { get { return scene == StoryScene.BeachBefore || scene == StoryScene.BeachAfter; } }

        // the beach after-story is a little shorter, the last story is the longest
        float End
        {
            get
            {
                if (scene == StoryScene.BeachAfter) return 14.2f;
                if (scene == StoryScene.PortalAfter) return 27.4f;
                return 14.8f;
            }
        }

        enum Kind { Jump, Land, Bubble, Hmm, Oh, Vanish, Grow, Turn, Wash, Splash, Cheer, Aww, Yay, Woohoo, Wow }

        struct Event
        {
            public float time, gain, pitch, pan;
            public Kind kind;
            public Event(float t, Kind k, float g = 1f, float p = 1f, float stereo = 0f)
            { time = t; kind = k; gain = g; pitch = p; pan = stereo; }
        }

        readonly List<Event> events = new List<Event>();
        readonly List<float> walkContacts = new List<float>();

        void Add(float time, Kind kind, float gain = 1f, float pitch = 1f, float pan = 0f)
        { events.Add(new Event(time, kind, gain, pitch, pan)); }

        // one jump: the take-off and the landing, a little lighter for Ashi
        void Hop(float time, float duration, bool dog = false)
        {
            if (dog) Add(time, Kind.Jump, .32f, 1.18f, .12f);
            Add(time + duration, Kind.Land, dog ? .28f : .56f, dog ? 1.1f : .94f, dog ? .12f : -.04f);
        }

        // the same small waves as TownStory.SmallWaves: one every 2.7 s, each takes 4.2 s to reach the sand
        void Waves(float from, float until, float gain, float pitch)
        {
            for (int n = 0; from + n * 2.7f < until; n++)
            {
                float start = from + n * 2.7f + .4f * Mathf.Sin(n * 2.4f), arrive = start + 4.2f;
                if (arrive < .25f || arrive > End - .35f) continue;
                Add(arrive, Kind.Wash, gain, pitch + .04f * Mathf.Sin(n * 1.9f), .28f * Mathf.Sin(n * 1.7f));
            }
        }

        // the same distance-based start times as TownStory.LoadGarbage, grouped within 100 ms
        void Vanish(string places, float tx, float ground, float start, float span)
        {
            var text = Resources.Load<TextAsset>(places);
            if (text == null) return;
            var times = new List<Vector2>();
            foreach (var line in text.text.Split('\n'))
            {
                var n = line.Trim().Split(' ');
                if (n.Length < 6) continue;
                float w, h, x, y;
                if (!float.TryParse(n[2], NumberStyles.Float, CultureInfo.InvariantCulture, out w) ||
                    !float.TryParse(n[3], NumberStyles.Float, CultureInfo.InvariantCulture, out h) ||
                    !float.TryParse(n[4], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                    !float.TryParse(n[5], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
                x += w * .5f; y += h * .5f;
                float dx = (x - tx) / 1000f, dy = (y - ground) / 420f;
                times.Add(new Vector2(start + span * Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy)) + .22f, Mathf.Clamp(dx, -.6f, .6f)));
            }
            times.Sort((a, b) => a.x.CompareTo(b.x));
            float last = -1f;
            foreach (var at in times)
                if (at.x - last >= .10f)
                { Add(at.x, Kind.Vanish, .52f, 1.18f + (at.x - start) * .07f, at.y); last = at.x; }
        }

        void MakeWalkContacts()
        {
            walkContacts.Clear();
            if (After) return;
            float targetX = scene == StoryScene.BeachBefore ? 820f : 882f;
            int last = -1;
            for (float t = ArriveStory.WalkStart; t <= ArriveStory.WalkEnd; t += .002f)
            {
                int frame = ArriveStory.WalkFrameAt(t, targetX);
                if (frame != last && (frame == ArriveStory.WalkContactA || frame == ArriveStory.WalkContactB))
                    walkContacts.Add(t);
                last = frame;
            }
        }

        void MakeEvents()
        {
            if (!After)
            {
                // the same walk-in and talk beats as Before_Level1 and Before_Level2
                // only the first line has a quiet recorded girl's sigh; the second line stays quiet (bubble only) so no
                // extra voice line lands on "The water is full of plastic." / "My portal... it is broken."
                // thinking dots: very quiet bubbles only, no forced vocal reaction (same as Before_Level2)
                Add(3.72f, Kind.Turn, .6f);
                Add(4.3f, Kind.Bubble, .25f, 1f);
                Add(4.72f, Kind.Bubble, .10f, 1f); Add(4.99f, Kind.Bubble, .10f, 1f);
                Add(5.7f, Kind.Bubble, .25f, 1f); Add(5.84f, Kind.Aww, .70f);
                Add(8.8f, Kind.Bubble, .7f);
                Hop(8.8f, .32f, true); Hop(9.2f, .3f, true);
                Add(10.2f, Kind.Bubble, .25f, 1f);
                Add(12.5f, Kind.Bubble, .30f, 1f);
                if (Beach) Waves(-4f, End, .42f, .92f);
                return;
            }

            if (scene == StoryScene.BeachAfter)
            {
                // "Come back, blue sea!" -> the garbage goes -> the big wave comes in -> the sea shines -> "The sea is blue again!"
                // The first line is a light, happy call (AfterYipee), not a questioning "hmm".
                Add(.9f, Kind.Bubble); Add(1.04f, Kind.Cheer, .62f);
                Add(2.8f, Kind.Turn, .45f);
                Add(5.1f, Kind.Turn, .4f); Add(5.4f, Kind.Turn, .5f);
                Add(7.2f, Kind.Turn, .5f); Add(7.3f, Kind.Bubble, .7f);
                Add(8.5f, Kind.Turn, .4f); Add(8.8f, Kind.Turn, .6f); Add(9.1f, Kind.Turn, .4f);
                Add(11.1f, Kind.Bubble, 1f, 1.08f); Add(11.24f, Kind.Yay, .60f);

                Hop(2.85f, .34f);
                Hop(7.25f, .36f); Hop(7.8f, .36f);
                Hop(7.35f, .32f, true); Hop(7.75f, .3f, true);
                Hop(9.3f, .46f); Hop(9.95f, .46f); Hop(10.7f, .46f);
                Hop(9.45f, .36f, true); Hop(10.1f, .36f, true); Hop(10.8f, .34f, true);

                Add(5.4f, Kind.Grow, .80f, 1.00f); Add(8f, Kind.Grow, .96f, 1.08f); Add(10.4f, Kind.Grow, 1.12f, 1.16f);

                Vanish("After_Level3_Story/Beach_Litter_Places", 820f, 935f, 3f, 1.4f);

                // the quiet waves before the big one, the big wave at 7.3, then the two long waves that follow it
                Waves(-4f, 3.6f, .40f, .95f);
                Add(7.3f, Kind.Splash, 1f, .8f, -.06f);
                Add(10.4f, Kind.Wash, .62f, .86f, .18f);
                Add(13.3f, Kind.Wash, .62f, .86f, -.16f);
                Waves(7.5f, End, .36f, .98f);
                return;
            }

            // PortalAfter: the last story
            // "Goodbye, garbage!" opens with the same light, happy call as the other after-stories.
            // Tayin is happier here than anywhere else, so her voice is louder in this story.
            Add(.9f, Kind.Bubble); Add(1.04f, Kind.Cheer, .88f);
            Add(2.8f, Kind.Turn, .45f);
            Add(5.1f, Kind.Turn, .4f);
            Add(9.2f, Kind.Bubble, .9f); Add(9.34f, Kind.Wow, .84f);
            Add(13.2f, Kind.Bubble, .7f);
            Add(19.2f, Kind.Bubble, .7f);
            Add(20.4f, Kind.Bubble, .28f, 1f);
            Add(22.6f, Kind.Bubble, 1f, 1.08f); Add(22.66f, Kind.Woohoo, .90f);
            Add(19.4f, Kind.Turn, .4f); Add(23.8f, Kind.Turn, .45f); Add(24.05f, Kind.Turn, .5f);

            Hop(2.85f, .34f);
            Hop(9.25f, .4f);
            Hop(5.75f, .32f, true);
            Hop(13.3f, .32f, true); Hop(13.7f, .3f, true);
            Hop(19.3f, .36f, true); Hop(19.8f, .36f, true); Hop(20.4f, .34f, true);
            Hop(19.6f, .46f); Hop(20.25f, .46f);
            Hop(22.8f, .32f, true);
            Hop(24.6f, .3f, true);

            Add(12.1f, Kind.Grow, .85f, 1.00f); Add(13.6f, Kind.Grow, 1.00f, 1.08f); Add(15.2f, Kind.Grow, 1.15f, 1.16f);

            Vanish("After_Level4_Story/Portal_Litter_Places", 882f, 985f, 3f, 1.4f);
        }

        void PlayEvent(Event e, float t)
        {
            AudioSource source; AudioClip clip;
            switch (e.kind)
            {
                case Kind.Jump: source = jumpFx; clip = clips.jump; break;
                case Kind.Land: source = landingFx; clip = clips.softStep; break;
                case Kind.Bubble: source = bubbleFx; clip = clips.bubble; break;
                case Kind.Hmm: source = voiceFx; clip = clips.hmm; break;
                case Kind.Oh: source = voiceFx; clip = clips.oh; break;
                case Kind.Cheer: source = cheerFx; clip = clips.cheer; break;
                case Kind.Yay: source = cheerFx; clip = clips.yay; break;
                case Kind.Woohoo: source = cheerFx; clip = clips.woohoo; break;
                case Kind.Wow: source = cheerFx; clip = clips.wow; break;
                case Kind.Aww: source = voiceFx; clip = clips.softAww; break;
                case Kind.Vanish: source = trashPopFx; clip = clips.trashPop; break;
                case Kind.Grow: source = lifeBellsFx; clip = clips.lifeBells; break;
                case Kind.Wash: source = wash; clip = clips.wash; break;
                case Kind.Splash: source = splash; clip = clips.splash; break;
                default: source = clothFx; clip = clips.softStep; break;
            }
            if (clip == null) return;
            if (source == voiceFx || source == cheerFx)
            { source.Stop(); voiceUntil = t + clip.length / Mathf.Max(.01f, Mathf.Abs(e.pitch)); }
            source.pitch = e.pitch; source.panStereo = e.pan; source.PlayOneShot(clip, e.gain); triggeredCues++;
        }

        AudioSource Source(AudioClip clip, bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f; s.loop = loop;
            s.clip = clip; s.volume = 0f;
            return s;
        }

        void Setup()
        {
            // Rebuild cleanly if Unity reloads scripts while this story is playing.
            foreach (var old in GetComponents<AudioSource>()) { old.Stop(); Destroy(old); }
            events.Clear();
            ready = true;
            clips = Resources.Load<StorySceneSoundBank>("StorySceneSoundBank");
            if (clips == null) { Debug.LogWarning("Level 3/4 story sound bank missing"); return; }

            sea = Source(clips.sea, true);
            gulls = Source(clips.gulls, true);
            wind = Source(clips.wind, true);
            birds = Source(clips.birds, true);
            AudioClip musicClip = After ? clips.afterMusic : clips.beforeMusic;
            if (scene == StoryScene.BeachBefore && clips.beachBeforeMusic != null) musicClip = clips.beachBeforeMusic;
            else if (scene == StoryScene.BeachAfter && clips.beachAfterMusic != null) musicClip = clips.beachAfterMusic;
            else if (scene == StoryScene.PortalBefore && clips.portalBeforeMusic != null) musicClip = clips.portalBeforeMusic;
            else if (scene == StoryScene.PortalAfter && clips.portalAfterMusic != null) musicClip = clips.portalAfterMusic;
            music = Source(musicClip, true);

            feet = Source(scene == StoryScene.BeachBefore && clips.sandStep != null ? clips.sandStep : clips.softStep, false);
            magic = Source(clips.magic, false);
            sparkle = Source(clips.sparkle, false);
            bark = Source(clips.bark, false);
            splash = Source(clips.splash, false);
            wash = Source(clips.wash, false);
            meteor = Source(clips.meteor, false);
            shootingStar = Source(clips.shootingStar, false);
            stones = Source(clips.stones, false);
            portalOut = Source(clips.portalOut, false);
            bigJump = Source(clips.bigJump, false);

            jumpFx = Source(clips.jump, false);
            landingFx = Source(clips.softStep, false);
            bubbleFx = Source(clips.bubble, false);
            voiceFx = Source(clips.hmm, false);
            cheerFx = Source(clips.cheer, false);
            vanishFx = Source(clips.disappear, false);
            growthFx = Source(clips.grow, false);
            clothFx = Source(clips.softStep, false);
            colorWhooshFx = Source(clips.colorWhoosh, false);
            trashPopFx = Source(clips.trashPop, false);
            lifeBellsFx = Source(clips.lifeBells, false);

            MakeEvents();
            MakeWalkContacts();
        }

        bool Cross(float t, float cue) { return previous < cue && t >= cue; }
        static float Ramp(float t, float a, float b) { return Mathf.InverseLerp(a, b, t); }

        static void Bed(AudioSource s, float level)
        {
            s.volume = level;
            if (s.clip != null && level > .0001f && !s.isPlaying) s.Play();
            if (level <= .0001f && s.isPlaying) s.Stop();
        }

        static void Cue(AudioSource s) { if (s.clip != null) s.Play(); }

        public void Tick(float t, float leaving)
        {
            if (!ready || jumpFx == null) Setup();
            if (clips == null) return;

            float end = End;
            float fade = Ramp(t, -.2f, .6f) * (1f - Ramp(t, end - 1.2f, end - .3f));
            if (leaving >= 0f) fade *= 1f - Ramp(leaving, 0f, .32f);

            float woof = scene == StoryScene.PortalAfter ? 19.2f : scene == StoryScene.BeachAfter ? 7.3f : 8.8f;
            // Make room for Ashi: ease down just before the bark, then restore gently.
            float barkFocus = Mathf.SmoothStep(0f, 1f, Ramp(t, woof - .12f, woof)) *
                (1f - Mathf.SmoothStep(0f, 1f, Ramp(t, woof + .8f, woof + 1.2f)));
            if (scene == StoryScene.PortalAfter)
            {
                // the first "Woof!" at 13.2 gets the same room as the second one
                float first = Mathf.SmoothStep(0f, 1f, Ramp(t, 13.2f - .12f, 13.2f)) *
                    (1f - Mathf.SmoothStep(0f, 1f, Ramp(t, 13.2f + .8f, 13.2f + 1.2f)));
                barkFocus = Mathf.Max(barkFocus, first);
            }
            float otherFade = fade * Mathf.Lerp(1f, After ? .07f : .25f, barkFocus);

            // ---------- the warm background beds ----------
            if (Beach)
            {
                // the grey beach is quiet and a little dull; after the big wave the sea is fuller and the gulls come in
                float seaLevel = After ? .22f : .14f;
                if (scene == StoryScene.BeachAfter)
                    seaLevel += .13f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(Ramp(t, 5.6f, 8.8f)));      // swells under the big wave
                Bed(sea, seaLevel * otherFade);
                Bed(wind, (After ? .05f : .07f) * otherFade);
                Bed(gulls, After ? .10f * Ramp(t, 7.3f, 9.5f) * otherFade : 0f);
            }
            else
            {
                // the broken portal stands in a hollow wind; when the colour comes back the birds return
                Bed(wind, (After ? .07f : .13f) * otherFade);
                Bed(birds, After ? .14f * Ramp(t, 12.1f, 15.5f) * otherFade : 0f);
            }

            // ---------- the walk-in ----------
            feet.volume = .30f * otherFade;
            if (!After && leaving < 0f)
                foreach (float at in walkContacts)
                    if (Cross(t, at))
                    { feet.pitch = Mathf.RoundToInt(at * 10f) % 2 == 0 ? 1f : .97f; Cue(feet); }
            if ((After || t >= 3.45f || leaving >= 0f) && feet.isPlaying) feet.Stop();

            // ---------- the music ----------
            bool speaking = t < voiceUntil;
            float musicLevel = (After ? .19f : .18f) * (speaking ? .58f : 1f);
            if (scene == StoryScene.PortalAfter)
            {
                // quiet while the sky is dark; the new full-ensemble music enters only
                // after colour returns, fading in slowly with her power.
                float dark = Ramp(t, 5.2f, 6.2f) * (1f - Ramp(t, 11.9f, 12.8f));
                musicLevel *= Mathf.Lerp(1f, .45f, dark);
                musicLevel *= Ramp(t, 11.9f, 15f);
            }
            Bed(music, musicLevel * GameSettings.Music * otherFade);

            // ---------- the foley ----------
            jumpFx.volume = .17f * otherFade; landingFx.volume = .25f * otherFade;
            bubbleFx.volume = .18f * otherFade; voiceFx.volume = .26f * otherFade;
            cheerFx.volume = (scene == StoryScene.PortalAfter ? .38f : .24f) * otherFade;
            vanishFx.volume = .18f * otherFade; growthFx.volume = .10f * otherFade;
            clothFx.volume = .12f * otherFade;
            magic.volume = .13f * otherFade; sparkle.volume = .18f * otherFade;
            colorWhooshFx.pitch = After ? 1f : .82f;
            colorWhooshFx.volume = (After ? .18f : .12f) * otherFade; trashPopFx.volume = .18f * otherFade;
            lifeBellsFx.volume = .24f * otherFade;
            splash.volume = .34f * otherFade; wash.volume = .30f * otherFade;
            meteor.volume = .30f * otherFade; shootingStar.volume = .28f * otherFade;
            // Use the selected shot-light stone energy while the stones return.
            float stonesTail = scene == StoryScene.PortalAfter
                ? 1f - Mathf.SmoothStep(0f, 1f, Ramp(t, 17.9f, 18.3f)) : 1f;
            stones.volume = .40f * stonesTail * otherFade;
            // The portal recording swells about two seconds in, directly under the worlds-connected line.
            // Keep its opening breath, then let it fade away before that quiet dialogue moment.
            float portalTail = scene == StoryScene.PortalAfter
                ? 1f - Mathf.SmoothStep(0f, 1f, Ramp(t, 19.15f, 20.15f)) : 1f;
            portalOut.volume = (scene == StoryScene.PortalAfter ? .13f : .24f) * portalTail * otherFade;
            if (scene == StoryScene.PortalAfter && t >= 18.3f && stones.isPlaying) stones.Stop();
            if (scene == StoryScene.PortalAfter && t >= 20.15f && portalOut.isPlaying) portalOut.Stop();
            bigJump.volume = .30f * otherFade;
            // the after-stories bark louder, and the rest of the scene steps back for it
            float barkAt = scene == StoryScene.PortalAfter && t < 16f ? 13.2f : woof;
            bark.volume = (After ? .48f : .20f) * fade * (1f - Ramp(t, barkAt + .45f, barkAt + .8f));

            if (leaving < 0f)
                foreach (var e in events)
                    if (Cross(t, e.time)) PlayEvent(e, t);

            // ---------- the big moments of each scene ----------
            if (leaving < 0f)
            {
                if (scene == StoryScene.BeachBefore)
                {
                    if (Cross(t, 7.5f)) Cue(colorWhooshFx);
                    if (Cross(t, woof)) Cue(bark);
                }
                else if (scene == StoryScene.BeachAfter)
                {
                    if (Cross(t, 2.8f)) Cue(magic);
                    if (Cross(t, 7.9f)) Cue(colorWhooshFx);     // the clean sea starts to shine
                    if (Cross(t, woof)) Cue(bark);
                }
                else if (scene == StoryScene.PortalBefore)
                {
                    // The heart only floats here: no extra glints without a matching visual change.
                    if (Cross(t, 7.5f)) Cue(colorWhooshFx);
                    if (Cross(t, woof)) Cue(bark);
                }
                else
                {
                    if (Cross(t, 2.8f)) Cue(magic);
                    // three lights fall from the sky into her hands
                    if (Cross(t, 6.3f)) { shootingStar.pitch = .96f; Cue(shootingStar); }
                    if (Cross(t, 7f)) { shootingStar.pitch = 1f; Cue(shootingStar); }
                    if (Cross(t, 7.7f)) { shootingStar.pitch = 1.04f; Cue(shootingStar); }
                    // keep the original bright impact at the hands
                    if (Cross(t, 7.25f)) Cue(meteor);
                    if (Cross(t, 7.95f)) Cue(meteor);
                    if (Cross(t, 8.65f)) Cue(meteor);
                    // her power is back, the colour returns
                    if (Cross(t, 11.9f)) Cue(magic);
                    if (Cross(t, 12f)) Cue(colorWhooshFx);
                    // the stones fly up and make the portal again
                    if (Cross(t, 14.4f)) Cue(stones);
                    if (Cross(t, 16.4f)) Cue(sparkle);
                    if (Cross(t, 18.5f)) Cue(portalOut);
                    // Tayin and Ashi jump into the green hole
                    if (Cross(t, 24.3f)) Cue(bigJump);
                    if (Cross(t, 25.2f)) Cue(bigJump);
                    if (Cross(t, 13.2f)) Cue(bark);
                    if (Cross(t, 19.2f)) Cue(bark);
                }
            }

            if (leaving >= 0f && fade <= .0001f)
                foreach (var source in GetComponents<AudioSource>()) source.Stop();

            previous = t;
        }
    }
}
