using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The "?" help panel on the login screen: About (game and team) and Contact Us (support email).
    public class HelpPanel : MonoBehaviour
    {
        public Button helpButton;            // the round "?" button
        public GameObject dim;               // dark see-through layer behind the panel
        public RectTransform panel;
        public Button closeButton;
        public Button emailButton;           // opens the player's email app
        public Text emailText;               // shows the address on the panel
        public string supportEmail = "ecoquest.game@gmail.com";
        public string emailSubject = "Eco Quest problem";
        public float popTime = 0.25f;
        public AudioClip clickSound;

        AudioSource audioSource;
        float timeBefore = 1f;
        bool paused;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            if (helpButton != null) helpButton.onClick.AddListener(Open);
            // the red "?" button only stays on the Login and Ending pages
            if (helpButton != null)
            {
                string scene = gameObject.scene.name;
                helpButton.gameObject.SetActive(scene == "Login" || scene == "Ending");
            }
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (emailButton != null) emailButton.onClick.AddListener(SendEmail);
            if (emailText != null) emailText.text = supportEmail;
            SetVisible(false);
        }

        void Update()
        {
            if (panel.gameObject.activeSelf && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        public void Open()
        {
            Play();
            transform.SetAsLastSibling();    // draw above every other UI element (e.g. the Map button)
            Pause(true);                     // everything behind the panel stops
            StopAllCoroutines();
            StartCoroutine(Pop(true));
        }

        public void Close()
        {
            Play();
            Pause(false);                    // and carries on from where it stopped
            StopAllCoroutines();
            StartCoroutine(Pop(false));
        }

        void Pause(bool on)
        {
            if (on && !paused) { timeBefore = Time.timeScale; Time.timeScale = 0f; paused = true; }
            else if (!on && paused) { Time.timeScale = timeBefore; paused = false; }
        }

        void OnDisable()
        {
            Pause(false);                    // never leave the game frozen
        }

        void SendEmail()
        {
            Play();
            Application.OpenURL("mailto:" + supportEmail + "?subject=" + Uri.EscapeDataString(emailSubject));
        }

        void SetVisible(bool on)
        {
            if (dim != null) dim.SetActive(on);
            panel.gameObject.SetActive(on);
        }

        IEnumerator Pop(bool opening)
        {
            SetVisible(true);
            for (float t = 0; t < popTime; t += Time.unscaledDeltaTime)
            {
                float k = t / popTime;
                float s = opening ? 1f + 2.7f * Mathf.Pow(k - 1f, 3) + 1.7f * Mathf.Pow(k - 1f, 2) : 1f - k * k;
                panel.localScale = Vector3.one * Mathf.Max(0f, s);
                yield return null;
            }
            panel.localScale = opening ? Vector3.one : Vector3.zero;
            if (!opening) SetVisible(false);
        }

        void Play()
        {
            if (clickSound != null) audioSource.PlayOneShot(clickSound);
        }
    }
}
