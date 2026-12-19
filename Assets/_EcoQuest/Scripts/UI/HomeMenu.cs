using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // Home page after login: shows the player's name and the main buttons.
    // The profile, Garbage Book and Achievements panels are added in later steps.
    public class HomeMenu : MonoBehaviour
    {
        public Text nameText;
        public Text initialText;          // first letter of the name, shown until real avatar pictures are added
        public Button profileButton;
        public Button codexButton;
        public Button achievementButton;
        public Button mapButton;
        public CodexBook codexBook;       // the open-book Garbage Book panel
        public string mapScene = "Map";   // the level map scene (made in a later step)

        void Start()
        {
            string user = string.IsNullOrEmpty(AccountManager.CurrentUser) ? "Guest" : AccountManager.CurrentUser;
            if (nameText != null) nameText.text = user;
            if (initialText != null) initialText.text = user.Substring(0, 1).ToUpperInvariant();
            if (profileButton != null) profileButton.onClick.AddListener(() => Debug.Log("Profile panel: coming in a later step."));
            if (codexButton != null) codexButton.onClick.AddListener(() => { if (codexBook != null) codexBook.Open(); });
            if (achievementButton != null) achievementButton.onClick.AddListener(() => Debug.Log("Achievements: coming in a later step."));
            if (mapButton != null) mapButton.onClick.AddListener(OpenMap);
        }

        void OpenMap()
        {
            if (Application.CanStreamedLevelBeLoaded(mapScene)) SceneManager.LoadScene(mapScene);
            else Debug.Log("The Map scene is not made yet.");
        }
    }
}
