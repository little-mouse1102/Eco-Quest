using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Adds one shared click sound to a uGUI Button. ButtonHoverScanner attaches this to every
    // normal UI button, including buttons created at run time.
    public class UiButtonClickSound : MonoBehaviour
    {
        static AudioSource source;
        static AudioSource mapSource;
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

        // Shared 2D player, also usable from the in-level IMGUI buttons.
        public static void Play()
        {
            if (source == null)
            {
                var go = new GameObject("UI Button Click Audio");
                DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = .55f;
            }
            if (source.clip == null) source.clip = Resources.Load<AudioClip>("ButtonClick");
            if (source.clip != null) source.PlayOneShot(source.clip);
        }

        // The four level objects on the Map keep their previous click sound.
        public static void PlayMapLevel()
        {
            if (mapSource == null)
            {
                var go = new GameObject("Map Level Click Audio");
                DontDestroyOnLoad(go);
                mapSource = go.AddComponent<AudioSource>();
                mapSource.playOnAwake = false;
                mapSource.spatialBlend = 0f;
                mapSource.volume = .55f;
            }
            if (mapSource.clip == null) mapSource.clip = Resources.Load<AudioClip>("MapLevelClick");
            if (mapSource.clip != null) mapSource.PlayOneShot(mapSource.clip);
        }
    }
}
