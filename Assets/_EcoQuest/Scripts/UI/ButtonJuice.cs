using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // Makes a button feel alive: it grows a little when the mouse is over it
    // and squashes down when pressed. Put it on the button; it scales the child picture ("art").
    public class ButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public RectTransform art;          // the button picture (child)
        public float hoverScale = 1.08f;
        public float pressScale = 0.92f;
        public float speed = 14f;          // how fast it moves to the new size
        public AudioClip hoverSound;

        bool over, down;
        Button button;
        AudioSource audioSource;

        void Awake()
        {
            button = GetComponent<Button>();
            if (hoverSound != null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
        }

        void Update()
        {
            if (art == null) return;
            bool active = button == null || button.interactable;
            float target = !active ? 1f : down ? pressScale : over ? hoverScale : 1f;
            float s = Mathf.Lerp(art.localScale.x, target, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
            art.localScale = new Vector3(s, s, 1f);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            over = true;
            if (audioSource != null && (button == null || button.interactable)) audioSource.PlayOneShot(hoverSound, 0.5f);
        }
        public void OnPointerExit(PointerEventData e) { over = false; down = false; }
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { down = false; }
    }
}
