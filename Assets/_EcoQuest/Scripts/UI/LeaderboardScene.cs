using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoQuest
{
    // The leaderboard of the snow level. It uses the night sky, the snow and the fireworks of the scene NewYear_Victory.
    //   the first three : blocks of ice with snow on them, they come up one after the other
    //   4 and below     : a list with the slider of the Garden Shop
    //   the gold row    : the player who is logged in, always at the bottom of the list
    // The results come from LeaderboardStore: more sorted items first, then the shorter time. Nothing here changes them.
    // All places are from the middle of the page, 1810 x 1280. Back goes Home, Play Again goes to the level without the story.
    public sealed class LeaderboardScene : MonoBehaviour
    {
        public Sprite[] tayin, ashi;         // the profile pictures, in the order of the levels
        public Sprite sky, hill;             // the same pictures as in NewYear_Victory
        public Texture flake;
        public AudioClip bark;
        public AudioClip[] podiumChimes;
        AudioSource podiumSound, rankSound;
        readonly AudioClip[] rankClips = new AudioClip[4];      // 0 = up to the fourth place or going down, 1 to 3 = reaching that step
        float quiet = 1f;                    // the music and the fireworks are lower while the place changes
        public AudioClip rocketSound, burstSound;
        readonly AudioSource[] skySounds = new AudioSource[2];
        AudioSource musicSource;
        public static AudioSource Music;     // the music of NewYear_Victory, it goes on here without a break
        int lastLaunch = -1, lastBurst = -1;
        int nextPodium;
        static readonly float[] PodiumTimes = { .55f, .95f, 1.35f };

        static readonly float[] Lean = { 0f, 18f, -18f };      // the crowns: straight, to the left, to the right
        const float Step = 128f;             // from one row to the next
        static readonly Color Night = new Color32(44, 52, 104, 255);

        // one player on the page: a step, a row of the list, or the gold row
        class Slot
        {
            public RectTransform root;
            public CanvasGroup group;
            public Image face, back;
            public GameObject mask, nobody;
            public Text rank, name, count, time;
            public RectTransform trashIcon, timeIcon;
            public bool centred;             // the steps: the numbers stay in the middle under the name
            public float middle, foot;      // of a step: its middle and its lower edge
            public LeaderboardStore.Entry entry;
        }

        // the move when the place of the player is not the same as last time (higher or lower)
        const float PopOut = .4f, Land = .3f, Hop = .8f, Fly = .6f;      // one step: it flies for a part of the time, then waits
        int climbFrom, climbTo, shownPlace;
        float climbStart = -1f, moveTime, listTime, bump;
        readonly float[] lit = { -9f, -9f, -9f };      // when my picture came to each step
        int lastLit;
        bool landed;
        Slot flyer, passed;                  // between two steps: my picture, and the one that changes places with it
        RectTransform girlSays, dogSays;
        Text girlWord, dogWord;
        AudioSource voice;
        bool moving;
        Slot flying;                         // the player's own row, in front of the list while it moves
        LeaderboardStore.Entry myEntry;
        readonly List<LeaderboardStore.Entry> others = new List<LeaderboardStore.Entry>();
        Sprite upPicture, downPicture;
        RectTransform upTag;
        Text upWord;
        SparkSheet sparks;
        Sprite plainRow, goldRow;

        readonly Slot[] podium = new Slot[3];
        readonly Slot[] rows = new Slot[7];  // three are visible, the others come in while the list slides
        Slot me;
        RectTransform stage, panel, youTag, girl, dog;
        readonly RectTransform[] crowns = new RectTransform[3];
        Text status, empty, hint;
        ScrollRect scroll;
        SparkSheet lights, snow, flakes;
        Image dark;
        public static bool OnTop;            // the page opens over NewYear_Victory and fades in
        public static bool Hold;             // the page is ready but waits, unseen, until NewYear_Victory lets it in
        public const float FadeIn = .9f;

        // NewYear_Victory loads these before the page opens, so the opening does not stop
        public static readonly string[] Pictures =
        {
            "Leaderboard/Badge_Blue", "Leaderboard/Badge_Bronze", "Leaderboard/Badge_Gold", "Leaderboard/Badge_Silver",
            "Leaderboard/Crown", "Leaderboard/Crown_Bronze", "Leaderboard/Crown_Silver", "Leaderboard/Down_Tag",
            "Leaderboard/Icon_Time", "Leaderboard/Icon_Trash", "Leaderboard/List_Panel", "Leaderboard/List_Row",
            "Leaderboard/List_Row_You", "Leaderboard/List_Snow", "Leaderboard/Ring_Bronze", "Leaderboard/Ring_Gold",
            "Leaderboard/Ring_Plain", "Leaderboard/Ring_Silver", "Leaderboard/Say", "Leaderboard/Sit_Ashi",
            "Leaderboard/Sit_Tayin", "Leaderboard/Snow_Seat", "Leaderboard/Step_1", "Leaderboard/Step_2", "Leaderboard/Step_3",
            "Leaderboard/Up_Tag", "Leaderboard/You_Tag", "Victory/MaskCircle", "Victory/Btn_Green", "HomeShop/Shop_BackButton",
        };
        public static readonly string[] Sounds =
        {
            "FireworkLaunch", "FireworkPop", "Leaderboard/Rank_Move", "Leaderboard/Rank_1", "Leaderboard/Rank_2", "Leaderboard/Rank_3"
        };
        CanvasGroup over;
        Font font;
        float clock;
        bool leaving;
        List<LeaderboardStore.Entry> results = new List<LeaderboardStore.Entry>();

        void Awake()
        {
            Time.timeScale = 1f;
            if (!FindObjectOfType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            font = Resources.Load<Font>("Settings/Fredoka-SemiBold");

            // Same long track as the victory page. After the victory it is still playing, so it just goes on.
            musicSource = Music;
            Music = null;
            var bgm = musicSource == null ? Resources.Load<AudioClip>("NewYearVictoryMusic") : null;
            if (bgm != null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.clip = bgm;
                musicSource.loop = true;
                musicSource.playOnAwake = false;
                musicSource.volume = .68f * GameSettings.Music;
                musicSource.Play();
            }

            // Leaderboard fireworks use the same launch / burst sounds as the ending.
            var launch = Resources.Load<AudioClip>("FireworkLaunch");
            if (launch != null) rocketSound = launch;
            var burst = Resources.Load<AudioClip>("FireworkPop");
            if (burst != null) burstSound = burst;

            Build();
            if (OnTop)
            {
                over = gameObject.AddComponent<CanvasGroup>();
                var canvas = GetComponentInParent<Canvas>();
                if (canvas != null) canvas.sortingOrder = 1;
                over.blocksRaycasts = !Hold;
            }
            else Hold = false;
            OnTop = false;
            Refresh();
            Animate();
        }

        IEnumerator Start()
        {
            var fetch = LeaderboardStore.Open();
            // After the snow level everybody is often here already, because the results come in during the fireworks.
            if (!fetch.IsCompleted)
            {
                Show(LeaderboardStore.Preview);                                     // this computer first, it is there at once
                status.text = "Updating results...";
                while (!fetch.IsCompleted) yield return null;
            }
            var all = fetch.Result;
            Show(all);                                                              // everybody from the database
            if (all == null) yield break;
            if (!string.IsNullOrEmpty(all.status) && !string.IsNullOrEmpty(AccountManager.CurrentUser))
                status.text = "No internet: only the results on this computer";
            else CompareWithLastTime();
        }

        // remembers the place for each account, and shows the move when it is another one than last time
        void CompareWithLastTime()
        {
            if (string.IsNullOrEmpty(AccountManager.CurrentUser)) return;
            string key = "EcoQuest.level_new.place." + PlayerProfile.AccountName.ToLowerInvariant();
            int now = MyPlace(), before = PlayerPrefs.GetInt(key, 0);
            if (now <= 0) return;
            Climb(before > 0 ? Mathf.Min(before, results.Count) : results.Count, now);      // the first time: from the last place
            PlayerPrefs.SetInt(key, now);
            PlayerPrefs.Save();
        }

        int MyPlace()
        {
            string name = PlayerProfile.AccountName;
            return 1 + results.FindIndex(e => string.Equals(e.id, name, System.StringComparison.OrdinalIgnoreCase));
        }

        void Climb(int from, int to)
        {
            if (from == to || to < 1 || to > results.Count) return;
            climbFrom = from;
            climbTo = to;
            shownPlace = 0;
            climbStart = Mathf.Max(clock, 2.3f) + .3f;           // after the opening
            float lines = Mathf.Max(from, to) - Mathf.Max(4f, Mathf.Min(from, to));          // how far it goes in the list
            float hops = Mathf.Min(4f, Mathf.Max(from, to)) - Mathf.Min(4f, Mathf.Min(from, to));      // and on the steps
            listTime = lines > 0f ? .7f + .3f * Mathf.Min(8f, lines) : 0f;
            moveTime = listTime + hops * Hop;
            lastLit = from;
            landed = false;
            bool up = to < from;
            girlWord.text = !up ? "Next time!" : to == 1 ? "Number 1!" : to <= 3 ? "Great!" : "Good!";
            dogWord.text = up ? "Woof! Woof!" : "Awoo...";
            upWord.text = Mathf.Abs(from - to).ToString();
            upTag.GetComponent<Image>().sprite = to < from ? upPicture : downPicture;
            upTag.anchoredPosition = new Vector2(youTag.anchoredPosition.x + 110f, 0f);

            myEntry = results[to - 1];
            others.Clear();
            foreach (var entry in results) if (entry != myEntry) others.Add(entry);
            moving = true;
            Put(flying, from - 1, myEntry);
            Arrange(from);
        }

        // where the player is: a smooth run through the list, and one hop after the other on the steps
        float Way(float t)
        {
            bool up = climbTo < climbFrom;
            float side = up ? -1f : 1f, hopTime = moveTime - listTime, hopStart = up ? listTime : 0f;
            float from = climbFrom, to = climbTo;
            if (listTime > 0f && (up ? t < listTime : t >= hopTime))
            {
                float a = up ? from : Mathf.Max(from, 4f), b = up ? Mathf.Max(to, 4f) : to;
                return Mathf.Lerp(a, b, Mathf.SmoothStep(0f, 1f, (up ? t : t - hopTime) / listTime));
            }
            if (t >= hopStart + hopTime) return to;
            float hop = Mathf.Max(0f, t - hopStart) / Hop;
            int whole = Mathf.FloorToInt(hop);
            return (up ? Mathf.Min(from, 4f) : from) + side * (whole + Mathf.SmoothStep(0f, 1f, (hop - whole) / Fly));
        }

        // the page while the player is at "way": 5.5 = between the fifth and the sixth place
        void Arrange(float way)
        {
            int place = Mathf.RoundToInt(way);
            if (place != shownPlace)
            {
                shownPlace = place;
                bump = 1f;
                me.rank.text = flying.rank.text = place.ToString();
                for (int i = 0; i < 3; i++)
                {
                    int other = i < place - 1 ? i : i - 1;
                    Put(podium[i], i, i == place - 1 ? myEntry : other < others.Count ? others[other] : null);
                }
            }

            float end = Mathf.Max(0f, scroll.content.rect.height - scroll.viewport.rect.height);
            float slide = Mathf.Clamp((way - 5f) * Step, 0f, end);      // my row stays in the middle of the list
            scroll.velocity = Vector2.zero;
            scroll.content.anchoredPosition = new Vector2(0f, slide);

            // the other players make room: whoever is passed moves one place
            int used = 0;
            for (int i = 0; i < others.Count && used < rows.Length; i++)
            {
                float line = i + Mathf.SmoothStep(0f, 1f, i + 2f - way) - 3f, y = line * Step - slide;
                if (line <= -1f || y < -Step || y > 374f + Step) continue;
                var row = rows[used++];
                int index = Mathf.RoundToInt(line) + 3;
                row.root.gameObject.SetActive(true);
                row.root.anchoredPosition = new Vector2(0f, -59f - line * Step);
                if (row.entry != others[i] || row.rank.text != (index + 1).ToString()) Put(row, index, others[i]);
            }
            for (; used < rows.Length; used++)
            {
                rows[used].root.gameObject.SetActive(false);
                rows[used].entry = null;
            }

            // my row in front of the list. On the way to or from the steps it flies to the face there
            var at = new Vector2(-20f, -130f - (Mathf.Max(way, 4f) - 4f) * Step + slide);
            float small = Mathf.Clamp01(4f - way);
            if (small > 0f) at = Vector2.Lerp(at, FacePlace(3), Mathf.SmoothStep(0f, 1f, small));
            flying.root.anchoredPosition = at;
            flying.group.alpha = 1f - small * small * small;
            flying.root.localScale = Vector3.one * Mathf.Lerp(1f, .28f, small);

            // my picture comes to a step: the step gets bigger for a moment
            int near = Mathf.RoundToInt(way);
            if (near <= 3 && near != lastLit && Mathf.Abs(way - near) < .02f) lit[near - 1] = clock;
            if (Mathf.Abs(way - near) < .02f)
            {
                // on the way up: one sound for the fourth place, then a higher one on every step
                if (near != lastLit && near <= 4 && climbTo < climbFrom && (near < 4 || climbTo < 4)) RankSound(near == 4 ? 0 : near);
                lastLit = near;
            }

            // between two steps the two pictures change places: mine flies over, the other one goes below
            int low = Mathf.FloorToInt(way);
            float part = way - low;
            bool between = low < 3 && part > .001f && part < .999f && low - 1 < others.Count;
            for (int i = 0; i < 3; i++)
                podium[i].mask.SetActive(podium[i].entry != null && !(between && (i == low - 1 || i == low)));
            flyer.root.gameObject.SetActive(between);
            passed.root.gameObject.SetActive(between);
            if (!between) return;
            flyer.face.sprite = Avatar(myEntry.avatar);
            passed.face.sprite = Avatar(others[low - 1].avatar);
            Carry(flyer, low, part, 110f);
            Carry(passed, low, 1f - part, -70f);
        }

        // a picture on the way from the step "low" (0) to the next one (1)
        void Carry(Slot slot, int low, float part, float arc)
        {
            slot.root.anchoredPosition = Vector2.Lerp(FacePlace(low), FacePlace(low + 1), part) + Vector2.up * (arc * Mathf.Sin(part * Mathf.PI));
            slot.root.localScale = Vector3.one * Mathf.Lerp(low == 1 ? 1f : .85f, .85f, part);
        }

        void RankSound(int which)
        {
            if (rankClips[which] == null) return;
            rankSound.Stop();                // the next one is never covered by the one before
            rankSound.clip = rankClips[which];
            rankSound.volume = 1f;
            rankSound.Play();
        }

        // the music and the fireworks make room for the sounds of the move, and come back softly
        void Duck()
        {
            float t = climbStart < 0f ? -1f : clock - climbStart;
            bool busy = t > 0f && t < PopOut + moveTime + Land + 1f;
            quiet = Mathf.MoveTowards(quiet, busy ? .3f : 1f, Time.unscaledDeltaTime * (busy ? 3f : 1f));
            if (musicSource != null) musicSource.volume = .68f * GameSettings.Music * quiet;
            foreach (var source in skySounds) if (source != null) source.volume = quiet;
        }

        // a step that my picture has just reached gets bigger for a moment
        void BounceSteps()
        {
            for (int i = 0; i < 3; i++)
            {
                float t = clock - lit[i];
                float size = 1f + (t >= 0f ? .12f * Mathf.Sin(Mathf.Clamp01(t / .5f) * Mathf.PI) : 0f);
                podium[i].root.localScale = Vector3.one * size;
                podium[i].root.anchoredPosition += new Vector2(podium[i].middle, podium[i].foot) * (1f - size);
            }
        }

        // the small stars of Home, around the step where my picture stays
        void Stars(int place)
        {
            var at = FacePlace(place);
            GoldSparkles.Create(transform, new List<Vector2> { at + new Vector2(-135f, 20f), at + new Vector2(135f, 20f),
                at + new Vector2(-165f, -110f), at + new Vector2(165f, -110f), at + new Vector2(0f, 90f) }, 9, 62f, 1.3f);
        }

        // Tayin and Ashi say something after the move. Ashi barks twice when it went up.
        void Talk(float t)
        {
            float size = climbStart < 0f || moving ? 0f : Spring(t / .35f) * (1f - Ease((t - 3.4f) / .25f));
            girlSays.localScale = Vector3.one * size;
            dogSays.localScale = Vector3.one * (climbStart < 0f || moving ? 0f : Spring((t - .15f) / .35f) * (1f - Ease((t - 3.4f) / .25f)));
            if (voice.isPlaying && (climbStart < 0f || t > 1f)) voice.Stop();       // the sound has more barks, two are enough
        }

        // the middle of the face on a step, seen from the middle of the page
        Vector2 FacePlace(int place)
        {
            place = Mathf.Clamp(place, 1, 3);
            return stage.anchoredPosition + new Vector2(podium[place - 1].middle, place == 1 ? 331f : place == 2 ? 263f : 229f) * 1.16f;
        }

        void Show(LeaderboardStore.Board data)
        {
            if (data == null) return;
            results = data.entries;
            status.text = "";
            Refresh();
        }

        // ---------- what stands where ----------
        void Build()
        {
            Transform page = transform;
            NewImage(page, "Sky", sky, 0f, 0f, 3000f, 1600f);
            lights = Sheet(page, "Fireworks", null);
            NewImage(page, "Snow Hill", hill, 0f, -620f, 3000f, 600f);
            snow = Sheet(page, "Snow", null);                 // behind the steps and the list, so it never covers a name
            flakes = Sheet(page, "Snowflakes", flake);

            // Tayin and Ashi sit in the snow on both sides and watch
            NewImage(page, "Snow Seat", Resources.Load<Sprite>("Leaderboard/Snow_Seat"), -801f, -561.5f, 192f, 127f);
            NewImage(page, "Snow Seat", Resources.Load<Sprite>("Leaderboard/Snow_Seat"), 801f, -561.5f, 192f, 127f);
            girl = Pic(page, "Tayin", "Sit_Tayin", -801f, -620f, 154.2f, 300f).rectTransform;
            dog = Pic(page, "Ashi", "Sit_Ashi", 801f, -536f, 154.6f, 205f).rectTransform;
            girl.pivot = dog.pivot = new Vector2(.5f, 0f);
            girlSays = Say(page, -797f, out girlWord);
            dogSays = Say(page, 797f, out dogWord);
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            podiumSound = gameObject.AddComponent<AudioSource>();
            podiumSound.playOnAwake = false;
            rankSound = gameObject.AddComponent<AudioSource>();
            rankSound.playOnAwake = false;
            rankSound.priority = 0;
            for (int i = 0; i < 4; i++) rankClips[i] = Resources.Load<AudioClip>("Leaderboard/Rank_" + (i == 0 ? "Move" : i.ToString()));
            for (int side = 0; side < skySounds.Length; side++)
            {
                var source = skySounds[side] = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.panStereo = side == 0 ? -.48f : .48f;
            }
            voice.clip = bark;
            voice.volume = 1.40f;

            stage = Group(page, "Steps");                     // a little bigger, it grows from the edge of the list
            stage.anchoredPosition = new Vector2(0f, 32f);
            stage.localScale = Vector3.one * 1.16f;
            podium[0] = BuildStep(stage, 0, "Gold", 0f, 42.5f, 358f, 439f, 158f, 331f, 272f, 164f, 46);
            podium[1] = BuildStep(stage, 1, "Silver", -360f, 14.5f, 338f, 383f, 134f, 263f, 216f, 108f, 42);
            podium[2] = BuildStep(stage, 2, "Bronze", 360f, -2.5f, 338f, 349f, 134f, 229f, 182f, 74f, 42);
            crowns[0] = Pic(podium[0].root, "Gold Crown", "Crown", 0f, 461f, 132f, 103f).rectTransform;
            crowns[1] = Pic(podium[1].root, "Silver Crown", "Crown_Silver", -394f, 367.5f, 112f, 87f).rectTransform;
            crowns[2] = Pic(podium[2].root, "Bronze Crown", "Crown_Bronze", 394f, 333.5f, 112f, 87f).rectTransform;

            panel = Group(page, "List");
            Pic(panel, "List Panel", "List_Panel", 0f, -465.5f, 1388f, 909f);      // it goes on under the edge of the screen
            var view = Group(panel, "Viewport");
            view.sizeDelta = new Vector2(1276f, 374f);
            view.anchoredPosition = new Vector2(-20f, -258f);
            view.gameObject.AddComponent<RectMask2D>();
            var catcher = view.gameObject.AddComponent<Image>();        // catches the mouse for dragging and the wheel
            catcher.color = Color.clear;
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.horizontal = false;
            var content = Group(view, "Rows");
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1f);
            content.sizeDelta = new Vector2(1276f, 374f);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            scroll.onValueChanged.AddListener(_ => PlaceRows());
            plainRow = Resources.Load<Sprite>("Leaderboard/List_Row");
            goldRow = Resources.Load<Sprite>("Leaderboard/List_Row_You");
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = BuildRow(content, "Row " + (i + 4), "List_Row", "Badge_Blue", "Ring_Plain");
                rows[i].root.anchorMin = rows[i].root.anchorMax = new Vector2(.5f, 1f);
            }
            empty = Words(panel, "Empty", "No more players yet. Invite your friends!", 34, Night, -20f, -258f, 1100f, 60f);
            ShopSlider.Attach(gameObject, scroll, 33f, 64f, Color.white, new Color32(58, 72, 124, 255), new Color32(58, 72, 124, 80));

            Pic(panel, "Snow", "List_Snow", 0f, -34f, 1422f, 92f);      // the rows slide away under it

            me = BuildRow(panel, "My Row", "List_Row_You", "Badge_Gold", "Ring_Gold");
            me.root.anchoredPosition = new Vector2(-20f, -524f);
            youTag = Pic(me.root, "You", "You_Tag", 0f, 0f, 86f, 44f).rectTransform;
            Words(youTag, "Word", "You", 26, Color.white, 0f, 1f, 86f, 40f);
            upPicture = Resources.Load<Sprite>("Leaderboard/Up_Tag");
            downPicture = Resources.Load<Sprite>("Leaderboard/Down_Tag");
            upTag = Pic(me.root, "Up", "Up_Tag", 0f, 0f, 110f, 46f).rectTransform;
            upWord = Words(upTag, "Word", "", 28, Color.white, 15f, 1f, 60f, 40f);
            upTag.localScale = Vector3.zero;
            hint = Words(me.root, "Hint", "", 30, Night, 330f, 0f, 560f, 50f);
            status = Words(panel, "Status", "", 24, Night, -20f, -610f, 900f, 32f);

            BuildBack(page);
            BuildPlay(page);
            flying = BuildRow(page, "My Row In Front", "List_Row_You", "Badge_Gold", "Ring_Gold");
            var shade = Pic(flying.root, "Shade", "List_Row_You", 0f, -9f, 1290f, 124f);
            shade.color = new Color32(20, 30, 84, 90);
            shade.transform.SetAsFirstSibling();
            passed = new Slot { root = Group(page, "Other Picture") };
            BuildFace(passed, "Ring_Silver", 0f, 0f, 183f);
            flyer = new Slot { root = Group(page, "My Picture") };
            BuildFace(flyer, "Ring_Gold", 0f, 0f, 183f);
            foreach (var slot in new[] { passed, flyer })
            {
                slot.nobody.SetActive(false);
                slot.root.gameObject.SetActive(false);
            }
            sparks = Sheet(page, "Sparks", null);
            dark = Group(page, "Dark").gameObject.AddComponent<Image>();
            dark.raycastTarget = false;
            Stretch(dark.rectTransform);
        }

        // a speech bubble, it grows from its point
        RectTransform Say(Transform page, float x, out Text word)
        {
            var bubble = Pic(page, "Says", "Say", 0f, 0f, 204f, 105f).rectTransform;
            bubble.pivot = new Vector2(.5f, 0f);
            bubble.anchoredPosition = new Vector2(x, x < 0f ? -316f : -326f);
            bubble.localScale = Vector3.zero;
            word = Words(bubble, "Word", "", 31, Night, 0f, 13f, 176f, 56f);
            return bubble;
        }

        Slot BuildStep(Transform page, int place, string metal, float x, float y, float w, float h, float faceSize, float faceY, float badgeY, float nameY, int size)
        {
            var slot = new Slot { root = Group(page, "Step " + (place + 1)), centred = true, middle = x };
            Pic(slot.root, "Snow Step", "Step_" + (place + 1), x, y, w, h);
            slot.foot = y - h * .5f;
            BuildFace(slot, "Ring_" + metal, x, faceY, faceSize);
            float side = x + faceSize * .5f - 4f;
            Pic(slot.root, "Badge", "Badge_" + metal, side, badgeY, 62f, 62f);
            slot.rank = Number(slot.root, side, badgeY, 35, metal);
            slot.name = Words(slot.root, "Name", "", size, Night, x, nameY, 272f, 56f);
            slot.name.resizeTextForBestFit = true;
            slot.name.resizeTextMinSize = 18;
            slot.name.resizeTextMaxSize = size;
            BuildNumbers(slot, nameY - 54f, 32, 34f, Night);
            return slot;
        }

        // places in a row are from its middle
        Slot BuildRow(Transform parent, string title, string picture, string badge, string ring)
        {
            var slot = new Slot { root = Group(parent, title) };
            slot.root.sizeDelta = new Vector2(1276f, 118f);
            slot.group = slot.root.gameObject.AddComponent<CanvasGroup>();
            slot.back = Pic(slot.root, "Back", picture, 0f, 0f, 1276f, 118f);
            Pic(slot.root, "Badge", badge, -577f, 0f, 54f, 54f);
            slot.rank = Number(slot.root, -577f, 0f, 30, badge.Substring(6));
            BuildFace(slot, ring, -485f, 0f, 78f);
            slot.name = Words(slot.root, "Name", "", 38, Night, -175f, 0f, 480f, 60f);
            slot.name.alignment = TextAnchor.MiddleLeft;
            slot.name.resizeTextForBestFit = true;
            slot.name.resizeTextMinSize = 18;
            slot.name.resizeTextMaxSize = 38;
            BuildNumbers(slot, 0f, 38, 42f, Night);
            Place(slot.trashIcon, 205f);
            Place(slot.count.rectTransform, 312f);
            Place(slot.timeIcon, 425f);
            Place(slot.time.rectTransform, 532f);
            return slot;
        }

        void BuildFace(Slot slot, string ring, float x, float y, float size)
        {
            Pic(slot.root, "Ring", ring, x, y, size * 1.21f, size * 1.21f);
            slot.nobody = Words(slot.root, "Nobody", "?", Mathf.RoundToInt(size * .6f), new Color32(190, 200, 226, 255), x, y, size, size).gameObject;
            var mask = NewImage(slot.root, "Mask", Resources.Load<Sprite>("Victory/MaskCircle"), x, y, size, size);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            slot.mask = mask.gameObject;
            slot.face = NewImage(mask.transform, "Face", null, 0f, 0f, size, size);
        }

        void BuildNumbers(Slot slot, float y, int size, float icon, Color color)
        {
            slot.trashIcon = Pic(slot.root, "Items", "Icon_Trash", 0f, y, icon, icon).rectTransform;
            slot.count = Words(slot.root, "Count", "", size, color, 0f, y, 150f, 50f);
            slot.timeIcon = Pic(slot.root, "Clock", "Icon_Time", 0f, y, icon, icon).rectTransform;
            slot.time = Words(slot.root, "Time", "", size, color, 0f, y, 150f, 50f);
            slot.count.alignment = slot.time.alignment = TextAnchor.MiddleLeft;
        }

        Text Number(Transform parent, float x, float y, int size, string metal)
        {
            var text = Words(parent, "Rank", "", size, Color.white, x, y + 1f, 60f, 44f);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            var edge = text.gameObject.AddComponent<Outline>();
            edge.effectColor = metal == "Gold" ? new Color32(196, 134, 22, 255) : metal == "Silver" ? new Color32(122, 140, 172, 255)
                : metal == "Bronze" ? new Color32(168, 98, 48, 255) : new Color32(70, 96, 176, 255);
            edge.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        // the Back button of the shop, at the same place and size on the screen as there
        void BuildBack(Transform page)
        {
            var image = NewImage(page, "Back", Resources.Load<Sprite>("HomeShop/Shop_BackButton"), 0f, 0f, 272.6f, 100.4f);
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(171.9f, -92.9f);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(GoHome);
            image.gameObject.AddComponent<ButtonJuice>().art = rt;
            image.gameObject.AddComponent<UiMouseClickSound>();
        }

        // as high as the Back button, on the left of the settings gear. Not on the first visit: there is only Back then,
        // and it leads to the present on the notice board. After the present is claimed the button is here every time.
        // A saved run that is not finished goes on where the player left it
        void BuildPlay(Transform page)
        {
            var image = NewImage(page, "Play Again", Resources.Load<Sprite>("Victory/Btn_Green"), 0f, 0f, 272.6f, 103.8f);
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.one;
            rt.anchoredPosition = new Vector2(-282f, -92.9f);           // beside the settings gear
            var word = Words(rt, "Word", "Play Again", 42, Color.white, 0f, 3f, 260f, 70f);
            var edge = word.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(.2f, .42f, .12f);
            edge.effectDistance = new Vector2(2f, -2f);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            button.onClick.AddListener(PlayAgain);
            image.gameObject.AddComponent<ButtonJuice>().art = rt;
            image.gameObject.AddComponent<UiMouseClickSound>();
            play = image.gameObject;
            play.SetActive(CanPlayAgain);
        }

        GameObject play;
        static bool CanPlayAgain { get { var p = PlayerProfile.Current; return p.newLevelCleared > 0 && p.newLevelGift > 0; } }

        // ---------- the results ----------
        void Refresh()
        {
            for (int i = 0; i < 3; i++)
            {
                Put(podium[i], i, i < results.Count ? results[i] : null);
                crowns[i].gameObject.SetActive(i < results.Count);
            }
            int more = Mathf.Max(0, results.Count - 3);
            scroll.content.sizeDelta = new Vector2(1276f, Mathf.Max(374f, more * Step - 10f));
            empty.gameObject.SetActive(more == 0);
            PlaceRows();

            string name = PlayerProfile.AccountName;
            int mine = MyPlace() - 1;
            Put(me, mine, mine >= 0 ? results[mine] : null);
            me.name.text = name;
            hint.text = mine >= 0 ? "" : string.IsNullOrEmpty(AccountManager.CurrentUser) ? "Log in to join the ranking!" : "Finish the snow level to join!";
            if (mine < 0)
            {
                me.nobody.SetActive(false);
                me.mask.SetActive(true);
                me.face.sprite = Avatar(PlayerProfile.Current.avatar);
                me.rank.text = "-";
            }
            climbStart = -1f;
            moving = false;
            for (int i = 0; i < 3; i++) lit[i] = -9f;
            flying.root.gameObject.SetActive(false);
            flyer.root.gameObject.SetActive(false);
            passed.root.gameObject.SetActive(false);
            youTag.anchoredPosition = new Vector2(-415f + Mathf.Min(480f, me.name.preferredWidth) + 62f, 0f);
        }

        // the few rows are used again for the players that slide into view
        void PlaceRows()
        {
            if (moving) return;
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.content.anchoredPosition.y / Step));
            for (int i = 0; i < rows.Length; i++)
            {
                int index = first + i + 3;
                bool used = index < results.Count;
                rows[i].root.gameObject.SetActive(used);
                if (!used) { rows[i].entry = null; continue; }
                rows[i].root.anchoredPosition = new Vector2(0f, -59f - (first + i) * Step);
                if (rows[i].entry != results[index] || rows[i].rank.text != (index + 1).ToString()) Put(rows[i], index, results[index]);
            }
        }

        void Put(Slot slot, int index, LeaderboardStore.Entry entry)
        {
            bool someone = entry != null;
            slot.entry = entry;
            slot.rank.text = (index + 1).ToString();
            slot.name.text = someone ? entry.id : "Nobody yet";
            slot.mask.SetActive(someone);
            slot.nobody.SetActive(!someone);
            slot.trashIcon.gameObject.SetActive(someone);
            slot.timeIcon.gameObject.SetActive(someone);
            slot.count.text = someone ? entry.count.ToString() : "";
            slot.time.text = someone ? LeaderboardStore.FormatTime(entry.timeSeconds) : "";
            if (slot.back != null && slot != me && slot != flying)      // my own row is gold in the list too
                slot.back.sprite = someone && string.Equals(entry.id, PlayerProfile.AccountName, System.StringComparison.OrdinalIgnoreCase) ? goldRow : plainRow;
            if (!someone) return;
            slot.face.sprite = Avatar(entry.avatar);
            if (!slot.centred) return;
            float a = slot.count.preferredWidth, b = slot.time.preferredWidth, icon = 34f, gap = 8f;
            float x = slot.middle - (icon * 2f + gap * 2f + a + b + 20f) * .5f;
            Place(slot.trashIcon, x + icon * .5f);
            Place(slot.count.rectTransform, x + icon + gap + 75f);
            x += icon + gap + a + 20f;
            Place(slot.timeIcon, x + icon * .5f);
            Place(slot.time.rectTransform, x + icon + gap + 75f);
        }

        Sprite Avatar(string key)
        {
            PlayerProfile.ParseAvatar(key, out var species, out int tier);
            var set = species == "Ashi" ? ashi : tayin;
            return set != null && tier < set.Length ? set[tier] : null;
        }

        // The pictures of other players are loaded only when they can be seen, three at a time.
        int pending;

        void AskFor(Slot[] slots)
        {
            foreach (var slot in slots)
            {
                if (pending >= 3) return;
                var entry = slot.entry;
                if (entry == null || !entry.needsPortrait) continue;
                entry.needsPortrait = false;
                _ = FetchPortrait(entry);
            }
        }

        async Task FetchPortrait(LeaderboardStore.Entry entry)
        {
            pending++;
            try
            {
                var value = await PlayFabClient.GetAvatarAsync(CloudSave.SessionTicket, entry.id);
                if (!this || string.IsNullOrEmpty(value)) return;
                entry.avatar = value;
                foreach (var slot in podium) if (slot.entry == entry) slot.face.sprite = Avatar(value);
                foreach (var slot in rows) if (slot.entry == entry) slot.face.sprite = Avatar(value);
            }
            catch (System.Exception e) { Debug.LogWarning("Portrait unavailable: " + e.Message); }
            finally { pending--; }
        }

        // ---------- movement ----------
        void Update()
        {
            if (Hold)                        // the portraits can come in already
            {
                AskFor(podium);
                AskFor(rows);
                return;
            }
            if (over != null) over.blocksRaycasts = true;
            clock += Mathf.Min(Time.unscaledDeltaTime, .05f);
            while (nextPodium < PodiumTimes.Length && clock >= PodiumTimes[nextPodium])
            {
                int rank = nextPodium++;
                if (podiumChimes != null && rank < podiumChimes.Length && podiumChimes[rank])
                    podiumSound.PlayOneShot(podiumChimes[rank], 1.90f);
            }
            if (play.activeSelf != CanPlayAgain) play.SetActive(CanPlayAgain);
            AskFor(podium);
            AskFor(rows);
            float keys = (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            float end = scroll.content.rect.height - scroll.viewport.rect.height;
            if (keys != 0f && end > 1f)
                scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(scroll.content.anchoredPosition.y + keys * 460f * Time.unscaledDeltaTime, 0f, end));
            Animate();
            Duck();
        }

        void Animate()
        {
            // the list comes up first, then the steps rise from behind it: first, second, third
            panel.anchoredPosition = new Vector2(0f, -660f * (1f - Ease(clock / .5f)));
            podium[2].root.anchoredPosition = new Vector2(0f, -495f * (1f - Spring((clock - PodiumTimes[2]) / .5f)));
            podium[1].root.anchoredPosition = new Vector2(0f, -495f * (1f - Spring((clock - PodiumTimes[1]) / .5f)));
            podium[0].root.anchoredPosition = new Vector2(0f, -495f * (1f - Spring((clock - PodiumTimes[0]) / .55f)));
            for (int i = 0; i < 3; i++) podium[i].root.gameObject.SetActive(clock > .5f);      // hidden until the list covers them
            for (int i = 0; i < 3; i++)                      // each crown pops out when its step has stopped
            {
                crowns[i].localScale = Vector3.one * Spring((clock - 1.05f - .4f * i) / .4f);
                crowns[i].localRotation = Quaternion.Euler(0f, 0f, Lean[i] + 3f * Mathf.Sin(clock * 2f + i * 1.7f));
            }
            for (int i = 0; i < rows.Length; i++) rows[i].group.alpha = Ease((clock - .3f - .1f * i) / .3f);

            ShowClimb();
            BounceSteps();
            Talk(clock - climbStart - PopOut - moveTime - Land);

            // they breathe, and make a small jump for the winner
            Breathe(girl, -620f, 2.1f, 0f, 12f);
            Breathe(dog, -536f, 2.6f, 1f, 18f);

            var c = new Color32(12, 18, 58, 255);
            dark.color = new Color(c.r / 255f, c.g / 255f, c.b / 255f, over != null ? 0f : Mathf.Clamp01(1f - clock / .35f));
            if (over != null) over.alpha = Mathf.SmoothStep(0f, 1f, clock / FadeIn);

            // now and then a firework on the left and on the right
            var dots = lights.Begin();
            for (int side = 0; side < 2; side++)
            {
                const float every = 3.8f, flight = .8f;
                float t = clock - 1.4f - side * 1.9f;
                if (t < 0f) continue;
                int n = Mathf.FloorToInt(t / every) * 2 + side;
                float now = Mathf.Repeat(t, every);
                // Use the visual shot number so redraws cannot retrigger a sound.
                var sound = skySounds[side];
                if (n > lastLaunch)
                {
                    lastLaunch = n;
                    sound.pitch = .96f + .10f * FireworkLook.Noise(n + 18);
                    if (rocketSound) sound.PlayOneShot(rocketSound, n == 0 ? 1.00f : 1.90f);
                }
                if (now >= flight && n > lastBurst)
                {
                    lastBurst = n;
                    if (burstSound) sound.PlayOneShot(burstSound, 1.90f + .20f * FireworkLook.Noise(n + 30));
                }
                var at = new Vector2((side == 0 ? -700f : 715f) + 60f * (FireworkLook.Noise(n + 3) - .5f), 330f + 90f * (FireworkLook.Noise(n + 9) - .5f));
                FireworkLook.Rocket(dots, new Vector2(at.x * .85f, -480f), at, now / flight, FireworkLook.NightOutside(n));
                FireworkLook.Burst(dots, at, 128f, now - flight, FireworkLook.NightOutside(n), FireworkLook.NightInside(n), false);
            }
            lights.End();

            Rect r = snow.rectTransform.rect;
            var falling = snow.Begin();
            FireworkLook.Snow(falling, r, clock + 30f, 60, 2, 46f, 30f, 4f, 5f, .8f);
            snow.End();
            falling = flakes.Begin();
            FireworkLook.Snow(falling, r, clock + 30f, 12, 4, 40f, 26f, 15f, 11f, .8f, true);
            flakes.End();
        }

        // My row comes out of the list, slides past the other players to the new place and lies down again, while the
        // number in the gold row at the bottom runs along. Then the tag with the arrow pops out: up or down.
        // After a move up there are also sparks, and Tayin and Ashi jump.
        void ShowClimb()
        {
            var dots = sparks.Begin();
            float t = climbStart < 0f ? -1f : clock - climbStart;
            bump = Mathf.MoveTowards(bump, 0f, Time.unscaledDeltaTime * 6f);
            flying.root.gameObject.SetActive(moving && clock > 1f);
            if (climbStart < 0f || t < 0f)
            {
                upTag.localScale = Vector3.zero;
                me.root.localScale = me.rank.transform.localScale = Vector3.one;
                sparks.End();
                return;
            }

            float done = t - PopOut - moveTime;
            if (moving)
            {
                Arrange(Way(t - PopOut));
                float lift = Spring(t / PopOut) * (1f - Ease(done / Land));                  // out of the list, and down again
                flying.root.localScale *= 1f + .07f * lift;
                if (done > Land)
                {
                    moving = false;
                    if (climbTo > climbFrom || climbTo >= 4) RankSound(0);
                    flying.root.gameObject.SetActive(false);
                    flyer.root.gameObject.SetActive(false);
                    passed.root.gameObject.SetActive(false);
                    for (int i = 0; i < 3; i++) Put(podium[i], i, i < results.Count ? results[i] : null);
                    PlaceRows();
                }
            }
            me.rank.transform.localScale = flying.rank.transform.localScale = Vector3.one * (1f + .35f * bump);
            upTag.localScale = Vector3.one * Spring((done - Land) / .4f);
            if (done > Land && climbTo < climbFrom)
            {
                if (!landed)
                {
                    landed = true;
                    if (climbTo <= 3) Stars(climbTo);
                    if (bark != null) voice.Play();
                }
                float since = done - Land;
                me.root.localScale = Vector3.one * (1f + .035f * Mathf.Sin(Mathf.Clamp01(since / .5f) * Mathf.PI));
                Sparkle(dots, me.root.anchoredPosition, new Vector2(620f, 52f), since, new Color(1f, .82f, .35f));
                if (climbTo > 3) Sparkle(dots, new Vector2(-20f, -130f - (climbTo - 4) * Step + scroll.content.anchoredPosition.y), new Vector2(620f, 52f), since, new Color(1f, .82f, .35f));
            }
            sparks.End();
        }

        // small lights that fly out from the edge of something
        static void Sparkle(List<SparkSheet.Dot> dots, Vector2 at, Vector2 half, float t, Color color)
        {
            if (t < 0f || t > 1.5f) return;
            for (int i = 0; i < 64; i++)
            {
                float life = .8f + .6f * FireworkLook.Noise(i + 5);
                if (t >= life) continue;
                float angle = i * 2.399963f, far = 1f - Mathf.Exp(-3.6f * t);
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var p = at + new Vector2(dir.x * half.x, dir.y * half.y) + dir * (far * (50f + 110f * FireworkLook.Noise(i + 90))) + Vector2.down * (110f * t * t);
                var c = Color.Lerp(color, Color.white, .6f * FireworkLook.Noise(i));
                c.a = 1f - Mathf.SmoothStep(0f, 1f, t / life);
                dots.Add(new SparkSheet.Dot(p, 9f + 9f * FireworkLook.Noise(i + 60), c));
            }
        }

        void Breathe(RectTransform who, float ground, float speed, float late, float height)
        {
            float b = .012f * Mathf.Sin(clock * speed + late), jump = Mathf.Clamp01((clock - 1.15f - late * .15f) / .38f);
            if (climbStart >= 0f && climbTo < climbFrom)         // two more jumps after a climb
            {
                float beat = (clock - climbStart - PopOut - moveTime - Land - late * .15f) / .38f;
                if (beat > 0f && beat < 2f) jump = Mathf.Repeat(beat, 1f);
            }
            who.localScale = new Vector3(1f - b * .6f, 1f + b, 1f);
            who.anchoredPosition = new Vector2(who.anchoredPosition.x, ground + height * Mathf.Sin(jump * Mathf.PI));
        }

        static float Ease(float k)
        {
            k = 1f - Mathf.Clamp01(k);
            return 1f - k * k * k;
        }

        // a little too far, and back
        static float Spring(float k)
        {
            k = Mathf.Clamp01(k) - 1f;
            return 1f + 2.2f * k * k * k + 1.2f * k * k;
        }

        void GoHome()
        {
            if (leaving || LoadingScreen.Busy) return;
            leaving = true;
            HomeNotice.OpenGift = HomeNotice.GiftReady;      // after the first win the notice board opens with a present
            LoadingScreen.Go("Home");
        }

        // goes straight to the level, without the story
        void PlayAgain()
        {
            if (leaving || LoadingScreen.Busy) return;
            leaving = true;
            LoadingScreen.Go("level_new");
        }

        // ---------- helpers ----------
        static void Place(RectTransform rt, float x)
        {
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        static RectTransform Group(Transform parent, string name)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static SparkSheet Sheet(Transform parent, string name, Texture picture)
        {
            var rt = Group(parent, name);
            Stretch(rt);
            var sheet = rt.gameObject.AddComponent<SparkSheet>();
            sheet.raycastTarget = false;
            sheet.spark = picture;
            return sheet;
        }

        static Image Pic(Transform parent, string name, string file, float x, float y, float w, float h)
        {
            var sprite = Resources.Load<Sprite>("Leaderboard/" + file);
            if (sprite == null) Debug.LogWarning("Leaderboard picture missing: " + file);
            return NewImage(parent, name, sprite, x, y, w, h);
        }

        static Image NewImage(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var rt = Group(parent, name);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        Text Words(Transform parent, string name, string words, int size, Color color, float x, float y, float w, float h)
        {
            var rt = Group(parent, name);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = words;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }
    }
}
