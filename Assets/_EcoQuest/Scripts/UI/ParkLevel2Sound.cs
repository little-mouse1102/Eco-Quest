using UnityEngine;
using System.Collections.Generic;
using System.Globalization;

namespace EcoQuest
{
    // Only the two Level 2 story directors install this component (ParkStoryDirector and ParkCleanDirector).
    // The story's own clock drives every cue, including the fade-out when Skip is pressed.
    // Level 1 keeps TownLevel1Sound; this class only changes the cue times, the scene ambience and the music bed.
    public sealed class ParkLevel2Sound : MonoBehaviour
    {
        public bool after;

        ParkLevel2SoundBank clips;
        AudioSource wind, fountain, splash, birds, leaves, feet, magic, sparkle, bark, music;
        AudioSource childLaugh;
        AudioSource colorWhooshFx, trashPopFx, lifeBellsFx;
        AudioSource jumpFx, landingFx, bubbleFx, voiceFx, vanishFx, growthFx, clothFx, dialogueFx, cheerFx;
        float previous = -10f;
        float voiceUntil = -1f;
        bool ready;
        int triggeredCues;

        enum Kind { Jump, Land, Bubble, Hmm, Oh, Vanish, Grow, Turn, Concern, Encourage, Happy, Thoughtful, Resolve, Cheer }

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

        void MakeEvents()
        {
            if (!after)
            {
                // Quiet observation -> a quiet girl sigh on the first line -> the second line stays bubble only -> a calm decision to help.
                Add(3.72f, Kind.Turn, .6f);
                Add(4.3f, Kind.Bubble, .22f, 1f);
                Add(4.72f, Kind.Bubble, .10f, 1f); Add(4.99f, Kind.Bubble, .10f, 1f);
                Add(5.7f, Kind.Bubble, .25f, 1f); Add(5.84f, Kind.Thoughtful, .70f);
                Add(8.8f, Kind.Bubble, .7f);
                Hop(8.8f, .32f, true); Hop(9.2f, .3f, true);
                Add(10.2f, Kind.Bubble, .25f, 1f);
                Add(12.5f, Kind.Bubble, .30f, 1f); Add(12.64f, Kind.Resolve, .65f);
                return;
            }

            // After_Level2: "Park, wake up!" -> the garbage goes -> the stream and the fountain wake -> the park grows.
            // The first line is a light, happy call (AfterYipee), not the questioning "hmm" of the grey scenes.
            Add(.9f, Kind.Bubble, .75f, 1.08f); Add(1.04f, Kind.Cheer, .62f);
            Add(2.8f, Kind.Turn, .45f);
            Add(5.1f, Kind.Turn, .4f); Add(5.4f, Kind.Turn, .5f);
            Add(6.95f, Kind.Turn, .5f);
            Add(7.2f, Kind.Bubble, .7f);
            Add(7.6f, Kind.Turn, .4f);
            Add(8.7f, Kind.Turn, .4f); Add(9f, Kind.Turn, .6f); Add(9.3f, Kind.Turn, .4f);
            Add(11.5f, Kind.Bubble, .8f, 1.15f); Add(11.64f, Kind.Happy, .65f, 1.04f);

            Hop(2.85f, .34f); Hop(7f, .36f); Hop(7.6f, .36f);
            Hop(9.5f, .46f); Hop(10.15f, .46f); Hop(10.95f, .46f);
            Hop(7.25f, .32f, true); Hop(7.65f, .3f, true);
            Hop(9.65f, .36f, true); Hop(10.3f, .36f, true); Hop(11.05f, .34f, true);

            Add(5.4f, Kind.Grow, .80f, 1.00f); Add(8f, Kind.Grow, .96f, 1.08f); Add(10.4f, Kind.Grow, 1.12f, 1.16f);

            // Use the same distance-based start times as TownStory.LoadGarbage (TX 735, start 3.0, span 1.4).
            var places = Resources.Load<TextAsset>("After_Level2_Story/Park_Litter_Places");
            var times = new List<Vector2>();
            if (places != null)
            {
                foreach (var line in places.text.Split('\n'))
                {
                    var n = line.Trim().Split(' ');
                    if (n.Length < 6) continue;
                    float w, h, x, y;
                    if (!float.TryParse(n[2], NumberStyles.Float, CultureInfo.InvariantCulture, out w) ||
                        !float.TryParse(n[3], NumberStyles.Float, CultureInfo.InvariantCulture, out h) ||
                        !float.TryParse(n[4], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                        !float.TryParse(n[5], NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
                    x += w * .5f; y += h * .5f;
                    float dx = (x - 735f) / 1000f, dy = (y - 935f) / 420f;
                    times.Add(new Vector2(3f + 1.4f * Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy)) + .22f, Mathf.Clamp(dx, -.6f, .6f)));
                }
            }
            times.Sort((a, b) => a.x.CompareTo(b.x));
            float last = -1f;
            foreach (var at in times)
                if (at.x - last >= .10f)
                { Add(at.x, Kind.Vanish, .52f, 1.18f + (at.x - 3f) * .07f, at.y); last = at.x; }
        }

        // Before Level 2 walks into the park on grass, then reaches the stone path.
        // Use the same animation contact frames as the picture; TX = 735 for the park.
        void MakeWalkContacts()
        {
            walkContacts.Clear();
            int last = -1;
            for (float t = ArriveStory.WalkStart; t <= ArriveStory.WalkEnd; t += .002f)
            {
                int frame = ArriveStory.WalkFrameAt(t, 735f);
                if (frame != last && (frame == ArriveStory.WalkContactA || frame == ArriveStory.WalkContactB))
                    walkContacts.Add(t);
                last = frame;
            }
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
                case Kind.Thoughtful: source = voiceFx; clip = clips.beforeThought; break;
                case Kind.Resolve: source = voiceFx; clip = clips.beforeResolve; break;
                case Kind.Concern: source = voiceFx; clip = clips.concern; break;
                case Kind.Encourage: source = dialogueFx; clip = clips.encourage; break;
                case Kind.Happy: source = voiceFx; clip = clips.happy; break;
                case Kind.Vanish: source = trashPopFx; clip = clips.trashPop; break;
                case Kind.Grow: source = lifeBellsFx; clip = clips.lifeBells; break;
                default: source = clothFx; clip = clips.softStep; break;
            }
            if (clip == null) return;
            if (source == voiceFx || source == cheerFx || source == dialogueFx)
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
            clips = Resources.Load<ParkLevel2SoundBank>("ParkLevel2SoundBank");
            if (clips == null) { Debug.LogWarning("Level 2 story sound bank missing"); return; }

            wind = Source(clips.wind, true);
            fountain = Source(clips.fountain, true);
            splash = Source(clips.splash, false);
            birds = Source(clips.birds, true);
            childLaugh = Source(clips.childLaugh, false);
            leaves = Source(clips.leaves, true);
            feet = Source(clips.softStep, false);
            magic = Source(clips.magic, false);
            sparkle = Source(clips.sparkle, false);
            colorWhooshFx = Source(clips.colorWhoosh, false);
            trashPopFx = Source(clips.trashPop, false);
            lifeBellsFx = Source(clips.lifeBells, false);
            bark = Source(clips.bark, false);
            music = Source(after ? clips.afterMusic : clips.beforeMusic, true);

            jumpFx = Source(clips.jump, false);
            landingFx = Source(clips.softStep, false);
            bubbleFx = Source(clips.bubble, false);
            voiceFx = Source(clips.hmm, false);
            cheerFx = Source(clips.cheer, false);
            vanishFx = Source(clips.disappear, false);
            growthFx = Source(clips.grow, false);
            clothFx = Source(clips.softStep, false);
            dialogueFx = Source(clips.encourage, false);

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
            if (!ready || jumpFx == null || dialogueFx == null) Setup();
            if (clips == null) return;

            float fade = Ramp(t, -.2f, .6f) * (1f - Ramp(t, 13.7f, 14.5f));
            if (leaving >= 0f) fade *= 1f - Ramp(leaving, 0f, .32f);

            float woof = after ? 7.2f : 8.8f;
            // Make room for Ashi: ease down just before the bark, then restore gently.
            float barkFocus = Mathf.SmoothStep(0f, 1f, Ramp(t, woof - (after ? .12f : .16f), woof)) *
                (1f - Mathf.SmoothStep(0f, 1f, Ramp(t, woof + (after ? .8f : .98f), woof + (after ? 1.2f : 1.4f))));
            float otherFade = fade * Mathf.Lerp(1f, after ? .07f : .15f, barkFocus);

            // Grey park: hollow wind and dry leaves. Waking park: fountain, a little wind, birds and fresh leaves.
            Bed(wind, (after ? .07f * Ramp(t, 6.9f, 8.5f) : .16f) * otherFade);
            Bed(leaves, after ? .10f * Ramp(t, 6f, 8f) * otherFade : .05f * otherFade);
            Bed(fountain, after ? .22f * Ramp(t, 6.9f, 7.8f) * otherFade : 0f);
            Bed(birds, after ? .15f * Ramp(t, 7.8f, 10.5f) * otherFade : 0f);
            childLaugh.volume = .12f * otherFade;
            if (after && leaving < 0f)
            {
                if (Cross(t, 8.6f)) { childLaugh.pitch = 1f; Cue(childLaugh); }
                if (Cross(t, 11.0f)) { childLaugh.pitch = .96f; Cue(childLaugh); }
            }

            // Grass until the character reaches the stone path (x ≈ 491 at 2.36s), then stone steps.
            feet.volume = .30f * otherFade;
            if (!after)
            {
                AudioClip stepClip = t < 2.36f ? clips.softStep : clips.stoneStep;
                if (feet.clip != stepClip)
                {
                    if (feet.isPlaying) feet.Stop();
                    feet.clip = stepClip;
                }
            }
            if (!after && leaving < 0f)
                foreach (float at in walkContacts)
                    if (Cross(t, at))
                    { feet.pitch = Mathf.RoundToInt(at * 10f) % 2 == 0 ? 1f : .97f; Cue(feet); }
            if ((after || t >= 3.45f || leaving >= 0f) && feet.isPlaying) feet.Stop();

            bool speaking = t < voiceUntil;
            Bed(music, (after ? .19f : .18f) * (speaking ? .58f : 1f) * GameSettings.Music * otherFade);

            jumpFx.volume = .17f * otherFade; landingFx.volume = .25f * otherFade;
            bubbleFx.volume = .18f * otherFade; voiceFx.volume = .26f * otherFade;
            cheerFx.volume = .24f * otherFade;
            vanishFx.volume = .18f * otherFade; growthFx.volume = .10f * otherFade;
            clothFx.volume = .12f * otherFade;
            dialogueFx.volume = .18f * otherFade;

            if (leaving < 0f)
                foreach (var e in events)
                    if (Cross(t, e.time)) PlayEvent(e, t);

            magic.volume = .13f * otherFade; sparkle.volume = .18f * otherFade;
            colorWhooshFx.pitch = after ? 1f : .82f;
            colorWhooshFx.volume = (after ? .18f : .12f) * otherFade; trashPopFx.volume = .18f * otherFade;
            lifeBellsFx.volume = .24f * otherFade;
            splash.volume = .30f * otherFade;
            // After uses the same recording and fade window as the other after-stories, slightly louder.
            bark.volume = (after ? .54f : .34f) * fade *
                (1f - Ramp(t, woof + (after ? .45f : .82f), woof + (after ? .8f : 1.02f)));
            if (t >= woof + (after ? .8f : 1.02f) && bark.isPlaying) bark.Stop();

            if (leaving < 0f)
            {
                if (after && Cross(t, 2.8f)) Cue(magic);
                if (Cross(t, after ? 5.6f : 7.5f)) Cue(colorWhooshFx);
                if (after && Cross(t, 6.9f)) Cue(splash);
                if (Cross(t, woof)) Cue(bark);
            }

            if (leaving >= 0f && fade <= .0001f)
                foreach (var source in GetComponents<AudioSource>()) source.Stop();

            previous = t;
        }
    }
}
