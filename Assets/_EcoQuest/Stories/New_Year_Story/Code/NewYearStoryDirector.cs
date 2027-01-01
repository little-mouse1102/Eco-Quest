using UnityEngine;
using UnityEngine.Video;

namespace EcoQuest
{
    // The New Year story (scene "New_Year_Story"). It opens from the notice board on Home and plays every time.
    // The five designers have a small party on a rooftop on the last evening of the year. After midnight Xiao Jiayi's phone
    // buzzes: Eco Quest has a new ranking challenge. She asks the others to try it together, and they all want to play.
    //
    // This story is a film without sound: Stories/New_Year_Story/Resources/New_Year_Story/New_Year_Film.mp4
    // To change the story, replace that file with a new film of the same name, and write its new length into FilmLength.
    // The black start, the black end and the Skip button come from TownStory, the same as in the other stories.
    public class NewYearStoryDirector : TownStory
    {
        public const string SceneName = "New_Year_Story";
        const string LevelScene = "";                    // the scene name of the ranking level. Empty = the story ends on Home
        const float FilmLength = 67.5f;                  // in seconds

        protected override float End { get { return broken ? 1f : FilmLength + 0.5f; } }      // the film is black at its end
        protected override void MarkSeen(PlayerProfile p) { }
        protected override void LoadPictures() { }
        protected override void NewWords(Font font) { }

        VideoPlayer film;
        bool playing, broken;

        protected override void Prepare()
        {
            film = gameObject.AddComponent<VideoPlayer>();
            film.playOnAwake = false;
            film.isLooping = false;
            film.skipOnDrop = true;                      // a slow computer leaves out pictures, so the film is not late
            film.audioOutputMode = VideoAudioOutputMode.None;
            film.renderMode = VideoRenderMode.CameraFarPlane;           // behind everything, so the black cover lies on top of it
            film.targetCamera = Camera.main;
            film.aspectRatio = VideoAspectRatio.FitOutside;             // always fills the window
            film.errorReceived += (player, message) => { broken = true; Debug.LogWarning("The New Year film does not play: " + message); };
            film.clip = Resources.Load<VideoClip>("New_Year_Story/New_Year_Film");
            if (film.clip == null) { broken = true; Debug.LogWarning("The New Year film is missing."); }
            else film.Prepare();
        }

        protected override void Draw(float t)
        {
            LookAt(PageW / 2f, PageH / 2f, 1f);
            if (playing || broken || t < 0f || !film.isPrepared) return;
            playing = true;
            film.Play();
        }

        protected override void OpenNext()
        {
            if (LevelScene.Length > 0) LoadingScreen.Go(LevelScene);
            else StoryFade.OpenFromBlack("Home");
        }
    }
}
