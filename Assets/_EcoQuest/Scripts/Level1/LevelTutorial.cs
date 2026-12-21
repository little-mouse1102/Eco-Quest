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
            if (newspaper != null) paper = newspaper.Data;
            if (lesson == Lesson.Pause ? PlayerPrefs.GetInt(TutorialKey) == 1 :
                restarting || PlayerPrefs.GetInt(PreviewKey) == 1)
                lesson = Lesson.None;
            started = Time.unscaledTime;
            if (lesson != Lesson.None) ToggleOverlay(false, false);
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
                case Lesson.Pause: Spotlight(PauseButton); break;
                case Lesson.Board: Spotlight(BoardButton); break;
                case Lesson.Progress:
                    Rect progress = new Rect(990, 9, 455, 102);
                    if (Hit(progress)) lesson = Lesson.Bag;
                    Spotlight(progress);
                    break;
                case Lesson.Bag:
                    Rect bag = ScreenBox(backpackFrame.bounds);
                    if (Hit(bag)) lesson = Lesson.Directions;
                    Spotlight(bag);
                    for (int i = 0; i < inventory.Capacity; i++)
                    {
                        Rect slot = GetInventorySlot(i);
                        if (i == (int)(Clock * 2) % inventory.Capacity)
                            Picture(paper.Icon, slot.center.x, slot.center.y, 55);
                        Outline(slot);
                    }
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
            Rect player = ScreenBox(playerBody.bounds);
            Spotlight(player, false);
            Panel(new Rect(391, 341, 746, 367), Cream);
            float t = Mathf.Sin(Clock * 3);
            Picture(standing, 590 + 66 * t, 487, 132, Mathf.Cos(Clock * 3) < 0);
            for (int i = 0; i < 5; i++) Picture(rung, 934, 406 + 36 * i, 76);
            Picture(climbing, 934, 477 + t * 55, 116);
            ArrowKey(548, 633, 180, (directions & 1) != 0);
            ArrowKey(634, 633, 0, (directions & 2) != 0);
            ArrowKey(891, 633, -90, (directions & 4) != 0);
            ArrowKey(977, 633, 90, (directions & 8) != 0);
        }

        private void DrawPaperRoute()
        {
            bool carrying = inventory.Items.Contains(paper);
            if (carrying && selected != paper)
            {
                for (int i = 0; i < inventory.Count; i++)
                    if (inventory.Items[i] == paper) Spotlight(GetInventorySlot(i));
                return;
            }

            Collider2D target = carrying ? paperBin.GetComponent<Collider2D>() : newspaper.GetComponent<Collider2D>();
            Rect destination = ScreenBox(target.bounds);
            Outline(destination);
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

        private void DrawPreview()
        {
            Fill(new Rect(0, 0, Width, Height), Shade);
            // keep all three HUD buttons in the background, dimmed (the tutorial icon no longer disappears)
            DrawToolbar(false, 1f, 0.45f, true);
            Panel(new Rect(357, 280, 814, 520), Cream);
            Rect stage = new Rect(381, 304, 766, 360);
            Panel(stage, Sky);
            // Read clicks before animated arrows change the GUI transform.
            Rect ok = new Rect(676, 699, 176, 78);
            bool confirmed = Hit(ok);
            switch (lesson)
            {
                case Lesson.Basics: BasicsPreview(Mathf.Repeat(Clock, 11f)); break;
                case Lesson.Crate: CratePreview(Mathf.Repeat(Clock, 7f)); break;
                case Lesson.Tide: TidePreview(Mathf.Repeat(Clock, 10f)); break;
                case Lesson.Stoneworks: StonePreview(Mathf.Repeat(Clock, 9f)); break;
            }
            Panel(ok, Green);
            Stroke(738, 736, 757, 753, 9);
            Stroke(757, 753, 793, 718, 9);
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
                Picture((int)(t * 8) % 2 == 0 ? walking : standing, 585 + 85 * offset, 441, 148, left);
                for (int i = 0; i < 5; i++) Picture(rung, 932, 365 + 38 * i, 82);
                Picture(climbing, 932, 441 + 66 * offset, 127);
                ArrowKey(540, 595, 180, left);
                ArrowKey(630, 595, 0, !left);
                ArrowKey(887, 595, -90, left);
                ArrowKey(977, 595, 90, !left);
                return;
            }

            float walk = Mathf.Clamp01((t - 7.9f) / 1.7f);
            float x = Mathf.Lerp(516, 895, walk);
            Fill(new Rect(387, 588, 754, 70), Green);
            GUI.DrawTexture(new Rect(956, 444, 125, 144), binIcons[0], ScaleMode.ScaleToFit);
            Picture(walk > 0 && walk < 1 && (int)(t * 9) % 2 == 0 ? walking : standing, x, 509, 158);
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
            Fill(new Rect(387, 612, 754, 46), Green);
            for (int i = 0; i < 4; i++) Picture(wallArt, 933, 446 + i * 47 - shift * 99, 48);
            for (int i = 0; i < 5; i++) Picture(wallArt, 413 + i * 47 + shift * 182, 437, 48);
            Picture(t >= .9f ? leverOn : leverOff, 688, 572, 81);
            if (t < 1.5f) InteractionKey(685, 480, t > .55f);
            float move = Mathf.Clamp01((t - 1.6f) / 1.1f);
            float arc = Mathf.Clamp01((t - 2.8f) / 1.35f);
            float x = 599 - move * 114 + 196 * arc * arc;
            float feet = 612 - 199 * arc - 4 * 84 * arc * (1 - arc);
            Sprite pose = move > 0 && move < 1 ? walking : standing;
            if (arc > 0 && arc < 1) pose = arc < .8f ? jumping : falling;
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
            Fill(new Rect(387, 588, 754, 70), Green);
            if (coveredItem != null && push > .52f) Picture(coveredItem, 674, 559, 57);
            Picture(boxArt, box, 525, 128);
            Sprite pose = phase >= 1.25f ? pushing : approach < 1 ? walking : standing;
            Picture(pose, x, 498 - (1 - approach) * Mathf.Abs(Mathf.Sin(t * 12)) * 10, 181, left);
            InteractionKey(713, 362, phase >= .85f && phase < 1.65f);
            ArrowKey(815, 362, left ? 180 : 0, phase >= 1.65f);
        }

        private void TidePreview(float t)
        {
            if (t < 4)
            {
                Fill(new Rect(387, 592, 754, 66), Green);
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
            Fill(new Rect(387, 598, 754, 60), Green);
            Fill(new Rect(855, 538, 286, 120), Green);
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
            Fill(new Rect(387, surface, 754, 658 - surface), new Color32(80, 169, 233, 255));
            for (int i = 0; i < 10; i++)
                GUI.DrawTexture(new Rect(387 + i * 75.4f, surface - 9, 76, 22), wave.texture);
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
