using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Makes every clickable uGUI button grow a little when the mouse is over it, the same way as the
    // Login / Register buttons, the settings gear and the "?" button (ButtonJuice).
    // A small scanner stays alive across scenes and adds ButtonJuice to buttons that do not have it yet
    // (this also catches buttons in panels that are built at run time, like Profile / Garbage Book / Help).
    // Decorative blocker buttons (Dim / Shade / the big panel backgrounds) are left alone.
    // The Victory page's animated buttons get their hover enlargement after the intro finishes,
    // so the hover scale cannot fight the intro scale animation.
    public static class ButtonHoverBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Object.FindObjectOfType<ButtonHoverScanner>() != null) return;
            var go = new GameObject("ButtonHoverScanner");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<ButtonHoverScanner>();
        }
    }

    public class ButtonHoverScanner : MonoBehaviour
    {
        float nextScan;

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.35f;
            Scan();
        }

        void Scan()
        {
            var buttons = FindObjectsOfType<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b == null) continue;
                EnsureClickSound(b);
                var existing = b.GetComponent<ButtonJuice>();
                if (existing != null)
                {
                    if (existing.art == null) existing.art = PickArt(b);
                    continue;
                }
                if (b.targetGraphic == null) continue;
                if (b.transition == Selectable.Transition.None) continue;      // click blocker / decorative layer
                var victory = b.GetComponentInParent<VictoryScene>();
                if (victory != null && !victory.ButtonsReady) continue;        // wait for its intro scale animation
                string n = b.name.ToLowerInvariant();
                if (n == "dim" || n == "shade" || n == "panel" || n == "card" || n == "background" || n == "blocker") continue;
                var rt = b.transform as RectTransform;
                if (rt == null) continue;
                if (rt.rect.width >= 900f && rt.rect.height >= 500f) continue;  // full-screen taps
                var juice = b.gameObject.AddComponent<ButtonJuice>();
                juice.art = PickArt(b);
            }
        }

        static void EnsureClickSound(Button b)
        {
            if (b.GetComponent<UiMouseClickSound>() != null) return;
            if (b.GetComponent<UiButtonClickSound>() != null) return;
            if (b.transition == Selectable.Transition.None) return;   // click blocker / panel background
            string n = b.name.ToLowerInvariant();
            if (n == "dim" || n == "shade" || n == "panel" || n == "card" || n == "background" || n == "blocker") return;
            var rt = b.transform as RectTransform;
            if (rt != null && rt.rect.width >= 900f && rt.rect.height >= 500f) return;   // full-screen tap
            b.gameObject.AddComponent<UiButtonClickSound>();
        }

        static RectTransform PickArt(Button b)
        {
            // same structure as the Login buttons: the picture lives on a child called "Art";
            // avatar cells scale their round face ("Mask") inside the ring
            var art = b.transform.Find("Art") as RectTransform;
            if (art == null) art = b.transform.Find("Mask") as RectTransform;
            if (art == null) art = b.transform as RectTransform;
            return art;
        }
    }
}
