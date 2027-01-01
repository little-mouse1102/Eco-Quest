using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace EcoQuest
{
    public sealed class LeaderboardScene : MonoBehaviour
    {
        [System.Serializable]
        public class Slot
        {
            public Text rank, id, trash, time;
            public Image portrait;
            [System.NonSerialized] public LeaderboardStore.Entry bound;

            public void Put(int index, LeaderboardStore.Entry entry, LeaderboardScene page = null)
            {
                bound = entry;
                if (portrait)
                {
                    portrait.transform.parent.gameObject.SetActive(entry != null);
                    if (entry != null) portrait.sprite = page.Avatar(entry.avatar);
                }
                if (rank) rank.text = (index + 1).ToString();
                id.text = entry?.id ?? "------";
                trash.text = entry?.count.ToString() ?? "--";
                time.text = entry == null ? "--:--" : LeaderboardStore.FormatTime(entry.timeSeconds);
            }
        }

        public Sprite[] tayin, ashi;
        public RectTransform board;
        public RawImage sky;
        public Button close;
        public ScrollRect scroll;
        public Text status;
        public Slot[] podium, rows;

        const float Step = 190f;
        List<LeaderboardStore.Entry> results = new List<LeaderboardStore.Entry>();
        int revealed, lastFirst = -1;
        bool leaving;
        Material stars;

        void Awake()
        {
            scroll.vertical = false;
            scroll.viewport.GetComponent<RectMask2D>().padding = new Vector4(0, 18, 0, 6);
            if (!FindObjectOfType<EventSystem>())
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            stars = NewYearFinale.Sky(sky);
            PageWheel.Attach(gameObject, scroll, 26, new Color32(74, 147, 83, 214));
            close.onClick.AddListener(GoHome);
            scroll.onValueChanged.AddListener(_ => RefreshRows());
            board.anchoredPosition = StartPosition();
        }

        Vector2 StartPosition() => Vector2.down * (((RectTransform)board.parent).rect.height + board.rect.height) * .5f;

        IEnumerator Start()
        {
            var fetch = LeaderboardStore.Open();
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .86f)
            {
                board.anchoredPosition = StartPosition() * Mathf.Pow(1 - t, 3);
                yield return null;
            }
            board.anchoredPosition = Vector2.zero;
            var initial = fetch.IsCompleted ? fetch.Result : LeaderboardStore.Preview;
            yield return Show(initial);
            if (!fetch.IsCompleted) status.text = "Updating results…";
            while (!fetch.IsCompleted) yield return null;
            if (initial != fetch.Result) yield return Show(fetch.Result);
        }

        IEnumerator Show(LeaderboardStore.Board data)
        {
            results = data.entries;
            status.text = data.status;
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            scroll.content.sizeDelta = new Vector2(2136, 596 + Step * Mathf.Max(0, results.Count - 6));
            scroll.vertical = false;
            // Open on blank fields. Reveal the podium, then the three visible rows.
            for (revealed = 0; revealed <= Mathf.Min(6, results.Count); ++revealed)
            {
                for (int i = 0; i < 3; ++i) podium[i].Put(i, At(i), this);
                RefreshRows(true);
                if (revealed < Mathf.Min(6, results.Count))
                    for (float t = 0; t < .135f; t += Time.unscaledDeltaTime) yield return null;
            }
            revealed = results.Count;
            scroll.vertical = results.Count > 6;
            RefreshRows(true);
        }

        LeaderboardStore.Entry At(int index) => index < revealed && index < results.Count ? results[index] : null;

        // Reuse a fourth row as the next record scrolls into view.
        void RefreshRows(bool force = false)
        {
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.content.anchoredPosition.y / Step));
            if (!force && first == lastFirst) return;
            lastFirst = first;
            for (int i = 0; i < rows.Length; ++i)
            {
                var row = rows[i];
                var rect = (RectTransform)row.id.transform.parent;
                int index = first + i + 3;
                rect.gameObject.SetActive(index < Mathf.Max(6, results.Count));
                rect.anchoredPosition = Vector2.down * ((index - 3) * Step);
                row.Put(index, At(index), this);
            }
        }

        Sprite Avatar(string key)
        {
            PlayerProfile.ParseAvatar(key, out var species, out int tier);
            return (species == "Ashi" ? ashi : tayin)[tier];
        }

        // Limit traffic to currently visible accounts. Recycled rows must never
        // receive the portrait of a player that has already scrolled offscreen.
        int pending;
        void RequestPortraits(Slot[] slots)
        {
            foreach (var slot in slots)
            {
                if (pending >= 3) return;
                var entry = slot.bound;
                if (entry == null || !entry.needsPortrait) continue;
                entry.needsPortrait = false;
                _ = FetchPortrait(entry);
            }
        }

        async System.Threading.Tasks.Task FetchPortrait(LeaderboardStore.Entry entry)
        {
            pending++;
            try
            {
                var value = await PlayFabClient.GetAvatarAsync(CloudSave.SessionTicket, entry.id);
                if (!this || string.IsNullOrEmpty(value)) return;
                entry.avatar = value;
                foreach (var slot in podium) if (slot.bound == entry) slot.portrait.sprite = Avatar(value);
                foreach (var slot in rows) if (slot.bound == entry) slot.portrait.sprite = Avatar(value);
            }
            catch (System.Exception e) { Debug.LogWarning("Portrait unavailable: " + e.Message); }
            finally { pending--; }
        }

        void Update()
        {
            RequestPortraits(podium);
            RequestPortraits(rows);
            stars.SetFloat("_Aspect", Screen.width / (float)Screen.height);
            if (Input.GetKeyDown(KeyCode.Escape)) GoHome();
            if (scroll.vertical)
            {
                float direction = (Input.GetKey(KeyCode.DownArrow) ? 1 : 0) - (Input.GetKey(KeyCode.UpArrow) ? 1 : 0);
                if (direction != 0) scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition -
                    direction * 660f * Time.unscaledDeltaTime / (scroll.content.rect.height - scroll.viewport.rect.height));
            }
        }

        void OnDestroy() { if (stars) Destroy(stars); }

        void GoHome()
        {
            if (leaving || LoadingScreen.Busy) return;
            leaving = true;
            LoadingScreen.Go("Home");
        }
    }
}
