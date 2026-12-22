using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The softer mouse click used for the three Home tutorial icons:
    // avatar / profile, achievements, garbage book.
    public class UiMouseClickSound : MonoBehaviour
    {
        static AudioSource source;
        Button button;

        void Awake()
        {
            button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(Play);
        }

        void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(Play);
        }

        public static void Play()
        {
            if (source == null)
            {
                var go = new GameObject("Home Icon Mouse Click Audio");
                DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = .62f;
            }
            if (source.clip == null) source.clip = Resources.Load<AudioClip>("TutorialClick");
            if (source.clip != null) source.PlayOneShot(source.clip);
        }
    }
}
