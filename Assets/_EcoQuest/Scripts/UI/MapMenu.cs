using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // The level map page. The scroll unrolls from the middle; the whole map starts grey and the
    // colour spreads zone by zone as levels open (level 1 is always open). Each level has its own
    // cut-out objects (houses / park / beach / gate): both coloured and grey ones grow a little
    // while the mouse is over them (like the "?" and gear buttons); grey ones only give a short
    // wobble when clicked. Litter lies on every level that is not cleared yet (grey if locked).
    // Everything is built at run time; MapSceneBuilder fills in the pictures and their positions.
    public class MapMenu : MonoBehaviour
    {
        public Font font;
        public Sprite greySprite;                          // whole map in grey (2048 x 1152)
        public Sprite rollLeftSprite, rollRightSprite;     // roller ends used while the scroll unrolls
        public Sprite[] zoneSprites = new Sprite[4];       // colour for each level's zone, soft edges
        public Rect[] zoneRects = new Rect[4];             // x, y, w, h in pixels on the map picture (from the top-left)
        public Sprite[] partSprites, partGreySprites;      // cut-out objects, colour and grey
        public int[] partLevels;                           // 1..4
        public Rect[] partRects;
        public Vector2[] partPivots;                       // the point each object grows from (0..1, 0 = bottom/left)
        public float[] partScales;                         // how much it grows on hover
        public Sprite[] trashSprites, trashGreySprites;    // order: TrashNames
        public Sprite goldButton;
        public Sprite backSprite;                          // the green "Back" pill picture (text is part of the picture)
        public Sprite titleSprite;                         // the blue "Map" word shown at the top after the scroll opens
        public Sprite windowSprite;                        // white rounded-rectangle 9-slice used to cut the map's rounded corners
        public string[] levelScenes = { "Level1_AFreshBeginning", "Level2_WaterwayCleanup", "Level3_TidalCavern", "Level4_Stoneworks" };
        public string homeScene = "Home";
        public AudioClip scrollSound;

        public static readonly string[] TrashNames = {
            "newspaper", "banana_peel", "paper_bag", "soda_can", "plastic_bag", "cardboard_box",
            "water_bottle", "fish_skeleton", "green_bottle", "battery", "insect_spray", "hazardous_container" };

        struct TrashAt { public int sprite; public float x, y, h; }   // centre and height in map pixels
        static readonly TrashAt[][] Trash = {
            new [] { T(0, 430, 705, 58), T(1, 235, 880, 46), T(2, 575, 830, 60) },
            new [] { T(3, 985, 700, 52), T(4, 1300, 700, 58), T(5, 860, 735, 58) },
            new [] { T(6, 1450, 1075, 54), T(7, 1655, 1040, 44), T(8, 1840, 985, 54) },   // floating on the sea
            new [] { T(9, 1490, 565, 50), T(10, 1530, 445, 56), T(11, 1720, 560, 56) },
        };
        static TrashAt T(int s, float x, float y, float h) { return new TrashAt { sprite = s, x = x, y = y, h = h }; }

        static readonly string[] Names = { "A Fresh Beginning", "The Forgotten Park", "The Plastic Tide", "The Heart of Nature" };
        static readonly Vector2[] NamePos = { new Vector2(300f, 410f), new Vector2(1000f, 228f), new Vector2(1500f, 790f), new Vector2(1713f, 98f) };

        static readonly float ImgW = 2048f, ImgH = 1152f, MapW = 1600f, MapH = 900f;
        static readonly Color Navy = new Color(0.12f, 0.25f, 0.45f);

        RectTransform mapView, viewport, content, labels;
        CanvasGroup labelsGroup;
        Image rollLeft, rollRight, titleImage;
        int cleared;
        float revealT;
        // after a Victory page: show the just-cleared level's litter vanish, then the next level colour appear
        int victoryReveal;
        CanvasGroup[] zoneGroups;
        RectTransform revealOldTrash, revealGreyNext;
        CanvasGroup revealGreyGroup;
        RectTransform nextButtonRt;
        CanvasGroup nextButtonGroup;

        float S { get { return MapW / ImgW; } }   // same scale on both axes (1600/2048 = 900/1152)
        Vector2 ToMap(float px, float py) { return new Vector2((px - ImgW * 0.5f) * S, (ImgH * 0.5f - py) * S); }

        void Awake()
        {
            Time.timeScale = 1f;
            var p = PlayerProfile.Current;
            cleared = p != null ? Mathf.Clamp(p.levelsCleared, 0, 4) : 0;
            victoryReveal = VictoryState.TakePendingMapReveal();
            if (victoryReveal < 1 || victoryReveal > cleared) victoryReveal = 0;
            int opened = Mathf.Min(4, cleared + 1);
            zoneGroups = new CanvasGroup[4];

            mapView = Node(transform, "MapView", MapW, MapH);
            mapView.anchoredPosition = new Vector2(0f, -80f);   // move the whole map a little down, room for the "Map" title

            // the unrolling window: its left edge stays at the left roller and the paper opens to the
            // right, so the scroll never looks like both of its sides have gone missing.
            viewport = Node(mapView, "Viewport", 0f, MapH);
            viewport.anchorMin = viewport.anchorMax = new Vector2(0f, 0.5f);
            viewport.pivot = new Vector2(0f, 0.5f);
            // anchor (0,0.5) already is the left edge of the map view, so the offset stays zero;
            // an extra -MapW/2 here pushed the whole scroll half a map to the left.
            viewport.anchoredPosition = Vector2.zero;
            // the rounded corners are baked into the map / zone / part / roller pictures themselves, so the
            // unroll window only needs a plain rectangular clip (no stencil mask, no jagged corner edge)
            viewport.gameObject.AddComponent<RectMask2D>();

            // everything on the map lives in this fixed-size block; the window above just reveals it
            content = Node(viewport, "Content", MapW, MapH);
            content.anchorMin = content.anchorMax = new Vector2(0f, 0.5f);
            content.pivot = new Vector2(0f, 0.5f);
            content.anchoredPosition = Vector2.zero;

            var pic = Img(content, "GreyMap", greySprite);
            pic.rectTransform.sizeDelta = new Vector2(MapW, MapH);

            for (int i = 0; i < opened; i++)            // colour spreads over every open level
            {
                var zone = Img(content, "Colour" + (i + 1), zoneSprites[i]);
                PlaceRect(zone.rectTransform, zoneRects[i], new Vector2(0.5f, 0.5f));
                // the newly unlocked next level starts grey; its colour fades in after the litter vanishes
                if (victoryReveal > 0 && i == victoryReveal)
                {
                    zoneGroups[i] = zone.gameObject.AddComponent<CanvasGroup>();
                    zoneGroups[i].alpha = 0f;
                }
            }

            for (int lv = 1; lv <= 4; lv++) BuildStop(lv, lv <= opened);
            for (int i = 0; i < 4; i++) BuildTrash(i);
            BuildVictoryReveal(victoryReveal);

            // rollers sit outside the unroll window (not clipped), on top of the map
            rollLeft = Roll(mapView, "RollerLeft", rollLeftSprite);
            rollRight = Roll(mapView, "RollerRight", rollRightSprite);

            labels = Node(mapView, "Labels", MapW, MapH);
            labelsGroup = labels.gameObject.AddComponent<CanvasGroup>();
            labelsGroup.alpha = 0f;
            labelsGroup.blocksRaycasts = false;
            for (int i = 0; i < 4; i++)
                Txt(labels, "Name" + (i + 1), Names[i], 34, Color.white, ToMap(NamePos[i].x, NamePos[i].y), new Vector2(620f, 50f));

            // the blue "Map" word at the top of the page (same style as the Loading page's word); hidden until
            // the scroll has unrolled, then it fades in together with the level names
            if (titleSprite != null)
            {
                titleImage = Img(transform, "MapTitle", titleSprite);
                var tr = titleImage.rectTransform;
                tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1f);
                tr.pivot = new Vector2(0.5f, 1f);
                float th = 125f;
                tr.sizeDelta = new Vector2(th * titleSprite.rect.width / titleSprite.rect.height, th);
                tr.anchoredPosition = new Vector2(0f, -50f);
                titleImage.preserveAspect = true;
                titleImage.color = new Color(1f, 1f, 1f, 0f);
            }

            BuildBackButton();
            BuildNextButton();
            Layout(0f);
        }

        void Start()
        {
            MusicPlayer.EnsureForestAmbience(gameObject);
            StartCoroutine(Play());
            if (victoryReveal > 0) StartCoroutine(PlayVictoryReveal());
        }

        // Test helper: on the Map page press F9 to replay the "litter disappears -> next level colour" reveal
        // for the most recently cleared level without playing through it again.
        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F9) || cleared < 1 || LoadingScreen.Busy) return;
            VictoryState.PendingMapReveal = Mathf.Clamp(cleared, 1, 4);
            LoadingScreen.Go(SceneManager.GetActiveScene().name);
        }

        // full size in the middle of the screen; only shrinks if the window is too narrow for the scroll
        void LateUpdate()
        {
            var r = ((RectTransform)transform).rect;
            if (r.width <= 0f || r.height <= 0f) return;
            float s = Mathf.Min(1f, (r.width - 20f) / MapW);
            mapView.localScale = new Vector3(s, s, 1f);
        }

        void Layout(float t)
        {
            revealT = t;
            float w = Mathf.Max(MapW * revealT, 128f);   // at least two corner radii, so the rounded ends never collapse
            // the window ends under the right roller's body, so its straight cut edge never shows
            // once fully open the window reaches the right edge, so the map is filled all the way under the roller
            float hide = (rollRight != null && revealT < 1f) ? rollRight.rectTransform.sizeDelta.x * 0.4f : 0f;
            viewport.sizeDelta = new Vector2(Mathf.Max(w - hide, 1f), MapH);
            // both rollers live inside the rounded window, measured from its left edge (pivot is the left edge)
            if (rollLeft != null)
                rollLeft.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            if (rollRight != null)
                rollRight.rectTransform.anchoredPosition = new Vector2(w - rollRight.rectTransform.sizeDelta.x, 0f);
        }

        IEnumerator Play()
        {
            yield return null;
            if (scrollSound != null)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                // The map unfolding itself is the main sound here; keep it well above the ambience.
                source.PlayOneShot(scrollSound, 1f);
            }
            float dur = 1.6f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                Layout(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur)));
                yield return null;
            }
            Layout(1f);
            // the two rollers stay on top of the map, so the scene pictures can run under them
            for (float f = 0f; f < 0.3f; f += Time.unscaledDeltaTime)
            {
                float a = Mathf.Clamp01(f / 0.3f);
                labelsGroup.alpha = a;
                if (titleImage != null) titleImage.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }
            labelsGroup.alpha = 1f;
            if (titleImage != null) titleImage.color = Color.white;
            // the Next button appears after the scroll opens; when the map is showing the
            // "litter disappears" reveal, PlayVictoryReveal reveals it after that instead
            if (cleared >= 4 && victoryReveal <= 0 && nextButtonGroup != null) yield return RevealNextButton();
        }

        IEnumerator RevealNextButton()
        {
            nextButtonGroup.blocksRaycasts = false;
            nextButtonGroup.interactable = false;
            const float dur = 0.35f;
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
                nextButtonGroup.alpha = k;
                if (nextButtonRt != null) nextButtonRt.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, k);
                yield return null;
            }
            nextButtonGroup.alpha = 1f;
            nextButtonGroup.blocksRaycasts = true;
            nextButtonGroup.interactable = true;
            if (nextButtonRt != null) nextButtonRt.localScale = Vector3.one;
        }

        // Build the temporary overlays that let the player see the result of the level they just finished:
        // the old coloured litter on the cleared level, and a grey copy of the newly unlocked next level.
        void BuildVictoryReveal(int level)
        {
            if (level < 1 || level > 4 || level > cleared) return;

            revealOldTrash = Node(content, "VictoryOldTrash", MapW, MapH);
            if (trashSprites != null)
            {
                foreach (var t in Trash[level - 1])
                {
                    if (t.sprite >= trashSprites.Length || trashSprites[t.sprite] == null) continue;
                    var s = trashSprites[t.sprite];
                    var im = Img(revealOldTrash, "OldLitter", s);
                    float h = t.h * S, w = h * s.rect.width / s.rect.height;
                    im.rectTransform.sizeDelta = new Vector2(w, h);
                    im.rectTransform.anchoredPosition = ToMap(t.x, t.y);
                    im.preserveAspect = true;
                    im.raycastTarget = false;
                }
            }

            int next = level + 1;
            if (next > 4 || next > cleared + 1) return;
            revealGreyNext = Node(content, "VictoryGreyNext", MapW, MapH);
            var parts = Node(revealGreyNext, "Parts", MapW, MapH);
            if (partLevels != null && partGreySprites != null)
            {
                for (int k = 0; k < partLevels.Length; k++)
                {
                    if (partLevels[k] != next) continue;
                    if (k >= partGreySprites.Length || partGreySprites[k] == null) continue;
                    var im = Img(parts, "GreyPart", partGreySprites[k]);
                    im.raycastTarget = false;
                    PlaceRect(im.rectTransform, partRects[k], partPivots[k]);
                }
            }
            if (trashGreySprites != null)
            {
                foreach (var t in Trash[next - 1])
                {
                    if (t.sprite >= trashGreySprites.Length || trashGreySprites[t.sprite] == null) continue;
                    var s = trashGreySprites[t.sprite];
                    var im = Img(revealGreyNext, "GreyLitter", s);
                    float h = t.h * S, w = h * s.rect.width / s.rect.height;
                    im.rectTransform.sizeDelta = new Vector2(w, h);
                    im.rectTransform.anchoredPosition = ToMap(t.x, t.y);
                    im.preserveAspect = true;
                    im.raycastTarget = false;
                }
            }
            revealGreyGroup = revealGreyNext.gameObject.AddComponent<CanvasGroup>();
            revealGreyGroup.blocksRaycasts = false;
            revealGreyGroup.interactable = false;
        }

        IEnumerator PlayVictoryReveal()
        {
            // wait until the scroll has unrolled and its labels are visible
            yield return new WaitForSecondsRealtime(1.95f);

            // 1) the litter of the just-cleared level pops and disappears
            if (revealOldTrash != null)
            {
                var imgs = revealOldTrash.GetComponentsInChildren<Image>();
                const float dur = 0.9f;
                for (float time = 0f; time < dur; time += Time.unscaledDeltaTime)
                {
                    for (int i = 0; i < imgs.Length; i++)
                    {
                        var im = imgs[i];
                        if (im == null) continue;
                        float local = Mathf.Clamp01((time - i * 0.1f) / 0.55f);
                        var c = im.color; c.a = 1f - local; im.color = c;
                        float sc = 1f - local * 0.8f;
                        im.transform.localScale = new Vector3(sc, sc, 1f);
                    }
                    yield return null;
                }
                Destroy(revealOldTrash.gameObject);
                revealOldTrash = null;
            }
            yield return new WaitForSecondsRealtime(0.15f);

            // 2) the next level: grey overlay fades away while its colour fades in
            CanvasGroup nextColour = (zoneGroups != null && victoryReveal >= 0 && victoryReveal < zoneGroups.Length)
                ? zoneGroups[victoryReveal] : null;
            if (revealGreyGroup != null || nextColour != null)
            {
                float dur = 0.95f;
                for (float time = 0f; time < dur; time += Time.unscaledDeltaTime)
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / dur));
                    if (revealGreyGroup != null) revealGreyGroup.alpha = 1f - t;
                    if (nextColour != null) nextColour.alpha = t;
                    yield return null;
                }
                if (revealGreyGroup != null) revealGreyGroup.alpha = 0f;
                if (nextColour != null) nextColour.alpha = 1f;
            }
            if (revealGreyNext != null)
            {
                Destroy(revealGreyNext.gameObject);
                revealGreyNext = null;
            }
            // only now (after the litter has disappeared) let the final Next button appear
            if (cleared >= 4 && nextButtonGroup != null) yield return RevealNextButton();
        }

        void BuildStop(int level, bool isOpen)
        {
            var holder = Node(content, "Level" + level, MapW, MapH);
            var stop = holder.gameObject.AddComponent<MapStop>();
            stop.open = isOpen;
            int idx = level - 1;
            stop.onClick = () => OnStop(idx);
            int count = 0;
            for (int k = 0; k < partLevels.Length; k++) if (partLevels[k] == level) count++;
            stop.parts = new RectTransform[count];
            stop.scales = new float[count];
            int n = 0;
            for (int k = 0; k < partLevels.Length; k++)
            {
                if (partLevels[k] != level) continue;
                var im = Img(holder, "Part" + (n + 1), isOpen ? partSprites[k] : partGreySprites[k]);
                im.raycastTarget = true;
                im.alphaHitTestMinimumThreshold = 0.5f;   // only the drawn object reacts, not its empty corners
                PlaceRect(im.rectTransform, partRects[k], partPivots[k]);
                stop.parts[n] = im.rectTransform;
                stop.scales[n] = partScales[k];
                n++;
            }
        }

        void BuildTrash(int i)
        {
            if (i < cleared) return;                    // cleared level: clean, no litter
            bool grey = i > cleared;                    // locked level: grey litter
            // level 3's cut-out is only the sea: its three litter icons sit on the sand but should still grow
            // together with the sea when the beach is hovered, so they hang under the sea part
            RectTransform parentRt = content;
            Vector2 pivotMap = Vector2.zero, centerLocal = Vector2.zero;
            if (i == 2)
            {
                var holder = content.Find("Level3") as RectTransform;
                int k = System.Array.IndexOf(partLevels, 3);
                if (holder != null && k >= 0 && holder.childCount > 0)
                {
                    var part = holder.GetChild(0) as RectTransform;
                    if (part != null)
                    {
                        parentRt = part;
                        var r = partRects[k];
                        pivotMap = new Vector2(r.x + part.pivot.x * r.width, r.y + (1f - part.pivot.y) * r.height);
                        centerLocal = new Vector2((0.5f - part.pivot.x) * r.width * S, (0.5f - part.pivot.y) * r.height * S);
                    }
                }
            }
            foreach (var t in Trash[i])
            {
                var arr = grey ? trashGreySprites : trashSprites;
                if (arr == null || t.sprite >= arr.Length || arr[t.sprite] == null) continue;
                var s = arr[t.sprite];
                var im = Img(parentRt, "Litter", s);
                float h = t.h * S, w = h * s.rect.width / s.rect.height;
                im.rectTransform.sizeDelta = new Vector2(w, h);
                if (parentRt == content)
                {
                    im.rectTransform.anchoredPosition = ToMap(t.x, t.y);
                }
                else
                {
                    Vector2 local = new Vector2((t.x - pivotMap.x) * S, (pivotMap.y - t.y) * S);
                    im.rectTransform.anchoredPosition = local - centerLocal;
                }
                im.preserveAspect = true;
                if (i == 2) im.gameObject.AddComponent<FloatOnWater>();   // level 3: litter floats on the sea
            }
        }

        void BuildBackButton()
        {
            // Green "Back" pill (picture already has the word in it), built the same way as the "?" and
            // gear buttons: Button + ButtonJuice on the root, the picture on a child "Art" -> hover grows.
            var root = new GameObject("BackButton", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            var rt = root.transform as RectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            // a little further left, as requested (this is the map's Back button)
            rt.anchoredPosition = new Vector2(30f, -36f);
            Sprite sp = backSprite != null ? backSprite : goldButton;
            float h = sp != null ? 230f * sp.rect.height / sp.rect.width : 92f;
            rt.sizeDelta = new Vector2(230f, h);

            var art = Img(root.transform, "Art", sp);
            var artRt = art.rectTransform;
            artRt.anchorMin = Vector2.zero; artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero; artRt.offsetMax = Vector2.zero;
            art.preserveAspect = true;
            art.raycastTarget = true;

            var btn = root.AddComponent<Button>(); btn.targetGraphic = art;
            btn.onClick.AddListener(() => LoadingScreen.Go(homeScene));
            var colors = btn.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            var juice = root.AddComponent<ButtonJuice>();
            juice.art = art.rectTransform;
        }

        // Bottom-right "Next" button: only after all four levels are cleared; it opens the final Ending.
        void BuildNextButton()
        {
            var root = new GameObject("NextButton", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            var rt = root.transform as RectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(1f, 0f);
            // lower it so the button overlaps the bottom-right edge of the map scroll
            rt.anchoredPosition = new Vector2(-60f, 6f);

            var sp = goldButton;
            float h = sp != null ? 230f * sp.rect.height / sp.rect.width : 78f;
            rt.sizeDelta = new Vector2(230f, h);

            var art = Img(root.transform, "Art", sp);
            var artRt = art.rectTransform;
            artRt.anchorMin = Vector2.zero; artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero; artRt.offsetMax = Vector2.zero;
            art.preserveAspect = true;
            art.raycastTarget = true;

            var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            // label is a child of Art, so ButtonJuice scales the text together with the button picture
            label.transform.SetParent(art.transform, false);
            var lrt = label.transform as RectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            var txt = label.GetComponent<Text>();
            txt.font = font;
            txt.text = "Next";
            txt.fontSize = 48;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.raycastTarget = false;
            var outline = label.AddComponent<Outline>();
            outline.effectColor = Navy;
            outline.effectDistance = new Vector2(3f, -3f);

            var btn = root.AddComponent<Button>();
            btn.targetGraphic = art;
            // after the last level's map Next, go straight to the End scene without the loading page
            // (the first time, the last story plays before it; it opens the End scene itself)
            btn.onClick.AddListener(() =>
            {
                if (PortalCleanDirector.ShouldPlay()) StoryFade.OpenFromBlack(PortalCleanDirector.SceneName, 0.4f);
                else SceneManager.LoadScene("Ending");
            });
            var colors = btn.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            var juice = root.AddComponent<ButtonJuice>();
            juice.art = art.rectTransform;

            nextButtonRt = rt;
            nextButtonGroup = root.AddComponent<CanvasGroup>();
            if (cleared >= 4)
            {
                nextButtonGroup.alpha = 0f;
                nextButtonGroup.blocksRaycasts = false;
                nextButtonGroup.interactable = false;
                rt.localScale = Vector3.one * 0.75f;
            }
            root.SetActive(cleared >= 4);
        }

        void OnStop(int i)
        {
            if (i > cleared) return;
            // the first click on Level 2, 3 or 4: its story plays once, then it opens the level (see ArriveStory.cs)
            string story = ArriveStory.NextScene(i + 1);
            if (story != null)
            {
                ArriveStory.LevelScene = levelScenes[i];
                StoryFade.OpenFromBlack(story, 0.4f);
                return;
            }
            LoadingScreen.Go(levelScenes[i]);
        }

        // ---------- small helpers ----------

        // r = x, y, w, h in map pixels from the top-left; the RectTransform is placed at its pivot point
        void PlaceRect(RectTransform rt, Rect r, Vector2 pivot)
        {
            rt.pivot = pivot;
            rt.sizeDelta = new Vector2(r.width * S, r.height * S);
            rt.anchoredPosition = ToMap(r.x + pivot.x * r.width, r.y + (1f - pivot.y) * r.height);
        }

        RectTransform Node(Transform parent, string name, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.transform as RectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        Image Roll(Transform parent, string name, Sprite s)
        {
            if (s == null) return null;
            var im = Img(parent, name, s);
            im.rectTransform.sizeDelta = new Vector2(MapW * s.rect.width / ImgW, MapH);
            im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            im.rectTransform.pivot = new Vector2(0f, 0.5f);
            im.rectTransform.anchoredPosition = Vector2.zero;
            return im;
        }

        Image Img(Transform parent, string name, Sprite s)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var im = go.GetComponent<Image>();
            im.sprite = s; im.raycastTarget = false;
            var rt = im.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            return im;
        }

        Text Txt(Transform parent, string name, string text, int size, Color col, Vector2 pos, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text; t.font = font; t.fontSize = size; t.color = col; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var o = go.AddComponent<Outline>();
            o.effectColor = Navy; o.effectDistance = size >= 36 ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            return t;
        }
    }

    // One level on the map. Whether the level is open (colour) or locked (grey), its objects smoothly
    // grow a little while the mouse is over them - the same hover feel as the "?" and gear buttons.
    // Locked levels only give a short wobble when clicked, they never wobble while the mouse just sits on them.
    public class MapStop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public RectTransform[] parts;
        public float[] scales;
        public bool open;
        public System.Action onClick;

        bool over;
        float wobbleT, burst;
        Vector2[] basePos;

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float k = 1f - Mathf.Exp(-14f * dt);
            if (burst > 0f) burst -= dt;
            bool wobbling = burst > 0f;              // only the short click feedback on a locked level
            if (wobbling) wobbleT += dt;
            if (basePos == null || basePos.Length != parts.Length)
            {
                basePos = new Vector2[parts.Length];
                for (int i = 0; i < parts.Length; i++) basePos[i] = parts[i].anchoredPosition;
            }
            for (int i = 0; i < parts.Length; i++)
            {
                var rt = parts[i];
                Vector3 target = over ? new Vector3(scales[i], scales[i], 1f) : Vector3.one;   // grey or colour: hover grows
                if (wobbling)
                {
                    // locked feedback: a fast left-right shake that dies away. It only pushes to the LEFT and
                    // squeezes sideways around the object's own pivot, so the sea cut-out (pivot at its right
                    // edge) never slides over the scroll roller on its right.
                    float decay = Mathf.Clamp01(burst / 0.5f);
                    float s = Mathf.Sin(wobbleT * 62f);
                    rt.anchoredPosition = basePos[i] + new Vector2(-Mathf.Abs(s) * 8f * decay, 0f);
                    rt.localScale = new Vector3(1f + s * 0.05f * decay, 1f, 1f);
                    continue;
                }
                if (rt.anchoredPosition != basePos[i]) rt.anchoredPosition = basePos[i];
                rt.localScale = Vector3.Lerp(rt.localScale, target, k);
            }
        }

        public void OnPointerEnter(PointerEventData e) { over = true; }
        public void OnPointerExit(PointerEventData e) { over = false; }
        public void OnPointerClick(PointerEventData e)
        {
            // The four map level objects keep their previous click sound.
            UiButtonClickSound.PlayMapLevel();
            if (open) { if (onClick != null) onClick(); }
            // locked level: stay still (no shake) - the grey map must not move at all
        }
    }

    // Litter on the sea bobs up and down a little and tilts, like it is floating.
    public class FloatOnWater : MonoBehaviour
    {
        RectTransform rt; Vector2 basePos; float phase;
        void Start() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; phase = Random.value * 6.28f; }
        void Update()
        {
            float t = Time.unscaledTime * 1.6f + phase;
            rt.anchoredPosition = basePos + new Vector2(0f, Mathf.Sin(t) * 3f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.8f + 1f) * 6f);
        }
    }
}
