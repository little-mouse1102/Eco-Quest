using System.Linq;
using UnityEngine;

namespace EcoQuest
{
    // Uses the same camera space and input handling as the in-level HUD.
    public sealed partial class Level1Game
    {
        private enum Lesson { None, Pause, Crate, Tide, Board, Progress, Bag, Directions, Collect }
        [SerializeField] private Lesson lesson;
        [SerializeField] private TrashItem newspaper;
        [SerializeField] private Level1Station paperBin;
        [SerializeField] private Sprite climbing, jumping, rung;
        [SerializeField] private Sprite falling, dogJumping, dogFalling;
        [SerializeField] private Sprite walking, pushing, boxArt;
        [SerializeField] private Sprite leverOn, leverOff, wallArt, barkA, barkB, wave;
        private Sprite standing, dog;
        private TrashData paper;
        private float started;
        private int directions;
        private static string restartingScene;
        private bool IsPreview => lesson == Lesson.Crate || lesson == Lesson.Tide;
        private static string TutorialKey => "EcoQuest.Tutorial.Newspaper." +
            (string.IsNullOrEmpty(AccountManager.CurrentUser) ? "guest" : "player." + AccountManager.CurrentUser);
        private bool LessonPaused => lesson != Lesson.None && lesson != Lesson.Collect;
        private float Clock => Time.unscaledTime - started;

        private static readonly Rect PauseButton = new Rect(23, 19, 91, 54);
        private static readonly Rect BoardButton = new Rect(53, 113, 345, 153);
        private static readonly Color Shade = new Color(.06f, .14f, .16f, .56f);
        private static readonly Color Gold = new Color32(255, 203, 75, 255);
        private static readonly Color Sky = new Color32(193, 227, 253, 255);

        private void Start()
        {
            // Only a restart skips previews. A fresh visit to the level still shows them.
            bool restarting = restartingScene == gameObject.scene.name;
            restartingScene = null;
            if ((lesson == Lesson.Pause && PlayerPrefs.GetInt(TutorialKey, 0) == 1) ||
                (IsPreview && restarting))
                lesson = Lesson.None;
            if (lesson == Lesson.None) return;
            started = Time.unscaledTime;
            standing = Player.GetComponent<SpriteRenderer>().sprite;
            dog = ashi.GetComponent<SpriteRenderer>().sprite;
            if (newspaper != null) paper = newspaper.Data;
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
                    Spotlight(progress);
                    if (Hit(progress)) lesson = Lesson.Bag;
                    break;
                case Lesson.Bag:
                    Rect bag = ScreenBox(backpackFrame.bounds);
                    Spotlight(bag);
                    for (int i = 0; i < inventory.Capacity; i++)
                    {
                        Rect slot = GetInventorySlot(i);
                        if (i == (int)(Clock * 2) % inventory.Capacity)
                            Picture(paper.Icon, slot.center.x, slot.center.y, 55);
                        Outline(slot);
                    }
                    if (Hit(bag)) lesson = Lesson.Directions;
                    break;
                case Lesson.Directions: DrawDirections(); break;
                case Lesson.Collect: DrawPaperRoute(); break;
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
            Panel(new Rect(357, 280, 814, 520), Cream);
            Rect stage = new Rect(381, 304, 766, 360);
            Panel(stage, Sky);
            bool crate = lesson == Lesson.Crate;
            float length = crate ? 7f : 10f;
            float t = Mathf.Repeat(Clock, length);
            if (crate) CratePreview(t);
            else TidePreview(t);
            Rect ok = new Rect(676, 699, 176, 78);
            Panel(ok, Green);
            Stroke(738, 736, 757, 753, 9);
            Stroke(757, 753, 793, 718, 9);
            if (Hit(ok))
            {
                lesson = Lesson.None;
                ToggleOverlay(false, false);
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
            float x = box - sign * Mathf.Lerp(224, 111, approach);
            Fill(new Rect(387, 588, 754, 70), Green);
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

        private void PauseSymbol(Vector2 center, float alpha = 1f)
        {
            Color c = new Color(Ink.r, Ink.g, Ink.b, alpha);
            Fill(new Rect(center.x - 12, center.y - 13, 8, 26), c);
            Fill(new Rect(center.x + 4, center.y - 13, 8, 26), c);
        }

        private void PlaySymbol(Vector2 center, float alpha = 1f)
        {
            Color c = new Color(Ink.r, Ink.g, Ink.b, alpha);
            for (int i = 0; i < 12; i++)
                Fill(new Rect(center.x - 13 + i * 2.5f, center.y - 16 + i * 1.3f, 3, 32 - i * 2.6f), c);
        }
        private void ReplaySymbol(Vector2 center)
        {
            Vector2 Point(float a) => center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 22;
            for (int i = 0; i < 24; i++)
            {
                Vector2 a = Point(-2.4f + i * .22f);
                Vector2 b = Point(-2.4f + (i + 1) * .22f);
                Stroke(a.x, a.y, b.x, b.y);
            }
            Stroke(center.x - 17, center.y - 15, center.x - 17, center.y - 30);
            Stroke(center.x - 17, center.y - 15, center.x - 2, center.y - 15);
        }
    }
}
