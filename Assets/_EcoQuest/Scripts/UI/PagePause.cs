using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // While Settings or Help is open, everything on the page behind it stands still, and then goes on from the same place.
    // The pages use Delta, Now and Wait from here instead of the unscaled time of Unity, because that time never stops.
    public static class PagePause
    {
        static readonly HashSet<Object> holders = new HashSet<Object>();      // the open panels
        static float stoppedAt, lost, scaleBefore = 1f;

        public static bool On { get { return holders.Count > 0; } }
        public static float Delta { get { return On ? 0f : Time.unscaledDeltaTime; } }
        public static float Now { get { return On ? stoppedAt : Time.unscaledTime - lost; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            holders.Clear();
            lost = 0f;
        }

        // a panel opens (on) or closes. It may be called in every frame.
        public static void Hold(Object panel, bool on)
        {
            if (on)
            {
                float now = Now;
                if (!holders.Add(panel) || holders.Count > 1) return;
                stoppedAt = now;
                scaleBefore = Time.timeScale;
                Time.timeScale = 0f;
                return;
            }
            if (!holders.Remove(panel) || holders.Count > 0) return;
            lost = Time.unscaledTime - stoppedAt;
            if (Time.timeScale == 0f) Time.timeScale = scaleBefore;          // a level sets its own time again
        }

        // the same as WaitForSecondsRealtime, but it waits longer while a panel is open
        public static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Delta) yield return null;
        }
    }
}
