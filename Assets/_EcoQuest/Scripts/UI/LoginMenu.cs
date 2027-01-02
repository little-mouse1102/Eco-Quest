using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Login screen menu. Waits for the title animation, then:
    //   - if a player ticked "Remember me" last time: shows "Welcome back, name!" with Start and Switch account
    //   - otherwise: pops in the Register and Log in buttons
    public class LoginMenu : MonoBehaviour
    {
        public TitleReveal title;            // the title animation to wait for
        public Button registerButton;
        public Button loginButton;
        public float popTime = 0.35f;        // how long each button takes to pop in
        public float popGap = 0.12f;         // small gap between the two buttons
        public AudioClip clickSound;
        public RegisterPanel registerPanel;  // opens when Register is clicked
        public RegisterPanel loginPanel;     // opens when Log in is clicked
        public Text welcomeText;             // "Welcome, name!" / "Welcome back, name!"
        public Button startButton;           // goes into the game
        public Button switchButton;          // "Switch account": log out, back to Register / Log in
        public string nextScene = "Home";

        AudioSource audioSource;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            Hide(registerButton);
            Hide(loginButton);
            Hide(startButton);
            Hide(switchButton);
            if (welcomeText != null) welcomeText.gameObject.SetActive(false);
        }

        void Start()
        {
            if (registerButton != null) registerButton.onClick.AddListener(OnRegister);
            if (loginButton != null) loginButton.onClick.AddListener(OnLogin);
            if (startButton != null) startButton.onClick.AddListener(OnStart);
            if (switchButton != null) switchButton.onClick.AddListener(OnSwitch);
            if (registerPanel != null) registerPanel.Registered += name => ShowWelcome("Welcome, " + name + "!");
            if (loginPanel != null) loginPanel.Registered += name => ShowWelcome("Welcome back, " + name + "!");
            _ = ShowWhenTitleDoneAsync();
        }

        async Task ShowWhenTitleDoneAsync()
        {
            try
            {
                while (title != null && !title.Finished) await Task.Yield();
                if (await AccountManager.ContinueRememberedAsync())
                {
                    ShowWelcome("Welcome back, " + AccountManager.CurrentUser + "!");
                    return;
                }
            }
            catch (Exception e) { Debug.LogWarning("Auto-login failed: " + e.Message); }
            ShowChoice();
        }

        void ShowChoice()
        {
            FindObjectOfType<SettingsPanel>()?.SetLoginActions(false);
            if (welcomeText != null) welcomeText.gameObject.SetActive(false);
            Hide(startButton);
            Hide(switchButton);
            StartCoroutine(PopPair(registerButton, loginButton));
        }

        void ShowWelcome(string message)
        {
            FindObjectOfType<SettingsPanel>()?.SetLoginActions(true);
            Hide(registerButton);
            Hide(loginButton);
            if (welcomeText != null)
            {
                welcomeText.text = message;
                welcomeText.gameObject.SetActive(true);
            }
            StartCoroutine(PopPair(startButton, switchButton));
        }

        IEnumerator PopPair(Button a, Button b)
        {
            StartCoroutine(PopIn(a));
            yield return new WaitForSeconds(popGap);
            StartCoroutine(PopIn(b));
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
            if (registerPanel != null) registerPanel.Open();
        }

        void OnLogin()
        {
            if (loginPanel != null) loginPanel.Open();
        }

        void OnStart()
        {
            // a new account sees the story once; it opens Home by itself when it ends
            if (StoryDirector.ShouldPlay()) SceneManager.LoadScene(StoryDirector.SceneName);
            else LoadingScreen.Load(nextScene);
        }

        void OnSwitch()
        {
            AccountManager.LogOut();
            ShowChoice();
        }
    }
}
