using System.Collections;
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
            MusicPlayer.EnsureForestAmbience(gameObject);
            HomeGarden.Ensure();        // tulips that grow after every cleared level
            if (profileButton != null)                  // the middle of the avatar is as high as the middle of the medal and the book
            {
                var avatar = (RectTransform)profileButton.transform;
                avatar.anchoredPosition = new Vector2(avatar.anchoredPosition.x, -2f);
            }
            SetIcon(achievementButton, -545f, 0f);      // the ribbon always touches the top of the screen
            SetIcon(codexButton, -330f, -60.2f);        // its words stay on one line with "Achievements"
            HomeNotice.Create(codexButton);   // notice board sign on the right edge
            HomeShop.Create(codexButton);     // the seed shop under the avatar
            UseMouseClick(profileButton);
            UseMouseClick(achievementButton);
            UseMouseClick(codexButton);
            RefreshProfile();
            if (profilePanel != null) profilePanel.Saved += RefreshProfile;
            if (profileButton != null) profileButton.onClick.AddListener(() => { if (profilePanel != null) profilePanel.Open(); });
            if (codexButton != null) codexButton.onClick.AddListener(() => { if (codexBook != null) codexBook.Open(); });
            if (achievementButton != null) achievementButton.onClick.AddListener(() => { if (achievementsPanel != null) achievementsPanel.Open(); });
            if (mapButton != null) mapButton.onClick.AddListener(OpenMap);

            // brand-new player: show the Home guide (avatar -> shop -> achievements -> garbage book -> notice board -> map) once
            var p = PlayerProfile.Current;
            if (!p.seenHomeTutorial && !p.profileSaved && !LevelSavePrompt.HasPending) StartCoroutine(StartTutorial());
            if (LevelSavePrompt.HasPending) StartCoroutine(ShowSavePrompt());
        }

        const float IconSize = 0.86f;      // the medal and the book, compared with their size in the scene

        // makes a top-right icon and its words smaller. The size is changed, not the scale,
        // because the mouse-over effect (ButtonJuice) uses the scale.
        static void SetIcon(Button icon, float x, float y)
        {
            if (icon == null) return;
            var rt = (RectTransform)icon.transform;            // pivot: top centre
            rt.sizeDelta *= IconSize;
            rt.anchoredPosition = new Vector2(x, y);
            var words = icon.GetComponentInChildren<Text>(true);
            if (words != null) words.rectTransform.localScale = Vector3.one * 0.88f;
        }

        IEnumerator ShowSavePrompt()
        {
            yield return null;       // let the Home UI and SettingsPanel finish waking up
            var settings = FindObjectOfType<SettingsPanel>();
            if (settings == null)
            {
                yield return null;
                settings = FindObjectOfType<SettingsPanel>();
            }
            if (settings != null)
                settings.AskSave(LevelSavePrompt.CommitAndSaving, LevelSavePrompt.DiscardAndLoading);
            else
            {
                // extremely unlikely: no settings overlay exists, so do not leave the prompt stuck
                LevelSavePrompt.DiscardAndLoading();
            }
        }

        static void UseMouseClick(Button b)
        {
            if (b == null) return;
            if (b.GetComponent<UiMouseClickSound>() == null)
                b.gameObject.AddComponent<UiMouseClickSound>();
        }

        IEnumerator StartTutorial()
        {
            yield return null;                       // let the Home layout finish first
            if (FindObjectOfType<HomeTutorial>() != null) yield break;
            // the avatar step highlights the round avatar + its frame + the player's name together
            RectTransform face = profileButton != null ? profileButton.transform.Find("FaceMask") as RectTransform : null;
            RectTransform frame = profileButton != null ? profileButton.transform.Find("AvatarFrame") as RectTransform : null;
            RectTransform nameRt = profileButton != null ? profileButton.transform.Find("Name") as RectTransform : null;
            RectTransform[] prof;
            if (face != null || frame != null || nameRt != null) prof = new[] { face, frame, nameRt };
            else if (profileButton != null) prof = new[] { profileButton.transform as RectTransform };
            else prof = new RectTransform[0];

            RectTransform ach = achievementButton != null ? achievementButton.transform as RectTransform : null;
            RectTransform book = codexButton != null ? codexButton.transform as RectTransform : null;
            var noticeBoard = FindObjectOfType<HomeNotice>();
            RectTransform notice = noticeBoard != null ? noticeBoard.Sign : null;
            var shopStall = FindObjectOfType<HomeShop>();
            RectTransform shop = shopStall != null ? shopStall.Icon : null;
            RectTransform map = mapButton != null ? mapButton.transform as RectTransform : null;
            var tutorial = gameObject.AddComponent<HomeTutorial>();
            tutorial.Begin(new RectTransform[][]
            {
                prof,
                new[] { shop },
                new[] { ach },
                new[] { book },
                new[] { notice },
                new[] { map }
            }, () =>
            {
                var pl = PlayerProfile.Current;
                pl.seenHomeTutorial = true;
                pl.Save();
                // finish on the normal Home page; the player enters Map by clicking the Map button themselves
            });
        }

        // name and avatar follow the saved profile of the logged-in account.
        // The old permanent "Click to edit" hint is never shown: the new-player guide explains the avatar instead.
        void RefreshProfile()
        {
            var p = PlayerProfile.Current;
            if (nameText != null) nameText.text = p.DisplayName;
            if (faceImage != null && profilePanel != null)
            {
                var sp = profilePanel.GetAvatar(p.avatar);
                if (sp != null) faceImage.sprite = sp;
            }
            if (hintObject != null) hintObject.SetActive(false);
        }

        void OpenMap()
        {
            string story = CleanStory.NextScene();
            // the first time, before Level 1, the grey town story plays; it opens the Map at its end
            if (TownStoryDirector.ShouldPlay()) StoryFade.OpenFromBlack(TownStoryDirector.SceneName, 0.4f);
            // the story after a level, if the player went Home from the Victory page instead of clicking Next Level
            else if (story != null) StoryFade.OpenFromBlack(story, 0.4f);
            else if (Application.CanStreamedLevelBeLoaded(mapScene)) LoadingScreen.Go(mapScene);
            else Debug.Log("The Map scene is not made yet.");
        }
    }
}
