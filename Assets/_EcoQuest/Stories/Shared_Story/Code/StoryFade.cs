using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // A black page that stays while the next scene opens and then fades away.
    // Used at the end of the story, so Home appears softly out of the black.
    public class StoryFade : MonoBehaviour
    {
        const float FadeTime = 0.9f;
        Image black;

        // fadeIn: seconds until the screen is black (0 = it is black already)
        public static void OpenFromBlack(string scene, float fadeIn = 0f)
        {
            var go = new GameObject("StoryFade", typeof(RectTransform));
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6000;                      // above everything, also the new-player guide
            go.AddComponent<GraphicRaycaster>();             // no clicks while it is black
            var cover = new GameObject("Black", typeof(RectTransform), typeof(Image));
            cover.transform.SetParent(go.transform, false);
            var image = cover.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, fadeIn > 0f ? 0f : 1f);
            var rt = image.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var fade = go.AddComponent<StoryFade>();
            fade.black = image;
            fade.StartCoroutine(fade.Run(scene, fadeIn));
        }

        IEnumerator Run(string scene, float fadeIn)
        {
            for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
            {
                black.color = new Color(0f, 0f, 0f, t / fadeIn);
                yield return null;
            }
            black.color = Color.black;
            yield return SceneManager.LoadSceneAsync(scene);
            yield return null;
            yield return null;
            for (float t = 0f; t < FadeTime; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
            {
                black.color = new Color(0f, 0f, 0f, 1f - t / FadeTime);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
