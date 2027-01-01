using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // The account panel, used two ways:
    //   Register (loginMode off): makes a new account.   Log in (loginMode on): checks name and password.
    // It has a name box, a password box with an eye button, a "Remember me" box,
    // a red error line, the main button and a close (X) button.
    public class RegisterPanel : MonoBehaviour
    {
        public GameObject dim;               // dark see-through layer behind the panel
        public RectTransform panel;          // the board that pops in
        public InputField nameField;
        public InputField passwordField;
        public Button eyeButton;
        public Image eyeImage;
        public Sprite eyeOpen;               // shown while the password can be read
        public Sprite eyeClosed;             // shown while the password is hidden
        public Toggle rememberToggle;        // "Remember me"
        public bool loginMode;               // off = Register panel, on = Log in panel
        public RectTransform savedList;      // Log in only: drop-down of remembered players under the name box
        public Text errorText;
        public Button createButton;
        public Button closeButton;
        public int minPasswordLength = 8;
        public float popTime = 0.25f;
        public AudioClip clickSound;
        public AudioClip errorSound;

        public event Action<string> Registered;   // tells the menu the player's name (after register or log in)

        AudioSource audioSource;
        bool showPassword;
        bool busy;

        const string Filler = "********";    // shown in the password box for a remembered player
        bool usingSaved;                     // true while a remembered player is picked and not changed
        string savedName = "";
        string listFor;                      // the name text the drop-down was last built for

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            if (eyeButton != null) eyeButton.onClick.AddListener(ToggleEye);
            if (createButton != null) createButton.onClick.AddListener(OnCreate);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (nameField != null) nameField.onValueChanged.AddListener(OnNameChanged);
            if (passwordField != null) passwordField.onValueChanged.AddListener(OnPasswordChanged);
            if (savedList != null) savedList.gameObject.SetActive(false);
            SetVisible(false);
        }

        public void Open()
        {
            nameField.text = "";
            passwordField.text = "";
            showPassword = false;
            ApplyEye();
            if (rememberToggle != null) rememberToggle.isOn = true;
            usingSaved = false;
            SetEyeVisible(true);
            listFor = null;
            if (savedList != null) savedList.gameObject.SetActive(false);
            ClearError();
            SetVisible(true);
            StopAllCoroutines();
            StartCoroutine(Pop(true));
            nameField.Select();
            nameField.ActivateInputField();
        }

        public void Close()
        {
            StopAllCoroutines();
            StartCoroutine(Pop(false));
        }

        void Update()
        {
            if (!panel.gameObject.activeSelf) return;
            if (loginMode && savedList != null) UpdateSavedList();
            // Tab jumps between the two boxes, Enter presses Create, Esc closes
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                InputField next = nameField.isFocused ? passwordField : nameField;
                next.Select();
                next.ActivateInputField();
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) OnCreate();
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        void ToggleEye()
        {
            showPassword = !showPassword;
            ApplyEye();
        }

        void ApplyEye()
        {
            passwordField.contentType = showPassword ? InputField.ContentType.Standard : InputField.ContentType.Password;
            passwordField.ForceLabelUpdate();
            if (eyeImage != null) eyeImage.sprite = showPassword ? eyeOpen : eyeClosed;
        }

        async void OnCreate()
        {
            string name = nameField.text.Trim();
            string pw = passwordField.text;

            if (name.Length == 0) { ShowError("Please type your name"); return; }
            if (pw.Length == 0) { ShowError(loginMode ? "Please type your password" : "Please type a password"); return; }
            if (!loginMode && pw.Length < minPasswordLength) { ShowError("Password must be at least " + minPasswordLength + " characters"); return; }

            if (busy) return;
            busy = true;
            if (createButton != null) createButton.interactable = false;

            AuthStatus status;
            try
            {
                if (loginMode)
                    status = usingSaved ? await AccountManager.LogInRememberedAsync(name) : await AccountManager.LogInAsync(name, pw);
                else
                    status = await AccountManager.RegisterAsync(name, pw);
            }
            catch (Exception e)
            {
                Debug.LogError("Account request failed: " + e.Message);
                status = AuthStatus.NetworkError;
            }

            busy = false;
            if (createButton != null) createButton.interactable = true;

            if (status != AuthStatus.Success)
            {
                ShowError(MessageFor(status));
                return;
            }

            AccountManager.SetRemember(rememberToggle != null && rememberToggle.isOn);   // no box = not remembered

            StopAllCoroutines();
            StartCoroutine(Pop(false));
            Registered?.Invoke(AccountManager.CurrentUser);
        }

        string MessageFor(AuthStatus status)
        {
            switch (status)
            {
                case AuthStatus.NameTaken: return "This name is already used";
                case AuthStatus.WrongCredentials: return "Name or password is wrong";
                case AuthStatus.NetworkError: return "Can't reach the server. Check your connection.";
                case AuthStatus.NotConfigured: return "Cloud sign-in is not set up yet.";
                case AuthStatus.InvalidTitle: return "Cloud is not set up - check the Title ID in PlayFabConfig.cs.";
                default: return loginMode ? "Could not log in. Try again." : "Could not create the account. Try again.";
            }
        }

        void OnNameChanged(string text)
        {
            ClearError();
            if (usingSaved && text.Trim() != savedName)
            {
                usingSaved = false;
                passwordField.text = "";      // the saved password belongs to the old name
                SetEyeVisible(true);
            }
        }

        void OnPasswordChanged(string text)
        {
            ClearError();
            if (usingSaved && text != Filler)
            {
                usingSaved = false;           // the player typed their own password
                SetEyeVisible(true);
            }
        }

        // Drop-down list of remembered players: shown while the name box is clicked
        void UpdateSavedList()
        {
            bool over = savedList.gameObject.activeSelf &&
                        RectTransformUtility.RectangleContainsScreenPoint(savedList, Input.mousePosition, null);
            List<string> names = usingSaved ? new List<string>() : AccountManager.RememberedNames(nameField.text);
            if (names.Count > 4) names.RemoveRange(4, names.Count - 4);
            bool show = (nameField.isFocused || over) && names.Count > 0;
            if (show && listFor != nameField.text) BuildSavedList(names);
            if (savedList.gameObject.activeSelf != show) savedList.gameObject.SetActive(show);
        }

        void BuildSavedList(List<string> names)
        {
            listFor = nameField.text;
            for (int i = savedList.childCount - 1; i >= 0; i--) Destroy(savedList.GetChild(i).gameObject);
            Font font = nameField.textComponent.font;
            float y = -12f;
            foreach (string n in names)
            {
                var item = new GameObject(n, typeof(RectTransform), typeof(Image), typeof(Button));
                item.transform.SetParent(savedList, false);
                var rt = (RectTransform)item.transform;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(-30f, 54f);
                rt.anchoredPosition = new Vector2(0f, y);
                y -= 56f;
                var b = item.GetComponent<Button>();
                var c = b.colors;
                c.normalColor = new Color(1f, 1f, 1f, 0f);                 // see-through until the mouse is on it
                c.highlightedColor = new Color(0.80f, 0.93f, 0.72f, 1f);   // light green
                c.pressedColor = new Color(0.68f, 0.86f, 0.58f, 1f);
                c.selectedColor = c.normalColor;
                b.colors = c;

                var label = new GameObject("Text", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(item.transform, false);
                var lrt = (RectTransform)label.transform;
                lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(26f, 0f); lrt.offsetMax = Vector2.zero;
                var t = label.GetComponent<Text>();
                t.font = font; t.fontSize = 30; t.color = nameField.textComponent.color;
                t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false;
                t.text = n;

                string picked = n;
                b.onClick.AddListener(() => PickSaved(picked));
            }
            savedList.sizeDelta = new Vector2(savedList.sizeDelta.x, 24f + names.Count * 56f);
        }

        void PickSaved(string n)
        {
            savedName = n;
            nameField.text = n;
            passwordField.text = Filler;
            usingSaved = true;              // set after the texts, so the change listeners keep it
            showPassword = false;
            ApplyEye();
            SetEyeVisible(false);           // a saved password is never shown (only a hash is kept)
            if (rememberToggle != null) rememberToggle.isOn = true;
            savedList.gameObject.SetActive(false);
            passwordField.Select();
        }

        void SetEyeVisible(bool on)
        {
            if (eyeButton != null) eyeButton.gameObject.SetActive(on);
        }

        void ShowError(string message)
        {
            if (errorText != null) errorText.text = message;
            Play(errorSound);
            StartCoroutine(Shake());
        }

        void ClearError()
        {
            if (errorText != null) errorText.text = "";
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

        IEnumerator Shake()
        {
            Vector2 start = panel.anchoredPosition;
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                panel.anchoredPosition = start + new Vector2(Mathf.Sin(t * 60f) * 12f * (1f - t / 0.3f), 0f);
                yield return null;
            }
            panel.anchoredPosition = start;
        }

        void Play(AudioClip clip)
        {
            if (clip != null) audioSource.PlayOneShot(clip);
        }
    }
}
