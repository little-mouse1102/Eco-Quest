using UnityEngine;
using System.Collections.Generic;
using System.Globalization;
namespace EcoQuest
{
    // Only the two Level 1 story directors install this component.
    // The story's own clock drives every cue, including fade-out when Skip is pressed.
    public sealed class TownLevel1Sound : MonoBehaviour
    {
        public bool after;
        TownLevel1SoundBank clips;
        AudioSource birds, leaves, feet, magic, sparkle, bark, music;
        AudioSource colorWhooshFx, trashPopFx, lifeBellsFx;
        float previous = -10f;
        bool ready;
        AudioSource jumpFx, landingFx, bubbleFx, voiceFx, vanishFx, growthFx, clothFx;
        float voiceUntil = -1f;
        int triggeredCues;
        enum Kind { Jump, Land, Bubble, Hmm, Oh, Vanish, Grow, Turn }
        struct Event
        {
            public float time, gain, pitch, pan; public Kind kind;
            public Event(float t, Kind k, float g=1f, float p=1f, float stereo=0f)
            { time=t; kind=k; gain=g; pitch=p; pan=stereo; }
        }
        readonly List<Event> events = new List<Event>();
        readonly List<float> walkContacts = new List<float>();
        void Add(float time, Kind kind, float gain=1f, float pitch=1f, float pan=0f)
        { events.Add(new Event(time, kind, gain, pitch, pan)); }
        void Jump(float time, float duration, bool dog=false)
        {
            if (dog) Add(time, Kind.Jump, .32f, 1.18f, .12f);
            Add(time+duration, Kind.Land, dog ? .28f : .56f, dog ? 1.1f : .94f, dog ? .12f : -.04f);
        }
        void MakeEvents()
        {
            if (!after)
            {
                Add(3.72f,Kind.Turn,.6f);
                Add(4.3f,Kind.Bubble,.7f); Add(4.44f,Kind.Hmm);
                Add(4.72f,Kind.Bubble,.35f,1.05f); Add(4.99f,Kind.Bubble,.35f,1.1f);
                Add(5.7f,Kind.Bubble); Add(8.8f,Kind.Bubble,.7f);
                Jump(8.8f,.32f,true); Jump(9.2f,.3f,true);
                Add(10.2f,Kind.Bubble); Add(12.5f,Kind.Bubble,1f,1.08f);
                return;
            }
            Add(.9f,Kind.Bubble); Add(1.04f,Kind.Oh,.65f);
            Add(2.8f,Kind.Turn,.45f); Add(5.3f,Kind.Turn,.4f); Add(5.5f,Kind.Turn,.5f);
            Add(6.3f,Kind.Bubble,.7f); Add(7.6f,Kind.Turn,.4f); Add(8f,Kind.Turn,.6f);
            Add(8.15f,Kind.Turn,.25f,1.1f); Add(8.3f,Kind.Turn,.4f);
            Add(10.9f,Kind.Bubble,1f,1.08f);
            Jump(2.85f,.34f); Jump(5.55f,.36f); Jump(6.15f,.36f);
            Jump(8.5f,.46f); Jump(9.15f,.46f); Jump(9.95f,.46f);
            Jump(6.35f,.32f,true); Jump(6.75f,.3f,true); Jump(8.65f,.36f,true);
            Jump(9.3f,.36f,true); Jump(10.05f,.34f,true);
            Add(7.5f,Kind.Grow,.8f); Add(9f,Kind.Grow,.98f,1.10f);
            // Use the same distance-based start times as TownStory.LoadGarbage.
            var places=Resources.Load<TextAsset>("After_Level1_Story/Town_Litter_Places");
            var times=new List<Vector2>();
            if(places!=null) foreach(var line in places.text.Split('\n'))
            {
                var n=line.Trim().Split(' '); if(n.Length<6)continue;
                float w,h,x,y;
                if(!float.TryParse(n[2],NumberStyles.Float,CultureInfo.InvariantCulture,out w) ||
                   !float.TryParse(n[3],NumberStyles.Float,CultureInfo.InvariantCulture,out h) ||
                   !float.TryParse(n[4],NumberStyles.Float,CultureInfo.InvariantCulture,out x) ||
                   !float.TryParse(n[5],NumberStyles.Float,CultureInfo.InvariantCulture,out y))continue;
                x+=w*.5f; y+=h*.5f;
                float dx=(x-915f)/1000f,dy=(y-935f)/420f;
                times.Add(new Vector2(3f+1.6f*Mathf.Clamp01(Mathf.Sqrt(dx*dx+dy*dy))+.22f,Mathf.Clamp(dx,-.6f,.6f)));
            }
            times.Sort((a,b)=>a.x.CompareTo(b.x));
            float last=-1f;
            foreach(var at in times) if(at.x-last>=.10f)
            { Add(at.x,Kind.Vanish,.52f,1.18f+(at.x-3f)*.07f,at.y); last=at.x; }
        }
        // Find the exact moments the walk picture enters its two contact frames (3 and 9).
        // This uses the same frame function as ArriveStory.Draw, so the feet audio cannot drift.
        void MakeWalkContacts()
        {
            walkContacts.Clear();
            int last = -1;
            for (float t = ArriveStory.WalkStart; t <= ArriveStory.WalkEnd; t += .002f)
            {
                int frame = ArriveStory.WalkFrameAt(t);
                if (frame != last && (frame == ArriveStory.WalkContactA || frame == ArriveStory.WalkContactB))
                    walkContacts.Add(t);
                last = frame;
            }
        }
        void PlayEvent(Event e,float t)
        {
            AudioSource source; AudioClip clip;
            switch(e.kind)
            {
                case Kind.Jump: source=jumpFx;clip=clips.jump;break;
                case Kind.Land: source=landingFx;clip=clips.softStep;break;
                case Kind.Bubble: source=bubbleFx;clip=clips.bubble;break;
                case Kind.Hmm: source=voiceFx;clip=clips.hmm;break;
                case Kind.Oh: source=voiceFx;clip=clips.oh;break;
                case Kind.Vanish: source=trashPopFx;clip=clips.trashPop;break;
                case Kind.Grow: source=lifeBellsFx;clip=clips.lifeBells;break;
                default: source=clothFx;clip=clips.softStep;break;
            }
            if(clip==null)return;
            if(source==voiceFx) { source.Stop(); voiceUntil=t+clip.length/Mathf.Max(.01f,Mathf.Abs(e.pitch)); }
            source.pitch=e.pitch;source.panStereo=e.pan;source.PlayOneShot(clip,e.gain);triggeredCues++;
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
            foreach(var old in GetComponents<AudioSource>()) { old.Stop(); Destroy(old); }
            events.Clear();
            ready = true;
            clips = Resources.Load<TownLevel1SoundBank>("TownLevel1SoundBank");
            if (clips == null) { Debug.LogWarning("Level 1 story sound bank missing"); return; }
            birds = Source(clips.birds, true); leaves = Source(clips.leaves, true);
            feet = Source(after ? clips.softStep : (clips.stoneStep != null ? clips.stoneStep : clips.softStep), false);
            magic = Source(clips.magic, false);
            sparkle = Source(clips.sparkle, false); bark = Source(clips.bark, false);
            colorWhooshFx = Source(clips.colorWhoosh, false); trashPopFx = Source(clips.trashPop, false);
            lifeBellsFx = Source(clips.lifeBells, false);
            music = Source(after ? clips.afterMusic : clips.beforeMusic, true);
            jumpFx=Source(clips.jump,false); landingFx=Source(clips.softStep,false);
            bubbleFx=Source(clips.bubble,false); voiceFx=Source(clips.hmm,false);
            vanishFx=Source(clips.disappear,false); growthFx=Source(clips.grow,false); clothFx=Source(clips.softStep,false);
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
        static void Cue(AudioSource s) { if(s.clip != null) s.Play(); }
        public void Tick(float t, float leaving)
        {
            if (!ready || jumpFx == null) Setup();
            if (clips == null) return;
            float fade = Ramp(t, -.2f, .6f) * (1f - Ramp(t, 13.9f, 14.7f));
            if (leaving >= 0f) fade *= 1f - Ramp(leaving, 0f, .32f);
            float woof = after ? 6.3f : 8.8f;
            // Make room for Ashi: ease down just before the bark, then restore gently.
            float barkFocus = Mathf.SmoothStep(0f,1f,Ramp(t,woof-.12f,woof)) *
                (1f-Mathf.SmoothStep(0f,1f,Ramp(t,woof+.8f,woof+1.2f)));
            float otherFade = fade * Mathf.Lerp(1f,.25f,barkFocus);
            // Grey town: sparse breeze; restored town: birds return with the trees.
            Bed(birds, after ? .15f * Ramp(t, 7.8f, 10.5f) * otherFade : 0f);
            Bed(leaves, (after ? .10f * Ramp(t, 7.5f, 9.8f) : .045f) * otherFade);
            // Individual, normalized foley hits follow the visible walk-in; no trailing loop.
            feet.volume = .30f * otherFade;
            if (!after && leaving < 0f)
                foreach (float at in walkContacts)
                    if (Cross(t, at))
                    { feet.pitch = Mathf.RoundToInt(at * 10f) % 2 == 0 ? 1f : .97f; Cue(feet); }
            if ((after || t >= 3.45f || leaving >= 0f) && feet.isPlaying) feet.Stop();
            bool speaking=t<voiceUntil;
            Bed(music, (after ? .19f : .18f) * (speaking ? .58f : 1f) * GameSettings.Music * otherFade);
            jumpFx.volume=.17f*otherFade;landingFx.volume=.25f*otherFade;
            bubbleFx.volume=.18f*otherFade;voiceFx.volume=.26f*otherFade;
            vanishFx.volume=.18f*otherFade;growthFx.volume=.10f*otherFade;clothFx.volume=.12f*otherFade;
            if(leaving<0f) foreach(var e in events) if(Cross(t,e.time)) PlayEvent(e,t);
            magic.volume = .13f * otherFade; sparkle.volume = .18f * otherFade;
            colorWhooshFx.pitch = after ? 1f : .82f;
            colorWhooshFx.volume = (after ? .18f : .12f) * otherFade; trashPopFx.volume = .18f * otherFade;
            lifeBellsFx.volume = .24f * otherFade;
            bark.volume = .20f * fade * (1f - Ramp(t, woof + .45f, woof + .8f));
            if (leaving < 0f)
            {
                if (after && Cross(t, 2.8f)) Cue(magic);
                if (Cross(t, after ? 5.7f : 7.5f)) Cue(colorWhooshFx);
                if (Cross(t, woof)) Cue(bark);
            }
            if(leaving>=0f && fade<=.0001f)
                foreach(var source in GetComponents<AudioSource>()) source.Stop();
            previous = t;
        }
    }
}
