using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Profile page: pick an avatar, change the name shown on Home, set gender and age, Save / Close.
    // Built in code, like the Garbage Book. Avatars: one Tayin (girl) and one Ashi (dog) per level step;
    // the first pair is free, the next pair opens after each cleared level.
    public class ProfilePanel : MonoBehaviour
    {
        public Font font;
        public Sprite round, circle, frame, closeSprite;
        public Sprite panelSprite, saveSprite, closeBtnSprite, genderOff, genderOn, lockIcon, cellOn, cellOff, plusSprite, minusSprite, inputSprite, goldSprite;
        public Sprite[] tayin = new Sprite[5];
        public Sprite[] ashi = new Sprite[5];

        public event Action Saved;

        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);
        static readonly Color Paper = new Color(0.99f, 0.96f, 0.87f);
        static readonly Color Green = new Color(0.36f, 0.68f, 0.32f);
        static readonly Color Gold = new Color(1f, 0.82f, 0.2f);
        static readonly Color Soft = new Color(0.90f, 0.86f, 0.74f);
        static readonly Color Bad = new Color(0.80f, 0.25f, 0.20f);

        GameObject root;
        InputField nameInput;
        Image previewFace;
        Text msg, ageText, nameNote, avatarTitle;
        Image toast; Text toastText; float toastAt = -1f, avatarHintUntil = -1f;
        GameObject askBox;   // "Not saved yet" question shown when closing with changes
        string startName, startAvatar, startGender; int startAge;
        const string NoteText = "Shown on Home. Your login name stays the same.";
        static readonly Color NoteColor = new Color(0.20f, 0.38f, 0.22f);
        Image[] genderImg = new Image[3];
        Text[] genderTxt = new Text[3];
        readonly string[] genders = { "Boy", "Girl", "Secret" };
        Image[,] rings = new Image[2, 5];
        readonly RectTransform[,] cells = new RectTransform[2, 5];
        readonly List<GameObject> unlockFx = new List<GameObject>();
        Coroutine unlockRoutine;

        string editAvatar, editGender;
        int editAge;
        float closeAt = -1f;
        CanvasGroup rootGroup;
        bool busy;

        public Sprite GetAvatar(string id)
        {
            string sp; int tier;
            PlayerProfile.ParseAvatar(id, out sp, out tier);
            var arr = sp == "Ashi" ? ashi : tayin;
            if (arr != null && tier < arr.Length && arr[tier] != null) return arr[tier];
            return tayin != null && tayin.Length > 0 ? tayin[0] : null;
        }

        void Awake() { Build(); }

        void Update()
        {
            if (root == null || !root.activeSelf) return;
            if (Input.GetKeyDown(KeyCode.Escape)) RequestClose();
            if (closeAt > 0f && Time.unscaledTime >= closeAt) { closeAt = -1f; Close(); }
            if (toastAt > 0f)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - toastAt) / 0.25f);
                float s = k < 1f ? 0.5f + 0.5f * k + 0.2f * Mathf.Sin(k * Mathf.PI) : 1f;
                toast.transform.localScale = new Vector3(s, s, 1f);
            }
            if (avatarHintUntil > 0f && Time.unscaledTime >= avatarHintUntil) { avatarHintUntil = -1f; ResetAvatarTitle(); }
        }

        public void Open()
        {
            if (root == null) Build();
            var p = PlayerProfile.Current;
            nameInput.text = p.DisplayName;
            editAvatar = p.avatar; editGender = p.gender; editAge = p.age;
            startName = p.DisplayName; startAvatar = editAvatar; startGender = editGender; startAge = editAge;
            askBox.SetActive(false);
            NameHint(null); ResetAvatarTitle(); HideToast();
            closeAt = -1f;
            busy = false;
            if (rootGroup != null) rootGroup.interactable = true;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Refresh();
            StartUnlockEffectIfNeeded();
        }

        public void Close()
        {
            closeAt = -1f; busy = false;
            if (rootGroup != null) rootGroup.interactable = true;
            HideToast();
            StopUnlockEffect();
            if (root != null) root.SetActive(false);
        }

        // ---------------------------------------------------------------- avatar unlock effect
        // Every cleared level unlocks the Tayin + Ashi avatars of that tier. When the profile is opened,
        // all tiers unlocked since the last visit play the effect (so skipping the profile after Level 1
        // and opening it after Level 2 shows the Level 1 and Level 2 avatar unlock effects together).
        void StartUnlockEffectIfNeeded()
        {
            var p = PlayerProfile.Current;
            int seen = Mathf.Clamp(p.avatarUnlockSeen, 0, 4);
            int cleared = Mathf.Clamp(p.levelsCleared, 0, 4);
            if (cleared <= seen) return;
            UiUnlockSound.Play();
            var tiers = new List<int>();
            for (int t = seen + 1; t <= cleared; t++) tiers.Add(t);
            p.avatarUnlockSeen = cleared;       // show it once: remember even if the panel is closed early
            p.Save();
            StopUnlockEffect();
            unlockRoutine = StartCoroutine(UnlockRoutine(tiers));
        }

        void StopUnlockEffect()
        {
            if (unlockRoutine != null) { StopCoroutine(unlockRoutine); unlockRoutine = null; }
            for (int r = 0; r < 2; r++)
                for (int t = 0; t < 5; t++)
                    if (cells[r, t] != null) cells[r, t].localScale = Vector3.one;
            for (int i = 0; i < unlockFx.Count; i++) if (unlockFx[i] != null) Destroy(unlockFx[i]);
            unlockFx.Clear();
            Refresh();
        }

        IEnumerator UnlockRoutine(List<int> tiers)
        {
            for (int i = 0; i < tiers.Count; i++)
            {
                yield return UnlockTier(tiers[i]);
                yield return new WaitForSecondsRealtime(0.18f);
            }
            ResetAvatarTitle();
            Refresh();
            unlockRoutine = null;
        }

        IEnumerator UnlockTier(int tier)
        {
            if (avatarTitle == null) yield break;
            avatarTitle.text = tiersText(tier);
            avatarTitle.GetComponent<Outline>().effectColor = Gold;

            Image[] glows = new Image[2];
            Text[] tags = new Text[2];
            for (int r = 0; r < 2; r++)
            {
                if (cells[r, tier] == null) continue;
                rings[r, tier].sprite = cellOn;
                rings[r, tier].color = Color.white;
                var parent = cells[r, tier].parent;
                Vector2 pos = cells[r, tier].anchoredPosition;
                var glow = Img(parent, "UnlockGlow", circle, new Color(1f, 0.85f, 0.30f, 0f), pos, new Vector2(150f, 150f));
                glow.transform.SetSiblingIndex(cells[r, tier].GetSiblingIndex());
                glows[r] = glow;
                var tag = Label(parent, "UnlockNew", "NEW!", 26, Gold, TextAnchor.MiddleCenter, pos + new Vector2(0f, 58f), new Vector2(120f, 32f));
                var ol = tag.gameObject.AddComponent<Outline>();
                ol.effectColor = Navy; ol.effectDistance = new Vector2(2f, -2f);
                tags[r] = tag;
                unlockFx.Add(glow.gameObject);
                unlockFx.Add(tag.gameObject);
            }

            const float dur = 0.85f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float s = k < 0.45f
                    ? Mathf.Lerp(1f, 1.20f, EaseOutCubic(k / 0.45f))
                    : Mathf.Lerp(1.20f, 1f, EaseOutCubic((k - 0.45f) / 0.55f));
                float gs = Mathf.Lerp(1f, 1.35f, EaseOutCubic(k));
                float ga = Mathf.Sin(k * Mathf.PI) * 0.70f;
                float ta = k < 0.2f ? k / 0.2f : (k > 0.75f ? (1f - k) / 0.25f : 1f);
                for (int r = 0; r < 2; r++)
                {
                    if (cells[r, tier] != null) cells[r, tier].localScale = new Vector3(s, s, 1f);
                    if (glows[r] != null)
                    {
                        glows[r].rectTransform.localScale = new Vector3(gs, gs, 1f);
                        glows[r].color = new Color(1f, 0.85f, 0.30f, Mathf.Clamp01(ga));
                    }
                    if (tags[r] != null) tags[r].color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(ta));
                }
                yield return null;
            }

            for (int r = 0; r < 2; r++)
            {
                if (cells[r, tier] != null) cells[r, tier].localScale = Vector3.one;
                if (glows[r] != null) Destroy(glows[r].gameObject);
                if (tags[r] != null) Destroy(tags[r].gameObject);
                unlockFx.Remove(glows[r] != null ? glows[r].gameObject : null);
                unlockFx.Remove(tags[r] != null ? tags[r].gameObject : null);
            }
            Refresh();
        }

        static string tiersText(int tier)
        {
            return "New avatars unlocked! (Level " + tier + ")";
        }

        static float EaseOutCubic(float x) { return 1f - Mathf.Pow(1f - x, 3f); }

        // ---------- actions ----------
        void Save()
        {
            if (busy || closeAt > 0f) return;         // already saving / about to close
            string n = nameInput.text == null ? "" : nameInput.text.Trim();
            if (n.Length == 0) { NameHint("Please type a name."); return; }
            if (PlayerProfile.IsNameTaken(n)) { NameHint("Someone already uses this name. Try another one."); return; }
            var p = PlayerProfile.Current;
            p.displayName = n;
            p.avatar = editAvatar;
            p.gender = editGender;
            p.age = editAge;
            p.profileSaved = true;
            p.Save();
            busy = true;
            if (rootGroup != null) rootGroup.interactable = false;
            ShowToast("Saved!");
            if (Saved != null) Saved();
            closeAt = Time.unscaledTime + 0.9f;
        }

        void PickAvatar(string species, int tier)
        {
            var p = PlayerProfile.Current;
            if (!p.IsUnlocked(tier)) { AvatarHint("Clear Level " + tier + " to unlock this one!"); return; }
            editAvatar = species + "_" + tier;
            ResetAvatarTitle();
            Refresh();
        }

        void PickGender(int i)
        {
            editGender = editGender == genders[i] ? "" : genders[i];
            Refresh();
        }

        void ChangeAge(int d)
        {
            if (editAge == 0) editAge = d > 0 ? 6 : 0;
            else { editAge += d; if (editAge < 3) editAge = 0; if (editAge > 99) editAge = 99; }
            Refresh();
        }

        bool HasChanges()
        {
            string n = nameInput.text == null ? "" : nameInput.text.Trim();
            return n != startName || editAvatar != startAvatar || editGender != startGender || editAge != startAge;
        }

        // Close or Esc: ask first if something changed. Clicking outside the panel does nothing.
        void RequestClose()
        {
            if (busy || closeAt > 0f) return;         // Save / closing in progress: ignore every click/Esc
            // Close always shows the original "Unsaved!" message, then returns Home. It does not
            // save the profile, and the page cannot be clicked again while the message is showing.
            if (askBox != null) askBox.SetActive(false);
            busy = true;
            if (rootGroup != null) rootGroup.interactable = false;
            ShowToast("Unsaved!");
            closeAt = Time.unscaledTime + 0.9f;
        }

        // problems with the name show right under the name box
        void NameHint(string problem)
        {
            if (nameNote == null) return;
            nameNote.text = problem ?? NoteText;
            nameNote.color = problem == null ? NoteColor : Bad;
        }

        // a locked avatar explains itself where the player is looking: the avatar title
        void AvatarHint(string s)
        {
            avatarTitle.text = s;
            avatarTitle.GetComponent<Outline>().effectColor = Bad;
            avatarHintUntil = Time.unscaledTime + 2f;
        }
        void ResetAvatarTitle()
        {
            if (avatarTitle == null) return;
            avatarTitle.text = "Choose your avatar";
            avatarTitle.GetComponent<Outline>().effectColor = Navy;
            avatarHintUntil = -1f;
        }

        // "Saved!" pops up in the middle of the window, then the window closes
        void ShowToast(string text) { toastText.text = text; toast.gameObject.SetActive(true); toast.transform.SetAsLastSibling(); toastAt = Time.unscaledTime; }
        void HideToast() { if (toast != null) toast.gameObject.SetActive(false); toastAt = -1f; }

        void Refresh()
        {
            previewFace.sprite = GetAvatar(editAvatar);
            string sp; int tier; PlayerProfile.ParseAvatar(editAvatar, out sp, out tier);
            for (int r = 0; r < 2; r++)
                for (int t = 0; t < 5; t++)
                {
                    bool sel = (r == 0 ? "Tayin" : "Ashi") == sp && t == tier;
                    bool open = PlayerProfile.Current.IsUnlocked(t);
                    rings[r, t].sprite = sel ? cellOn : cellOff;
                    rings[r, t].color = open ? Color.white : new Color(0.55f, 0.55f, 0.55f);
                }
            for (int i = 0; i < 3; i++)
            {
                bool sel = editGender == genders[i];
                genderImg[i].sprite = sel ? genderOn : genderOff;
                genderImg[i].color = Color.white;
            }
            ageText.text = editAge == 0 ? "--" : editAge.ToString();
        }

        // ---------- building ----------
        void Build()
        {
            if (root != null) return;
            root = new GameObject("ProfilePanel", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Stretch(root.GetComponent<RectTransform>());
            rootGroup = root.AddComponent<CanvasGroup>();

            var dim = Img(root.transform, "Dim", null, new Color(0f, 0f, 0f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(dim.rectTransform);
            dim.raycastTarget = true;    // swallow clicks outside the panel; do not close or save

            var panel = Img(root.transform, "Panel", panelSprite, Color.white, Vector2.zero, new Vector2(1090f, 994f));
            panel.raycastTarget = true;
            // everything sits in one scaled container so it stays inside the picture's frame
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(panel.transform, false);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f); crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(4f, -2f); crt.sizeDelta = Vector2.zero;
            crt.localScale = new Vector3(0.88f, 0.88f, 1f);
            Transform p = content.transform;

            Bubble(Label(p, "Title", "Profile", 56, Navy, TextAnchor.MiddleCenter, new Vector2(0f, 405f), new Vector2(500f, 70f)), 3.5f);

            // avatar preview (face under the frame, the face fills the hole)
            var fm = Img(p, "PreviewMask", circle, Color.white, new Vector2(-360f, 245f), new Vector2(196f, 196f));
            fm.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            previewFace = Img(fm.transform, "Face", null, Color.white, Vector2.zero, Vector2.zero);
            Stretch(previewFace.rectTransform);
            Img(p, "PreviewFrame", frame, Color.white, new Vector2(-360f, 245f), new Vector2(240f, 240f));

            // name
            Bubble(Label(p, "NameLabel", "Name", 34, Navy, TextAnchor.MiddleLeft, new Vector2(-100f, 300f), new Vector2(160f, 50f), true));
            BuildInput(p, new Vector2(195f, 300f), new Vector2(430f, 64f));
            nameNote = Label(p, "NameNote", NoteText, 22, NoteColor, TextAnchor.MiddleLeft, new Vector2(200f, 252f), new Vector2(430f, 30f));

            // gender
            Bubble(Label(p, "GenderLabel", "Gender", 34, Navy, TextAnchor.MiddleLeft, new Vector2(-100f, 195f), new Vector2(160f, 50f), true));
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                var b = MakeButton(p, "Gender" + genders[i], genders[i], new Vector2(60f + i * 175f, 195f), new Vector2(160f, 54f), Color.white, Navy, 28, genderOff);
                genderImg[i] = b.GetComponent<Image>();
                genderTxt[i] = Bubble(b.GetComponentInChildren<Text>(), 2f);
                b.onClick.AddListener(() => PickGender(k));
            }

            // age (left edge lines up with the Name box and the Boy button: x = -20)
            Bubble(Label(p, "AgeLabel", "Age", 34, Navy, TextAnchor.MiddleLeft, new Vector2(-100f, 112f), new Vector2(160f, 50f), true));
            var minus = MakeButton(p, "AgeMinus", "", new Vector2(12f, 112f), new Vector2(64f, 64f), Color.white, Navy, 38, minusSprite);
            minus.onClick.AddListener(() => ChangeAge(-1));
            ageText = Bubble(Label(p, "AgeValue", "--", 38, Navy, TextAnchor.MiddleCenter, new Vector2(107f, 112f), new Vector2(110f, 58f)));
            var plus = MakeButton(p, "AgePlus", "", new Vector2(202f, 112f), new Vector2(64f, 64f), Color.white, Navy, 38, plusSprite);
            plus.onClick.AddListener(() => ChangeAge(1));
            Label(p, "AgeNote", "optional", 22, new Color(0.20f, 0.38f, 0.22f), TextAnchor.MiddleLeft, new Vector2(332f, 112f), new Vector2(160f, 30f));

            // divider + avatar grid
            Img(p, "Divider", round, new Color(0.45f, 0.70f, 0.30f, 0.55f), new Vector2(0f, 38f), new Vector2(880f, 4f));
            avatarTitle = Bubble(Label(p, "AvatarTitle", "Choose your avatar", 34, Navy, TextAnchor.MiddleCenter, new Vector2(0f, 0f), new Vector2(600f, 50f)));
            var pl = PlayerProfile.Current;
            for (int r = 0; r < 2; r++)
                for (int t = 0; t < 5; t++)
                    BuildCell(p, r, t, new Vector2(-400f + t * 200f, r == 0 ? -105f : -245f), pl);
            for (int t = 0; t < 5; t++)
                Bubble(Label(p, "Step" + t, t == 0 ? "Start" : "Level " + t, 26, Navy, TextAnchor.MiddleCenter, new Vector2(-400f + t * 200f, -330f), new Vector2(180f, 34f)), 2f);

            toast = Img(p, "SavedToast", goldSprite != null ? goldSprite : round, Color.white, new Vector2(0f, 60f), new Vector2(460f, 155f));
            toastText = Bubble(Label(toast.transform, "Text", "Saved!", 60, Navy, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(400f, 120f)), 3.5f);
            toast.gameObject.SetActive(false);

            var save = MakeButton(p, "SaveButton", "", new Vector2(-150f, -428f), new Vector2(270f, 86f), Color.white, Navy, 38, saveSprite);
            save.onClick.AddListener(Save);
            var cancel = MakeButton(p, "CancelButton", "", new Vector2(150f, -428f), new Vector2(270f, 86f), Color.white, Navy, 38, closeBtnSprite);
            cancel.onClick.AddListener(RequestClose);

            // gold "Not saved yet" question, on top of everything
            askBox = new GameObject("UnsavedAsk", typeof(RectTransform));
            askBox.transform.SetParent(p, false);
            var art = (RectTransform)askBox.transform; art.sizeDelta = Vector2.zero;
            var shade = Img(askBox.transform, "Shade", null, new Color(0f, 0f, 0f, 0.35f), Vector2.zero, new Vector2(1240f, 1130f));
            shade.raycastTarget = true;
            var q = Img(askBox.transform, "Box", goldSprite, Color.white, new Vector2(0f, 60f), new Vector2(560f, 190f));
            Bubble(Label(q.transform, "Text", "Unsaved!", 60, Navy, TextAnchor.MiddleCenter, new Vector2(0f, 4f), new Vector2(520f, 80f)), 3.5f);
            // Clear text buttons here so the Save option can never be a blank/missing icon.
            var qs = MakeButton(askBox.transform, "SaveNow", "Save", new Vector2(-150f, -95f), new Vector2(270f, 86f), Color.white, Navy, 38, null);
            qs.onClick.AddListener(() => { askBox.SetActive(false); Save(); });
            var qc = MakeButton(askBox.transform, "CloseAnyway", "Close", new Vector2(150f, -95f), new Vector2(270f, 86f), Color.white, Navy, 38, null);
            qc.onClick.AddListener(() => { askBox.SetActive(false); Close(); });
            askBox.SetActive(false);

            root.SetActive(false);
        }

        void BuildCell(Transform parent, int row, int tier, Vector2 pos, PlayerProfile pl)
        {
            string species = row == 0 ? "Tayin" : "Ashi";
            var cell = Img(parent, species + tier, circle, new Color(0, 0, 0, 0), pos, new Vector2(124f, 124f));
            var mask = Img(cell.transform, "Mask", circle, Color.white, Vector2.zero, new Vector2(112f, 112f));
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var pic = Img(mask.transform, "Pic", (row == 0 ? tayin : ashi)[tier], Color.white, Vector2.zero, Vector2.zero);
            Stretch(pic.rectTransform);
            bool locked = !pl.IsUnlocked(tier);
            if (locked) pic.color = new Color(0.35f, 0.35f, 0.35f);
            var shade = Img(mask.transform, "Lock", null, new Color(0f, 0f, 0f, 0.35f), Vector2.zero, Vector2.zero);
            Stretch(shade.rectTransform); shade.gameObject.SetActive(locked);
            var ico = Img(mask.transform, "LockIcon", lockIcon, Color.white, new Vector2(0f, 8f), new Vector2(40f, 54f));
            ico.preserveAspect = true; ico.transform.SetParent(shade.transform, false);
            var tx = Label(shade.transform, "LockText", "Lv " + tier, 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0f, -36f), new Vector2(110f, 30f));
            tx.gameObject.AddComponent<Outline>().effectColor = Navy;
            var ring = Img(cell.transform, "Ring", cellOff, Color.white, Vector2.zero, new Vector2(138f, 138f));
            rings[row, tier] = ring;
            cells[row, tier] = cell.rectTransform;
            cell.raycastTarget = true;
            int t = tier; string sp = species;
            cell.gameObject.AddComponent<Button>().onClick.AddListener(() => PickAvatar(sp, t));
            cell.gameObject.AddComponent<CellRefresh>().Init(this, mask, pic, row, tier);
        }

        // locked pictures turn into normal ones as soon as the panel opens after a level was cleared
        class CellRefresh : MonoBehaviour
        {
            ProfilePanel owner; Image mask, pic; int row, tier;
            public void Init(ProfilePanel o, Image m, Image p, int r, int t) { owner = o; mask = m; pic = p; row = r; tier = t; }
            void OnEnable()
            {
                if (owner == null) return;
                bool locked = !PlayerProfile.Current.IsUnlocked(tier);
                pic.color = locked ? new Color(0.35f, 0.35f, 0.35f) : Color.white;
                var lk = mask.transform.Find("Lock"); if (lk != null) lk.gameObject.SetActive(locked);
            }
        }

        void BuildInput(Transform parent, Vector2 pos, Vector2 size)
        {
            var bg = Img(parent, "NameInput", inputSprite != null ? inputSprite : round, Color.white, pos, size);
            bg.type = inputSprite != null ? Image.Type.Simple : Image.Type.Sliced; bg.raycastTarget = true;
            nameInput = bg.gameObject.AddComponent<InputField>();
            var ph = Label(bg.transform, "Placeholder", "Your name", 32, new Color(0.6f, 0.6f, 0.6f), TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            var tx = Label(bg.transform, "Text", "", 34, Navy, TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero);
            foreach (var t in new[] { ph, tx })
            {
                Stretch(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(30f, 4f); t.rectTransform.offsetMax = new Vector2(-30f, -4f);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            tx.supportRichText = false;
            nameInput.textComponent = tx; nameInput.placeholder = ph;
            nameInput.characterLimit = 16;
            nameInput.lineType = InputField.LineType.SingleLine;
            nameInput.onValueChanged.AddListener(_ => NameHint(null));
        }

        // same look as the baked "Save" / "Close": white letters with a navy outline
        Text Bubble(Text t, float dist = 2.5f)
        {
            t.color = Color.white;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Navy; o.effectDistance = new Vector2(dist, -dist);
            return t;
        }

        // ---------- small helpers ----------
        Image Img(Transform parent, string name, Sprite s, Color c, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>();
            im.sprite = s; im.color = c; im.raycastTarget = false;
            var rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return im;
        }

        Text Label(Transform parent, string name, string text, int size, Color col, TextAnchor a, Vector2 pos, Vector2 box, bool leftEdgeAt = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = a;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            return t;
        }

        Button MakeButton(Transform parent, string name, string text, Vector2 pos, Vector2 size, Color bg, Color fg, int fontSize, Sprite art = null)
        {
            var im = Img(parent, name, art != null ? art : round, bg, pos, size);
            im.type = art != null ? Image.Type.Simple : Image.Type.Sliced; im.raycastTarget = true;
            var b = im.gameObject.AddComponent<Button>();
            var cb = b.colors; cb.highlightedColor = new Color(1f, 1f, 1f, 1f) * 0.93f; cb.pressedColor = new Color(0.8f, 0.8f, 0.8f); b.colors = cb;
            var t = Label(im.transform, "Text", text, fontSize, fg, TextAnchor.MiddleCenter, Vector2.zero, size);
            return b;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
