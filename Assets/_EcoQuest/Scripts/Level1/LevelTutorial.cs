using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EcoQuest
{
    // Uses the same camera space and input handling as the in-level HUD.
    public sealed partial class Level1Game
    {
        private enum Lesson { None, Pause, Crate, Tide, Board, Progress, Bag, Directions, Collect, Basics }
        [SerializeField] private Lesson lesson;
        [SerializeField] private TrashItem newspaper;
        [SerializeField] private Level1Station paperBin;
        [SerializeField] private Sprite climbing, jumping, rung;
        [SerializeField] private Sprite falling, dogJumping, dogFalling;
        [SerializeField] private Sprite walking, pushing, boxArt;
        [SerializeField] private Sprite leverOn, leverOff, wallArt, barkA, barkB, wave;
        [SerializeField] private Sprite coveredItem;
        private Sprite standing, dog;
        // Serialized from the Walk and Climb clip keys. Runtime clip sampling
        // can omit sprite references in a standalone player.
        [SerializeField] private Sprite[] previewWalkFrames, previewClimbFrames;
        private Sprite[] previewPushFrames;
        private const float WalkFps = 24f, ClimbFps = 6f;
        private TrashData paper;
        private float started;
        private int directions;
        private bool tutorialPaperCardRequested;
        private AudioClip tutorialClickClip;
        private AudioSource tutorialClickAudio;
        private bool triedLoadTutorialClick;
        private Lesson preview;
        private static string restartingScene;
        private bool IsPreview => lesson == Lesson.Basics || lesson == Lesson.Crate ||
                                  lesson == Lesson.Tide;
        private bool HasTutorial => preview != Lesson.None;
        private bool guidingToExit;
        private static string TutorialUser => string.IsNullOrEmpty(AccountManager.CurrentUser)
            ? "guest" : "player." + AccountManager.CurrentUser;
        private const int NewspaperSorted = 2;
        private static string TutorialKey => "EcoQuest.Tutorial.Newspaper." + TutorialUser;
        private string PreviewKey => "EcoQuest.Tutorial." + gameObject.scene.name + "." + TutorialUser;
        static readonly string[] TutorialScenes =
        {
            "Level1_AFreshBeginning", "Level2_WaterwayCleanup", "Level3_TidalCavern", "Level4_Stoneworks"
        };
        static int[] attemptTutorialFlags;
        static string attemptTutorialUser;
        static bool hasTutorialAttempt;

        static int[] CaptureTutorialFlags()
        {
            var result = new int[1 + TutorialScenes.Length];
            result[0] = PlayerPrefs.GetInt(TutorialKey, 0);
            for (int i = 0; i < TutorialScenes.Length; i++)
                result[i + 1] = PlayerPrefs.GetInt("EcoQuest.Tutorial." + TutorialScenes[i] + "." + TutorialUser, 0);
            return result;
        }

        static void ApplyTutorialFlags(int[] flags)
        {
            if (flags == null || flags.Length < 1 + TutorialScenes.Length) return;
            SetTutorialFlag(TutorialKey, flags[0]);
            for (int i = 0; i < TutorialScenes.Length; i++)
                SetTutorialFlag("EcoQuest.Tutorial." + TutorialScenes[i] + "." + TutorialUser, flags[i + 1]);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        // Cloud save: export the tutorial flags in a fixed order [Newspaper, L1, L2, L3, L4].
        public static List<int> ExportTutorial()
        {
            return new List<int>(CaptureTutorialFlags());
        }

        // Cloud save: restore tutorial flags downloaded from the cloud.
        public static void ImportTutorial(List<int> values)
        {
            if (values == null || values.Count < 1 + TutorialScenes.Length) return;
            ApplyTutorialFlags(values.ToArray());
        }

        static void SetTutorialFlag(string key, int value)
        {
            if (value > 0) PlayerPrefs.SetInt(key, value);
            else PlayerPrefs.DeleteKey(key);
        }

        // A level attempt has its own tutorial state. Save commits it; No, Restart and
        // Logout roll it back together with the codex attempt.
        public static void BeginTutorialAttempt()
        {
            attemptTutorialUser = TutorialUser;
            attemptTutorialFlags = CaptureTutorialFlags();
            hasTutorialAttempt = true;
        }

        public static void CommitTutorialAttempt()
        {
            hasTutorialAttempt = false;
            attemptTutorialFlags = null;
            attemptTutorialUser = null;
        }

        public static void RollbackTutorialAttempt()
        {
            if (!hasTutorialAttempt) return;
            if (attemptTutorialUser != TutorialUser) { CommitTutorialAttempt(); return; }
            ApplyTutorialFlags(attemptTutorialFlags);
            CommitTutorialAttempt();
        }

        // New account = tutorials start over, even if old PlayerPrefs keys remain from a recycled name.
        public static void ResetForAccount()
        {
            PlayerPrefs.DeleteKey(TutorialKey);
            foreach (string scene in TutorialScenes)
                PlayerPrefs.DeleteKey("EcoQuest.Tutorial." + scene + "." + TutorialUser);
            CommitTutorialAttempt();
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            restartingScene = null;
        }

        public static void ResetTransient()
        {
            restartingScene = null;
        }
        private bool LessonPaused => lesson != Lesson.None && lesson != Lesson.Collect;
        private float Clock => Time.unscaledTime - started;

        // same size as the settings gear / "?" buttons (78 x 78 at 1920 x 1080)
        private static readonly Rect PauseButton = new Rect(20, 15, 78, 78);
        private static readonly Rect BoardButton = new Rect(108, 15, 78, 78);
        private static readonly Rect TutorialButton = new Rect(196, 15, 78, 78);
        private static readonly Color Shade = new Color(.06f, .14f, .16f, .56f);
        private static readonly Color Gold = new Color32(255, 203, 75, 255);
        private static readonly Color Sky = new Color32(193, 227, 253, 255);

        private void Start()
        {
            RestoreCratePositions(pendingCratePositions);
            pendingCratePositions = null;
            RestoreWorldSnapshot(pendingWorldSnapshot);
            pendingWorldSnapshot = null;
            bool restarting = restartingScene == gameObject.scene.name;
            restartingScene = null;
            preview = lesson == Lesson.Pause ? Lesson.Basics : lesson;
            if (!HasTutorial) return;
            // Keep the original poses and data for replays, even after the paper is picked up.
            standing = Player.GetComponent<SpriteRenderer>().sprite;
            dog = ashi.GetComponent<SpriteRenderer>().sprite;
            var playerAnim = Player.GetComponent<PlayerAnimator>();
            if (playerAnim != null && playerAnim.PushingPose != null) pushing = playerAnim.PushingPose;
            previewPushFrames = playerAnim != null ? playerAnim.PushingFrames : null;
            if (newspaper != null) paper = newspaper.Data;
            if (lesson == Lesson.Pause)
            {
                // Older versions saved 1 after just the four directions. A level clear
                // confirms that an older player also sorted the newspaper.
                int saved = PlayerPrefs.GetInt(TutorialKey);
                if (saved == NewspaperSorted || (saved == 1 && Achievements.Has(Achievements.Kind.Clear, 1)))
                    lesson = Lesson.None;
            }
            else if (restarting || PlayerPrefs.GetInt(PreviewKey) == 1) lesson = Lesson.None;
            started = Time.unscaledTime;
            if (lesson != Lesson.None)
            {
                ToggleOverlay(false, false);
                // The normal first-pick card only appears if this account has never found this item.
                // The initial tutorial must always show it, so listen for the newspaper pickup too.
                if (inventory != null) inventory.InventoryChanged += TutorialInventoryChanged;
            }
        }

        private void PlayTutorialClick()
        {
            if (tutorialClickClip == null && !triedLoadTutorialClick)
            {
                triedLoadTutorialClick = true;
                tutorialClickClip = Resources.Load<AudioClip>("TutorialClick");
            }
            if (tutorialClickClip == null) return;
            if (tutorialClickAudio == null)
            {
                tutorialClickAudio = gameObject.AddComponent<AudioSource>();
                tutorialClickAudio.playOnAwake = false;
                tutorialClickAudio.spatialBlend = 0f;
                tutorialClickAudio.volume = .6f;
            }
            tutorialClickAudio.PlayOneShot(tutorialClickClip);
        }

        private void TutorialInventoryChanged()
        {
            if (lesson != Lesson.Collect || paper == null || tutorialPaperCardRequested) return;
            bool hasPaper = false;
            for (int i = 0; i < inventory.Count; i++)
                if (inventory.Items[i] == paper) { hasPaper = true; break; }
            if (!hasPaper) return;

            tutorialPaperCardRequested = true;
            if (unlockItem == paper || unlockQueue.Contains(paper)) return;
            QueueUnlockCard(paper);
        }

        private Sprite WalkPose(float time)
        {
            if (previewWalkFrames == null || previewWalkFrames.Length == 0) return walking;
            return previewWalkFrames[(int)(time * WalkFps) % previewWalkFrames.Length] ?? walking;
        }

        private Sprite ClimbPose(float time)
        {
            if (previewClimbFrames == null || previewClimbFrames.Length == 0) return climbing;
            return previewClimbFrames[(int)(time * ClimbFps) % previewClimbFrames.Length] ?? climbing;
        }

        private void OpenPreview()
        {
            lesson = preview;
            started = Time.unscaledTime;
            ToggleOverlay(false, false);
        }

        private void ClosePreview()
        {
            if (lesson != Lesson.Basics && PlayerPrefs.GetInt(PreviewKey) == 0)
            {
                PlayerPrefs.SetInt(PreviewKey, 1);
                PlayerPrefs.Save();
                CloudSave.MarkDirty();
            }
            lesson = Lesson.None;
            ToggleOverlay(false, false);
        }

        private void UpdateLesson()
        {
            if (lesson != Lesson.Directions) return;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) directions |= 1;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) directions |= 2;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) directions |= 4;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) directions |= 8;
            if (directions == 15)
            {
                // keep the original follow-up guide (pick up the newspaper, open the bag, throw it in the bin)
                lesson = Lesson.Collect;
                interactor.LessonTarget = () => inventory.Items.Contains(paper)
                    ? (IInteractable)paperBin : newspaper;
                ToggleOverlay(false, false);
            }
        }

        private void DrawLesson()
        {
            switch (lesson)
            {
                case Lesson.Pause: HighlightButton(PauseButton, pauseIcon); break;
                case Lesson.Board: HighlightButton(BoardButton, recycleIcon); break;
                case Lesson.Progress:
                    // highlight the real progress bar in colour above the dim layer (no frame)
                    Rect progress = progressFrame != null ? ScreenBox(progressFrame.bounds) : new Rect(604, 25, 320, 71);
                    DimAll();
                    if (progressFrame != null) DrawWorldRenderer(progressFrame);
                    DrawProgressFill(1f, 1f);
                    DrawProgressCounter(1f, true);   // include the number next to the bar in the highlight
                    if (Hit(progress)) { PlayTutorialClick(); lesson = Lesson.Bag; }
                    DrawMouseHint(progress);
                    break;
                case Lesson.Bag:
                    Rect bag = ScreenBox(backpackFrame.bounds);
                    DimAll();
                    if (backpackFrame != null) DrawWorldRenderer(backpackFrame);
                    if (Hit(bag)) { PlayTutorialClick(); lesson = Lesson.Directions; }
                    for (int i = 0; i < inventory.Capacity; i++)
                    {
                        Rect slot = GetInventorySlot(i);
                        if (i == (int)(Clock * 2) % inventory.Capacity)
                            Picture(paper.Icon, slot.center.x, slot.center.y, 55);
                    }
                    DrawMouseHint(bag);
                    break;
                case Lesson.Directions: DrawDirections(); break;
                case Lesson.Collect: DrawPaperRoute(); break;
                case Lesson.Basics:
                case Lesson.Crate:
                case Lesson.Tide: DrawPreview(); break;
            }
        }

        private Rect ScreenBox(Bounds bounds)
        {
            Vector3 a = levelCamera.WorldToViewportPoint(bounds.min);
            Vector3 b = levelCamera.WorldToViewportPoint(bounds.max);
            return Rect.MinMaxRect(a.x * Width, (1 - b.y) * Height, b.x * Width, (1 - a.y) * Height);
        }

        private void DrawDirections()
        {
            // Home-style dimming, but for the keyboard lesson the girl herself stays dimmed too.
            DimAll();

            // the instruction panel is the game-console frame this time, with no check mark below it
            if (rulesFramePic != null)
                GUI.DrawTexture(new Rect(285f, 217.5f, 957f, 614f), rulesFramePic, ScaleMode.StretchToFill, true);
            else
                Panel(new Rect(391, 341, 746, 367), Cream);

            DrawMovementDemo(Clock, 457, 603, 132, true);

            // caption under the console screen (on its white bezel)
            GuideText(new Rect(285f, 705f, 957f, 80f), "Try using the keyboard", 40,
                Color.white, new Color(0.36f, 0.62f, 0.22f), TextAnchor.MiddleCenter, 3.2f);
        }

        // The keyboard lesson and its replay share one stride. A leg travels at
        // constant speed and turns after two complete walk cycles.
        private void DrawMovementDemo(float t, float centerY, float keysY, float height, bool interactive)
        {
            float phase = Mathf.Repeat(t, 2f);
            bool left = phase >= 1f;
            float along = Mathf.PingPong(phase, 1f);
            float offset = along * 2f - 1f;
            Picture(WalkPose(t), 585 + 85 * offset, centerY, height, left);
            for (int i = -2; i <= 2; i++) Picture(rung, 932, centerY + 38 * i, 82);
            Picture(ClimbPose(along), 932, centerY + 64 * offset, height * .87f);
            ArrowKey(540, keysY, 180, interactive ? (directions & 1) != 0 : left);
            ArrowKey(630, keysY, 0, interactive ? (directions & 2) != 0 : !left);
            ArrowKey(887, keysY, -90, interactive ? (directions & 4) != 0 : left);
            ArrowKey(977, keysY, 90, interactive ? (directions & 8) != 0 : !left);
        }

        // A live hint, independent of the modal lessons. Tayin stays under player control
        // and E is only shown when the interactor can actually reach the exit.
        private void DrawExitGuide()
        {
            Rect door = ScreenBox(gate.bounds);
            bool near = interactor.CurrentTarget is Level1Station station && station.isExit;
            float x = door.center.x;
            float y = Mathf.Max(44f, door.yMin - 45f);
            if (near) InteractionKey(x, y, true);
            else
            {
                y += 7f * Mathf.Sin(Time.unscaledTime * 5f);
                Stroke(x - 22f, y - 10f, x, y + 10f, 17f);
                Stroke(x, y + 10f, x + 22f, y - 10f, 17f);
                Stroke(x - 22f, y - 10f, x, y + 10f, 9f, Gold);
                Stroke(x, y + 10f, x + 22f, y - 10f, 9f, Gold);
            }
        }

        private void DrawPaperRoute()
        {
            bool carrying = inventory.Items.Contains(paper);
            if (carrying && selected != paper)
            {
                // no full-screen dim here: keep the whole level at its normal bright colours
                if (backpackFrame != null) DrawWorldRenderer(backpackFrame);
                for (int i = 0; i < inventory.Count; i++)
                {
                    if (inventory.Items[i] != paper) continue;
                    Rect slot = GetInventorySlot(i);
                    if (paper != null && paper.Icon != null)
                        GUI.DrawTexture(new Rect(slot.x + 17, slot.y + 15, 48, 51), paper.Icon.texture,
                            ScaleMode.ScaleToFit, true);
                    DrawMouseHint(slot);
                }
                return;
            }

            if (carrying ? paperBin == null : newspaper == null) return;
            Collider2D target = carrying ? paperBin.GetComponent<Collider2D>() : newspaper.GetComponent<Collider2D>();
            if (target == null) return;
            Rect destination = ScreenBox(target.bounds);
            // Only draw hints here. The world sprites already sort behind Tayin.
            Rect player = ScreenBox(playerBody.bounds);
            bool near = interactor.CurrentTarget == (carrying ? (IInteractable)paperBin : newspaper);
            if (near)
            {
                InteractionKey(destination.center.x, destination.y - 54, true);
                return;
            }
            // Show the long space bar and an arcing jump while the destination is higher.
            float x = Mathf.Clamp(player.center.x, 155, Width - 155);
            float y = player.y > 213 ? player.y - 80 : player.yMax + 80;
            // The blue bin is above a solid roof. Jump through the gap between the two terraces.
            bool belowGap = carrying && playerBody.bounds.min.y < target.bounds.min.y - .04f && body.position.x > -.5f;
            bool aligned = belowGap && body.position.x > 1.02f && body.position.x < 1.85f;
            bool left = belowGap ? body.position.x > 1.85f : player.center.x > destination.center.x;
            if (!aligned) ArrowKey(x + (left ? -99 : 99), y, left ? 180 : 0, true);
            if (player.yMax <= destination.yMax + 46 || (belowGap && !aligned)) return;
            Panel(new Rect(x - 66, y - 24, 132, 48), Cream);
            Stroke(x - 43, y + 6, x + 43, y + 6);
            Stroke(x - 43, y + 6, x - 43, y - 6);
            Stroke(x + 43, y + 6, x + 43, y - 6);
            float arc = Mathf.Repeat(Clock, 1f);
            Picture(jumping, x + (aligned ? 0 : (arc - .5f) * 94), y - 59 - Mathf.Sin(arc * Mathf.PI) * 37, 61);
        }

        // Full-width green ground for the tutorial previews: it reaches the blue screen's
        // left / right edges and uses rounded bottom corners (top corners stay square).
        private void PreviewGround(float top)
        {
            var r = new Rect(374.6f, top, 778.9f, 663.7f - top);
            const float radius = 18f;
            if (flatFill != null)
            {
                GUI.DrawTexture(r, flatFill, ScaleMode.StretchToFill, true, 0f, Green, 0f, radius);
                Fill(new Rect(r.x, r.y, r.width, radius + 1f), Green);
            }
            else Fill(r, Green);
        }

        // Water for the tide preview: same left / right edges as PreviewGround, rounded bottom corners.
        private void PreviewWater(float surface, Color color)
        {
            var r = new Rect(374.6f, surface, 778.9f, 663.7f - surface);
            if (r.height <= 0f) return;
            float radius = Mathf.Min(18f, r.height * 0.45f);
            if (flatFill != null)
            {
                GUI.DrawTexture(r, flatFill, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
                Fill(new Rect(r.x, r.y, r.width, Mathf.Min(radius + 1f, r.height * 0.5f)), color);
            }
            else Fill(r, color);
        }

        private void DrawPreview()
        {
            Fill(new Rect(0, 0, Width, Height), Shade);
            // keep all three HUD buttons in the background, dimmed (the tutorial icon no longer disappears)
            DrawToolbar(false, 1f, 0.45f, true);

            // New game-console frame replaces the old cream/sky panel. The photo is sized so its
            // blue screen exactly covers the old stage (the girl, bins and props keep their positions).
            Rect stage = new Rect(381, 304, 766, 360);
            if (rulesFramePic != null)
                GUI.DrawTexture(new Rect(285f, 217.5f, 957f, 614f), rulesFramePic, ScaleMode.StretchToFill, true);
            else
            {
                Panel(new Rect(357, 280, 814, 520), Cream);
                Panel(stage, Sky);
            }

            // check button: new picture, hover/press scales it like the other buttons
            const float cw = 210f;
            float ch = rulesCheckPic != null ? cw * rulesCheckPic.height / rulesCheckPic.width : 76f;
            Rect ok = new Rect(764f - cw * 0.5f, 700f, cw, ch);

            switch (lesson)
            {
                case Lesson.Basics: BasicsPreview(Mathf.Repeat(Clock, 11f)); break;
                case Lesson.Crate: CratePreview(Mathf.Repeat(Clock, 7f)); break;
                case Lesson.Tide: TidePreview(Mathf.Repeat(Clock, 10f)); break;
            }

            bool confirmed;
            if (rulesCheckPic != null)
                confirmed = PictureButton(ok, rulesCheckPic, ref rulesCheckScale, ref rulesCheckDown);
            else
            {
                Panel(ok, Green);
                Stroke(738, 736, 757, 753, 9);
                Stroke(757, 753, 793, 718, 9);
                confirmed = Hit(ok);
            }
            if (confirmed) { PlayTutorialClick(); ClosePreview(); }
        }

        // The replay draws its own examples. It never changes the live inventory or input targets.
        private void BasicsPreview(float t)
        {
            if (t < 2.5f)
            {
                GUI.DrawTexture(new Rect(455, 376, 100, 100), pauseIcon);
                GUI.DrawTexture(new Rect(607, 376, 100, 100), recycleIcon);
                GUI.DrawTexture(new Rect(761, 382, 311, 85), progressFrame.sprite.texture, ScaleMode.ScaleToFit);
                GUI.DrawTexture(new Rect(558, 503, 412, 114), backpackFrame.sprite.texture, ScaleMode.ScaleToFit);
                if (t < 1.2f) Outline(new Rect(t < .6f ? 455 : 607, 376, 100, 100));
                else if (t < 1.8f) Outline(new Rect(761, 382, 311, 85));
                else Outline(new Rect(558, 503, 412, 114));
                return;
            }
            if (t < 6.5f)
            {
                DrawMovementDemo(t - 2.5f, 449, 595, 148, false);
                return;
            }

            float walk = Mathf.Clamp01((t - 7.9f) / 1.7f);
            float x = Mathf.Lerp(516, 895, walk);
            PreviewGround(580f);
            GUI.DrawTexture(new Rect(956, 444, 125, 144), binIcons[0], ScaleMode.ScaleToFit);
            Picture(walk > 0 && walk < 1 ? WalkPose(t - 7.9f) : standing, x, 509, 158);
            GUI.DrawTexture(new Rect(635, 323, 258, 72), backpackFrame.sprite.texture, ScaleMode.ScaleToFit);
            if (t < 7.6f)
            {
                Picture(paper.Icon, 612, 548, 63);
                InteractionKey(534, 388, t > 7.12f);
            }
            else if (t < 10f)
            {
                float pick = Mathf.Clamp01((t - 7.6f) / .35f);
                Picture(paper.Icon, Mathf.Lerp(612, 676, pick), Mathf.Lerp(548, 360, pick), 38);
                if (walk > .7f) Outline(new Rect(651, 336, 49, 46));
                if (walk >= 1f) InteractionKey(982, 388, t > 9.7f);
            }
            else
            {
                float toss = Mathf.Clamp01((t - 10f) / .65f);
                if (toss < 1f) Picture(paper.Icon, Mathf.Lerp(676, 1018, toss),
                    Mathf.Lerp(360, 460, toss) - 49 * Mathf.Sin(toss * Mathf.PI), 39);
                else Outline(new Rect(956, 444, 125, 144));
            }
        }

        private void CratePreview(float t)
        {
            bool left = t >= 3.5f;
            float phase = Mathf.Repeat(t, 3.5f);
            float sign = left ? -1 : 1;
            float approach = Mathf.Clamp01(phase / .85f);
            float push = Mathf.Clamp01((phase - 1.65f) / 1.65f);
            float box = 764 + sign * (push - .5f) * 177;
            float x = box - sign * Mathf.Lerp(224, 147, approach);
            PreviewGround(588f);
            if (coveredItem != null && push > .52f) Picture(coveredItem, 674, 559, 57);
            Picture(boxArt, box, 525, 128);
            if (phase >= 1.25f) DrawPushStep(x + sign * 16f, left, push);
            else Picture(approach < 1 ? WalkPose(phase) : standing, x, 505, 181, left);
            InteractionKey(713, 362, phase >= .85f && phase < 1.65f);
            ArrowKey(815, 362, left ? 180 : 0, phase >= 1.65f);
        }

        private void DrawPushStep(float x, bool left, float progress)
        {
            if (previewPushFrames != null && previewPushFrames.Length > 0 && previewPushFrames[0] != null)
            {
                // The regular push loop: four real sprites at six frames per second.
                // CratePreview's push segment lasts 1.65s; keep frame 00 while E is
                // held before movement starts, just like PlayerAnimator does.
                float seconds = Mathf.Clamp01(progress) * 1.65f;
                int frame = Mathf.FloorToInt(seconds * PlayerAnimator.PushingFrameRate) % previewPushFrames.Length;
                Sprite pose = previewPushFrames[frame] ?? pushing;
                // These frames have ~96px of transparent padding below the solid
                // soles. At height 181 their sole lands at ~589.5 with y=523,
                // matching the standing/walking footprint above the ground at 588.
                if (pose != null) Picture(pose, x, 523f, 181f, left);
                return;
            }
            // Fallback for a scene without the four-frame push set.
            // Keep both hands against the crate. Draw two slow strides behind the
            // skirt using the same walk frames as the approach, mirrored on the return.
            Sprite legs = WalkPose(.125f + progress);
            if (legs == null) { Picture(pushing, x, 498, 181, left); return; }
            const float height = 181f;
            float sign = left ? -1f : 1f;
            float width = height * legs.rect.width / legs.rect.height;
            float torsoWidth = height * pushing.rect.width / pushing.rect.height;
            // Join inside the dress, above the original boots on the push pose.
            const float hem = 542f;
            GUI.DrawTextureWithTexCoords(new Rect(x - sign * 17f - width / 2, hem, width, 54),
                legs.texture, new Rect(left ? 1 : 0, 0, sign, 89f / 342f));
            GUI.DrawTextureWithTexCoords(new Rect(x - torsoWidth / 2, 414, torsoWidth, 130),
                pushing.texture, new Rect(left ? 1 : 0, 92f / 325f, sign, 233f / 325f));
        }

        private void TidePreview(float t)
        {
            if (t < 4)
            {
                PreviewGround(592f);
                float drop = Mathf.SmoothStep(0, 1, (t - 1) / 1.25f) -
                             Mathf.SmoothStep(0, 1, (t - 2.85f) / 1f);
                for (int i = 0; i < 4; i++)
                {
                    float y = 363 + i * 65 + drop * 264;
                    if (y < 622) Picture(wallArt, 946, y, 67);
                }
                Fill(new Rect(900, 593, 92, 65), Green);
                float approach = Mathf.Clamp01(t / .8f);
                Picture(approach < 1f ? WalkPose(t) : standing, Mathf.Lerp(450, 595, approach), 505, 174);
                Picture(t >= 1 && t < 2.85f ? leverOn : leverOff, 713, 544, 99);
                InteractionKey(713, 421, Mathf.Abs(t - 1) < .4f || Mathf.Abs(t - 2.85f) < .4f);
                return;
            }

            // Compress one 30-second interval. Ashi warns at 25 seconds, before the water rises.
            float seconds = t < 6.5f ? (t - 4) * 10 : Mathf.Lerp(25, 30, (t - 6.5f) / 1.5f);
            bool warning = seconds >= 25 && seconds < 30;
            float flood = Mathf.Clamp01(Mathf.Min(t - 8, 10 - t) * 1.6f);
            Panel(new Rect(640, 329, 248, 68), warning ? Gold : Cream);
            Text(new Rect(640, 329, 248, 68), $"00:{(int)seconds:00} / 00:30", 29, true);
            PreviewGround(598f);
            Fill(new Rect(855, 538, 286, 120), Green);
            // fill the small blue gap between the upper ledge and the screen's right edge
            Fill(new Rect(1141f, 538f, 12.5f, 60f), Green);
            // Tayin goes first. Leave enough room on the ledge for Ashi to land behind her.
            DrawTideJump(t - 7.1f, 665, 134, standing, jumping, falling);
            Sprite bark = (int)(t * 7) % 2 == 0 ? barkA : barkB;
            Vector2 paws = DrawTideJump(t - 7.2f, 538, 83, warning ? bark : dog, dogJumping, dogFalling);
            if (warning)
            {
                Rect alert = new Rect(paws.x - 103, paws.y - 106, 47, 55);
                Panel(alert, Gold);
                Text(alert, "!", 36, true);
            }
            float surface = 644 - flood * 81;
            // the sea spans exactly the same left/right edges as the green ground
            PreviewWater(surface, new Color32(80, 169, 233, 255));
            for (int i = 0; i < 11; i++)
                GUI.DrawTexture(new Rect(374.6f + i * (778.9f / 11f), surface - 9, 778.9f / 11f, 22), wave.texture);
        }

        private static Vector2 DrawTideJump(float elapsed, float startX, float height,
            Sprite grounded, Sprite jump, Sprite fall)
        {
            float u = Mathf.Clamp01(elapsed / .8f);
            const float stepHeight = 60f, arcHeight = 52f;
            float lift = stepHeight * u + 4f * arcHeight * u * (1f - u);
            Vector2 feet = new Vector2(startX + 395f * u, 598f - lift);
            Sprite pose = grounded;
            if (u > 0f && u < 1f)
            {
                // Switch poses at the apex of the arc to the higher platform.
                bool ascending = stepHeight + 4f * arcHeight * (1f - 2f * u) > 0f;
                pose = ascending ? jump : fall;
            }
            Picture(pose, feet.x, feet.y - height * .5f, height);
            return feet;
        }

        private void DimAll()
        {
            Fill(new Rect(0, 0, Width, Height), Shade);
        }

        // The original little tapping-hand hint (kept for the tutorial steps).
        private void DrawMouseHint(Rect rect)
        {
            Rect r = new Rect(rect.x - 7, rect.y - 7, rect.width + 14, rect.height + 14);
            float x = Mathf.Min(r.xMax - 3, Width - 48);
            float y = Mathf.Min(r.yMax - 4, Height - 65);
            Panel(new Rect(x - 21, y - 15, 49, 67), Cream, 21);
            Panel(new Rect(x - 16, y - 10, 20, 26), Mathf.Sin(Clock * 7) > 0 ? Gold : Green, 8);
            Stroke(x + 5, y - 11, x + 5, y + 16, 3);
            Stroke(x - 15, y + 16, x + 23, y + 16, 3);
        }

        // Home-style button highlight: dim everything, then show only the target icon in colour.
        private void HighlightButton(Rect rect, Texture2D art)
        {
            DimAll();
            if (art != null) GUI.DrawTexture(rect, art, ScaleMode.ScaleToFit);
            DrawMouseHint(rect);
        }

        private void Spotlight(Rect rect, bool mouse = true)
        {
            Rect r = new Rect(rect.x - 7, rect.y - 7, rect.width + 14, rect.height + 14);
            Fill(new Rect(0, 0, Width, Mathf.Max(0, r.y)), Shade);
            Fill(new Rect(0, r.yMax, Width, Mathf.Max(0, Height - r.yMax)), Shade);
            Fill(new Rect(0, r.y, r.x, r.height), Shade);
            Fill(new Rect(r.xMax, r.y, Width - r.xMax, r.height), Shade);
            Outline(rect);
            if (!mouse) return;
            float x = Mathf.Min(r.xMax - 3, Width - 48);
            float y = Mathf.Min(r.yMax - 4, Height - 65);
            Panel(new Rect(x - 21, y - 15, 49, 67), Cream, 21);
            Panel(new Rect(x - 16, y - 10, 20, 26), Mathf.Sin(Clock * 7) > 0 ? Gold : Green, 8);
            Stroke(x + 5, y - 11, x + 5, y + 16, 3);
            Stroke(x - 15, y + 16, x + 23, y + 16, 3);
        }

        private void Outline(Rect rect)
        {
            float p = 7 + 2 * Mathf.Sin(Clock * 5);
            Rect frame = new Rect(rect.x - p, rect.y - p, rect.width + 2 * p, rect.height + 2 * p);
            GUI.DrawTexture(frame, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Ink, 9, 12);
            GUI.DrawTexture(frame, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Gold, 6, 12);
        }

        private static void Panel(Rect r, Color color, float radius = 18)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, Ink, 0, radius);
            Rect inner = new Rect(r.x + 5, r.y + 5, r.width - 10, r.height - 10);
            GUI.DrawTexture(inner, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius - 5);
        }

        private static void Picture(Sprite sprite, float x, float y, float height, bool mirror = false)
        {
            float width = height * sprite.rect.width / sprite.rect.height;
            Rect uv = mirror ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
            GUI.DrawTextureWithTexCoords(new Rect(x - width / 2, y - height / 2, width, height), sprite.texture, uv);
        }

        private void InteractionKey(float x, float y, bool active)
        {
            Rect key = new Rect(x - 34, y - 34, 68, 68);
            Panel(key, active ? Gold : Cream, 14);
            Text(key, "E", 36, true);
        }

        private void ArrowKey(float x, float y, float angle, bool active)
        {
            Panel(new Rect(x - 34, y - 34, 68, 68), active ? Gold : Cream, 14);
            Matrix4x4 original = GUI.matrix;
            RotateAt(x, y, angle);
            Stroke(x - 17, y, x + 16, y);
            Stroke(x + 16, y, x + 2, y - 14);
            Stroke(x + 16, y, x + 2, y + 14);
            GUI.matrix = original;
        }

        private static void RotateAt(float x, float y, float angle)
        {
            // Keep the pivot in HUD coordinates even in a letterboxed game view.
            Vector3 pivot = new Vector3(x, y, 0);
            GUI.matrix = GUI.matrix * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, angle), Vector3.one)
                * Matrix4x4.Translate(-pivot);
        }

        private void Stroke(float x, float y, float endX, float endY, float thickness = 6, Color? color = null)
        {
            Vector2 delta = new Vector2(endX - x, endY - y);
            Matrix4x4 original = GUI.matrix;
            RotateAt(x, y, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            Fill(new Rect(x - thickness / 2, y - thickness / 2, delta.magnitude + thickness, thickness), color ?? Ink);
            GUI.matrix = original;
        }
    }
}
