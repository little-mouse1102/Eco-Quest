using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EcoQuest
{
    // Uses the same camera space and input handling as the in-level HUD.
    public sealed partial class Level1Game
    {
        private enum Lesson { None, Pause, Crate, Tide, Board, Progress, Bag, Directions, Collect, Basics, Stoneworks }
        [SerializeField] private Lesson lesson;
        [SerializeField] private TrashItem newspaper;
        [SerializeField] private Level1Station paperBin;
        [SerializeField] private Sprite climbing, jumping, rung;
        [SerializeField] private Sprite falling, dogJumping, dogFalling;
        [SerializeField] private Sprite walking, pushing, boxArt;
        [SerializeField] private Sprite leverOn, leverOff, wallArt, barkA, barkB, wave;
        [SerializeField] private Sprite coveredItem;
        private Sprite standing, dog;
        // Poses taken from the player's real Animator clips, so the tutorial shows the same walk / climb / jump / fall
        private Sprite[] previewWalkFrames, previewClimbFrames;
        private float previewWalkFps = 24f, previewClimbFps = 6f;
        private Sprite previewJumpPose, previewFallPose, previewIdlePose;
        private TrashData paper;
        private float started;
        private int directions;
        private Lesson preview;
        private static string restartingScene;
        private bool IsPreview => lesson == Lesson.Basics || lesson == Lesson.Crate ||
                                  lesson == Lesson.Tide || lesson == Lesson.Stoneworks;
        private static string TutorialUser => string.IsNullOrEmpty(AccountManager.CurrentUser)
            ? "guest" : "player." + AccountManager.CurrentUser;
        private static string TutorialKey => "EcoQuest.Tutorial.Newspaper." + TutorialUser;
        private string PreviewKey => "EcoQuest.Tutorial." + gameObject.scene.name + "." + TutorialUser;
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
            bool restarting = restartingScene == gameObject.scene.name;
            restartingScene = null;
            preview = lesson == Lesson.Pause ? Lesson.Basics : lesson;
            // Keep the original poses and data for replays, even after the paper is picked up.
            standing = Player.GetComponent<SpriteRenderer>().sprite;
            dog = ashi.GetComponent<SpriteRenderer>().sprite;
            LoadPreviewPoses();
            if (newspaper != null) paper = newspaper.Data;
            if (lesson == Lesson.Pause ? PlayerPrefs.GetInt(TutorialKey) == 1 :
                restarting || PlayerPrefs.GetInt(PreviewKey) == 1)
                lesson = Lesson.None;
            started = Time.unscaledTime;
            if (lesson != Lesson.None) ToggleOverlay(false, false);
        }

        // Read the real sprite frames from the player's Animator clips, so the tutorial preview shows
        // exactly the same walking / climbing / jumping / falling poses as the level itself.
        private void LoadPreviewPoses()
        {
            var animator = Player.GetComponent<Animator>();
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            if (controller == null) return;

            var sampler = new GameObject("Tutorial pose sampler");
            sampler.hideFlags = HideFlags.HideAndDontSave;
            var sr = sampler.AddComponent<SpriteRenderer>();
            sr.enabled = false;

            foreach (var clip in controller.animationClips)
            {
                if (clip == null) continue;
                switch (clip.name)
                {
                    case "Walk":
                        previewWalkFrames = SampleFrames(clip, sampler, sr, out previewWalkFps);
                        break;
                    case "Climb":
                        previewClimbFrames = SampleFrames(clip, sampler, sr, out previewClimbFps);
                        break;
                    case "Jump":
                        var jump = SampleFrames(clip, sampler, sr, out _);
                        if (jump.Length > 0) previewJumpPose = jump[0];
                        break;
                    case "Fall":
                        var fall = SampleFrames(clip, sampler, sr, out _);
                        if (fall.Length > 0) previewFallPose = fall[0];
                        break;
                    case "Idle":
                        var idle = SampleFrames(clip, sampler, sr, out _);
                        if (idle.Length > 0) previewIdlePose = idle[0];
                        break;
                }
            }
            if (previewIdlePose != null) standing = previewIdlePose;
            Destroy(sampler);

            var playerAnim = Player.GetComponent<PlayerAnimator>();
            if (playerAnim != null && playerAnim.PushingPose != null) pushing = playerAnim.PushingPose;
        }

        private static Sprite[] SampleFrames(AnimationClip clip, GameObject go, SpriteRenderer sr, out float fps)
        {
            fps = clip.frameRate > 0f ? clip.frameRate : 12f;
            var frames = new List<Sprite>();
            int count = Mathf.Max(1, Mathf.RoundToInt(clip.length * fps));
            for (int i = 0; i < count; i++)
            {
                sr.sprite = null;
                clip.SampleAnimation(go, i / fps);
                if (sr.sprite != null && !frames.Contains(sr.sprite)) frames.Add(sr.sprite);
            }
            return frames.ToArray();
        }

        private Sprite WalkPose()
        {
            if (previewWalkFrames != null && previewWalkFrames.Length > 0)
                return previewWalkFrames[(int)(Clock * previewWalkFps) % previewWalkFrames.Length];
            return walking;
        }

        private Sprite ClimbPose()
        {
            if (previewClimbFrames != null && previewClimbFrames.Length > 0)
                return previewClimbFrames[(int)(Clock * previewClimbFps) % previewClimbFrames.Length];
            return climbing;
        }

        private Sprite JumpPose() => previewJumpPose != null ? previewJumpPose : jumping;
        private Sprite FallPose() => previewFallPose != null ? previewFallPose : falling;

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
                // the keyboard / game-console lesson is finished: go straight back to normal gameplay,
                // with no dim / bright tutorial areas any more
                lesson = Lesson.None;
                interactor.LessonTarget = null;
                PlayerPrefs.SetInt(TutorialKey, 1);
                PlayerPrefs.Save();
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
                    if (Hit(progress)) lesson = Lesson.Bag;
                    DrawMouseHint(progress);
                    break;
                case Lesson.Bag:
                    Rect bag = ScreenBox(backpackFrame.bounds);
                    DimAll();
                    if (backpackFrame != null) DrawWorldRenderer(backpackFrame);
                    if (Hit(bag)) lesson = Lesson.Directions;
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
                case Lesson.Stoneworks:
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

            float t = Mathf.Sin(Clock * 3);
            // lift the whole middle picture a little, so the arrow keys are not hugging the screen bottom
            const float up = 30f;
            Picture(standing, 590 + 66 * t, 487 - up, 132, Mathf.Cos(Clock * 3) < 0);
            for (int i = 0; i < 5; i++) Picture(rung, 934, 406 + 36 * i - up, 76);
            Picture(ClimbPose(), 934, 477 + t * 55 - up, 116);
            ArrowKey(548, 633 - up, 180, (directions & 1) != 0);
            ArrowKey(634, 633 - up, 0, (directions & 2) != 0);
            ArrowKey(891, 633 - up, -90, (directions & 4) != 0);
            ArrowKey(977, 633 - up, 90, (directions & 8) != 0);

            // keyboard instruction on the white bezel of the console, where the check button used to be
            GuideText(new Rect(285f, 705f, 957f, 80f), "Try using the keyboard", 40,
                Color.white, new Color(0.36f, 0.62f, 0.22f), TextAnchor.MiddleCenter, 3.2f);
        }

        private void DrawPaperRoute()
        {
            bool carrying = inventory.Items.Contains(paper);
            if (carrying && selected != paper)
            {
                // Home-style: show the bag in colour, dim everything else; the paper's slot is the target
                DimAll();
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

            Collider2D target = carrying ? paperBin.GetComponent<Collider2D>() : newspaper.GetComponent<Collider2D>();
            Rect destination = ScreenBox(target.bounds);
            // keep the newspaper / bin in its original colours and dim the rest (no rectangular outline)
            DimAll();
            foreach (var sr in target.GetComponentsInChildren<SpriteRenderer>(true))
                DrawWorldRenderer(sr);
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
            Picture(JumpPose(), x + (aligned ? 0 : (arc - .5f) * 94), y - 59 - Mathf.Sin(arc * Mathf.PI) * 37, 61);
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
                case Lesson.Stoneworks: StonePreview(Mathf.Repeat(Clock, 9f)); break;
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
            if (confirmed) ClosePreview();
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
                float phase = (t - 2.5f) * Mathf.PI;
                float offset = Mathf.Sin(phase);
                bool left = Mathf.Cos(phase) < 0;
                Picture(WalkPose(), 585 + 85 * offset, 441, 148, left);
                for (int i = 0; i < 5; i++) Picture(rung, 932, 365 + 38 * i, 82);
                Picture(ClimbPose(), 932, 441 + 66 * offset, 127);
                ArrowKey(540, 595, 180, left);
                ArrowKey(630, 595, 0, !left);
                ArrowKey(887, 595, -90, left);
                ArrowKey(977, 595, 90, !left);
                return;
            }

            float walk = Mathf.Clamp01((t - 7.9f) / 1.7f);
            float x = Mathf.Lerp(516, 895, walk);
            PreviewGround(580f);
            GUI.DrawTexture(new Rect(956, 444, 125, 144), binIcons[0], ScaleMode.ScaleToFit);
            Picture(walk > 0 && walk < 1 ? WalkPose() : standing, x, 509, 158);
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

        private void StonePreview(float t)
        {
            // The lower lever shifts the ledge right and raises the wall at the same time.
            if (t >= 5.5f) { CratePreview(t - 5.5f); return; }
            float shift = Mathf.SmoothStep(0, 1, (t - .9f) / 1.4f);
            PreviewGround(612f);
            for (int i = 0; i < 4; i++) Picture(wallArt, 933, 446 + i * 47 - shift * 99, 48);
            for (int i = 0; i < 5; i++) Picture(wallArt, 413 + i * 47 + shift * 182, 437, 48);
            Picture(t >= .9f ? leverOn : leverOff, 688, 572, 81);
            if (t < 1.5f) InteractionKey(685, 480, t > .55f);
            float move = Mathf.Clamp01((t - 1.6f) / 1.1f);
            float arc = Mathf.Clamp01((t - 2.8f) / 1.35f);
            float x = 599 - move * 114 + 196 * arc * arc;
            float feet = 612 - 199 * arc - 4 * 84 * arc * (1 - arc);
            Sprite pose = move > 0 && move < 1 ? WalkPose() : standing;
            if (arc > 0 && arc < 1) pose = arc < .8f ? JumpPose() : FallPose();
            Picture(pose, x, feet - 46, 92, move > 0 && move < 1);
            if (t >= 1.6f && t < 2.8f) ArrowKey(451, 487, 180, true);
            if (t >= 2.8f && t < 4.15f) ArrowKey(757, 361, 0, true);
        }

        private void CratePreview(float t)
        {
            bool left = t >= 3.5f;
            float phase = Mathf.Repeat(t, 3.5f);
            float sign = left ? -1 : 1;
            float approach = Mathf.Clamp01(phase / .85f);
            float push = Mathf.Clamp01((phase - 1.65f) / 1.65f);
            float box = 764 + sign * (push - .5f) * 177;
            float x = box - sign * Mathf.Lerp(224, 111, approach);
            PreviewGround(588f);
            if (coveredItem != null && push > .52f) Picture(coveredItem, 674, 559, 57);
            Picture(boxArt, box, 525, 128);
            Sprite pose = phase >= 1.25f ? pushing : approach < 1 ? WalkPose() : standing;
            Picture(pose, x, 498 - (1 - approach) * Mathf.Abs(Mathf.Sin(t * 12)) * 10, 181, left);
            InteractionKey(713, 362, phase >= .85f && phase < 1.65f);
            ArrowKey(815, 362, left ? 180 : 0, phase >= 1.65f);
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
                Picture(standing, 595, 505, 174);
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
            DrawTideJump(t - 7.1f, 665, 134, standing, JumpPose(), FallPose());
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

        private void Stroke(float x, float y, float endX, float endY, float thickness = 6)
        {
            Vector2 delta = new Vector2(endX - x, endY - y);
            Matrix4x4 original = GUI.matrix;
            RotateAt(x, y, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            Fill(new Rect(x - thickness / 2, y - thickness / 2, delta.magnitude + thickness, thickness), Ink);
            GUI.matrix = original;
        }
    }
}
