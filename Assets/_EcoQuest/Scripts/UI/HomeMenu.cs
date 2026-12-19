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
        public AchievementsPanel achievementsPanel;   // badges page
        public ProfilePanel profilePanel; // profile page: avatar, name, gender, age
        public Image faceImage;           // the round avatar picture on the profile button
        public GameObject hintObject;     // "Click to edit", only for new players
        public string mapScene = "Map";   // the level map scene (made in a later step)

        void Start()
        {
            RefreshProfile();
            if (profilePanel != null) profilePanel.Saved += RefreshProfile;
            if (profileButton != null) profileButton.onClick.AddListener(() => { if (profilePanel != null) profilePanel.Open(); });
            if (codexButton != null) codexButton.onClick.AddListener(() => { if (codexBook != null) codexBook.Open(); });
            if (achievementButton != null) achievementButton.onClick.AddListener(() => { if (achievementsPanel != null) achievementsPanel.Open(); });
            if (mapButton != null) mapButton.onClick.AddListener(OpenMap);
        }

        // name, avatar and the "Click to edit" hint follow the saved profile of the logged-in account
        void RefreshProfile()
        {
            var p = PlayerProfile.Current;
            if (nameText != null) nameText.text = p.DisplayName;
            if (faceImage != null && profilePanel != null)
            {
                var sp = profilePanel.GetAvatar(p.avatar);
                if (sp != null) faceImage.sprite = sp;
            }
            if (hintObject != null) hintObject.SetActive(!p.profileSaved);
        }

        void OpenMap()
        {
            if (Application.CanStreamedLevelBeLoaded(mapScene)) SceneManager.LoadScene(mapScene);
            else Debug.Log("The Map scene is not made yet.");
        }
    }
}
