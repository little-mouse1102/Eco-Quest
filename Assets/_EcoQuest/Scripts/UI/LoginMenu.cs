using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Login screen menu: waits for the title animation to finish,
    // then pops in the Register and Log in buttons one by one.
    public class LoginMenu : MonoBehaviour
    {
        public TitleReveal title;            // the title animation to wait for
        public Button registerButton;
        public Button loginButton;
        public float popTime = 0.35f;        // how long each button takes to pop in
        public float popGap = 0.12f;         // small gap between the two buttons
        public AudioClip clickSound;

        AudioSource audioSource;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            Hide(registerButton);
            Hide(loginButton);
        }

        void Start()
        {
            if (registerButton != null) registerButton.onClick.AddListener(OnRegister);
            if (loginButton != null) loginButton.onClick.AddListener(OnLogin);
            StartCoroutine(ShowWhenTitleDone());
        }

        IEnumerator ShowWhenTitleDone()
        {
            while (title != null && !title.Finished) yield return null;
            StartCoroutine(PopIn(registerButton));
            yield return new WaitForSeconds(popGap);
            StartCoroutine(PopIn(loginButton));
        }

        void Hide(Button b)
        {
            if (b == null) return;
            b.transform.localScale = Vector3.zero;
            b.interactable = false;
        }

        IEnumerator PopIn(Button b)
        {
            if (b == null) yield break;
            for (float t = 0; t < popTime; t += Time.deltaTime)
            {
                float k = t / popTime;
                float s = 1f + 2.7f * Mathf.Pow(k - 1f, 3) + 1.7f * Mathf.Pow(k - 1f, 2);   // small overshoot, then settle
                b.transform.localScale = Vector3.one * s;
                yield return null;
            }
            b.transform.localScale = Vector3.one;
            b.interactable = true;
        }

        void OnRegister()
        {
            PlayClick();
            Debug.Log("Register clicked. The register panel will open here.");
        }

        void OnLogin()
        {
            PlayClick();
            Debug.Log("Log in clicked. The log in panel will open here.");
        }

        void PlayClick()
        {
            if (clickSound != null) audioSource.PlayOneShot(clickSound);
        }
    }
}
