using System.Collections;
using UnityEngine;

namespace EcoQuest
{
    // Plays after Tayin is pulled into the portal:
    // "Eco" and "Quest" fall into place one after the other,
    // then the flowers and leaves burst out from behind the title.
    public class TitleReveal : MonoBehaviour
    {
        [Header("Title words")]
        public Transform eco;
        public Transform quest;
        public float dropHeight = 8f;      // how far above its place each word starts
        public float dropTime = 0.55f;     // how long each word takes to fall
        public float questDelay = 0.3f;    // "Quest" starts a little after "Eco"

        [Header("Flowers and leaves")]
        public Transform[] decorations;
        public float bloomTime = 0.5f;     // how long each piece takes to pop out
        public float bloomGap = 0.05f;     // small gap between pieces, so they come out one by one

        [Header("Characters on the words")]
        public Sprite tayinClimb;          // Tayin climbing (back view)
        public Sprite tayinJump;           // Tayin jumping
        public float climbTime = 1.1f;     // how long Tayin takes to climb up the E
        public float peekTime = 0.5f;      // how long Ashi takes to peek over the Q

        [Header("Sounds (optional)")]
        public AudioClip landSound;
        public AudioClip bloomSound;

        private Vector3 ecoPlace, questPlace, ecoSize, questSize;
        private Vector3[] decoPlace, decoSize;
        private Transform[] characters;        // Tayin and Ashi sitting on the words
        private Vector3[] charPlace, charSize;
        private float[] decoAngle;

        void Awake()
        {
            // Remember where everything was placed in the editor, then hide it until Play() is called.
            ecoPlace = eco.position; ecoSize = eco.localScale;
            questPlace = quest.position; questSize = quest.localScale;
            eco.gameObject.SetActive(false);
            quest.gameObject.SetActive(false);

            // Characters sitting on the words (children of Eco / Quest) stay hidden
            // while the words fall, and pop out after they land.
            var found = new System.Collections.Generic.List<Transform>();
            foreach (Transform c in eco) found.Add(c);
            foreach (Transform c in quest) found.Add(c);
            characters = found.ToArray();
            charPlace = new Vector3[characters.Length];
            charSize = new Vector3[characters.Length];
            for (int i = 0; i < characters.Length; i++)
            {
                charPlace[i] = characters[i].localPosition;
                charSize[i] = characters[i].localScale;
                characters[i].gameObject.SetActive(false);
            }

            // Use every flower and leaf inside the "Decorations" object, so pieces can be
            // added, duplicated or deleted in the editor without updating this list by hand.
            Transform parent = transform.Find("Decorations");
            if (parent != null)
            {
                decorations = new Transform[parent.childCount];
                for (int i = 0; i < parent.childCount; i++) decorations[i] = parent.GetChild(i);
            }
            else
            {
                decorations = System.Array.FindAll(decorations, d => d != null);   // skip deleted pieces
            }

            int n = decorations.Length;
            decoPlace = new Vector3[n];
            decoSize = new Vector3[n];
            decoAngle = new float[n];
            for (int i = 0; i < n; i++)
            {
                decoPlace[i] = decorations[i].position;
                decoSize[i] = decorations[i].localScale;
                decoAngle[i] = decorations[i].eulerAngles.z;
                decorations[i].gameObject.SetActive(false);
            }
        }

        public bool Finished { get; private set; }   // true once the whole title animation is done

        public void Play()
        {
            StartCoroutine(Run());
        }

        // the finished title without any animation (after Log out)
        public void ShowAtOnce()
        {
            eco.gameObject.SetActive(true);
            quest.gameObject.SetActive(true);
            foreach (Transform c in characters) c.gameObject.SetActive(true);
            foreach (Transform piece in decorations)
            {
                piece.gameObject.SetActive(true);
                FloatingStone sway = piece.GetComponent<FloatingStone>();
                if (sway != null) sway.enabled = true;
            }
            StartCoroutine(FinishWhenVisible());
        }

        // the buttons pop out only after the loading page has gone
        IEnumerator FinishWhenVisible()
        {
            while (LoadingScreen.Busy) yield return null;
            Finished = true;
        }

        IEnumerator Run()
        {
            StartCoroutine(Drop(eco, ecoPlace, ecoSize));
            yield return new WaitForSeconds(questDelay);
            yield return StartCoroutine(Drop(quest, questPlace, questSize));
            yield return new WaitForSeconds(0.1f);

            // Tayin and Ashi pop out on the words
            for (int i = 0; i < characters.Length; i++)
            {
                // Tayin peeks up from behind the E first and looks around; Ashi peeks from behind the Q a moment later
                if (characters[i].name == "Title_Tayin") StartCoroutine(PeekIn(i, 1.0f, 0.7f, 0f, true, true));
                else if (characters[i].name == "Title_Ashi") StartCoroutine(PeekIn(i, 1.3f, 0.55f, 0.45f, false, false));
                else StartCoroutine(PopIn(i));
            }

            // Burst out from the middle of the title: the old soft magic/chime bloom sound,
            // played a little lower than before so it feels gentle.
            AudioClip bloom = Resources.Load<AudioClip>("TitleBloom");
            PlaySound(bloom != null ? bloom : bloomSound, 0.5f);
            Vector3 middle = (ecoPlace + questPlace) / 2f;
            for (int i = 0; i < decorations.Length; i++)
            {
                StartCoroutine(Bloom(i, middle));
                yield return new WaitForSeconds(bloomGap);
            }
            yield return new WaitForSeconds(bloomTime);
            Finished = true;
        }

        IEnumerator Drop(Transform word, Vector3 place, Vector3 size)
        {
            word.gameObject.SetActive(true);
            Vector3 start = place + Vector3.up * dropHeight;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dropTime)
            {
                word.position = Vector3.Lerp(start, place, t * t);   // falls faster and faster, like gravity
                yield return null;
            }
            word.position = place;
            PlaySound(landSound);

            // Squash a little on landing, then spring back
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                float s = Mathf.Sin(t * Mathf.PI) * 0.15f * (1f - t);
                word.localScale = new Vector3(size.x * (1f + s), size.y * (1f - s), size.z);
                word.position = place + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.25f * (1f - t);
                yield return null;
            }
            word.localScale = size;
            word.position = place;
        }

        IEnumerator Bloom(int i, Vector3 from)
        {
            Transform piece = decorations[i];
            piece.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / bloomTime)
            {
                float e = BackOut(t);   // goes a little too far, then settles: a "pop"
                piece.position = Vector3.LerpUnclamped(from, decoPlace[i], e);
                piece.localScale = decoSize[i] * e;
                piece.rotation = Quaternion.Euler(0f, 0f, decoAngle[i] - 180f * (1f - t));
                yield return null;
            }
            piece.position = decoPlace[i];
            piece.localScale = decoSize[i];
            piece.rotation = Quaternion.Euler(0f, 0f, decoAngle[i]);

            // After popping out, sway gently (if the piece has a FloatingStone)
            FloatingStone sway = piece.GetComponent<FloatingStone>();
            if (sway != null) sway.enabled = true;
        }

        IEnumerator PopIn(int i)
        {
            Transform c = characters[i];
            c.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / bloomTime)
            {
                float e = BackOut(t);   // grows a little too big, then settles
                c.localScale = charSize[i] * e;
                c.localPosition = charPlace[i] + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.3f;   // small hop
                yield return null;
            }
            c.localScale = charSize[i];
            c.localPosition = charPlace[i];
        }

        // Tayin climbs up the front of the "E", jumps onto the top, then sits.
        IEnumerator ClimbIn(int i)
        {
            Transform c = characters[i];
            SpriteRenderer sr = c.GetComponent<SpriteRenderer>();
            if (tayinClimb == null || sr == null) { yield return StartCoroutine(PopIn(i)); yield break; }

            Sprite sit = sr.sprite;
            Vector3 place = charPlace[i], size = charSize[i];
            float k = sit.bounds.size.y * 0.8f / tayinClimb.bounds.size.y;   // climbing pose a bit smaller than sitting
            Vector3 climbEnd = place + Vector3.down * 0.67f;   // hands just over the top of the E
            Vector3 climbStart = climbEnd + Vector3.down * 1.6f;  // bottom of the E

            c.gameObject.SetActive(true);
            sr.sprite = tayinClimb;
            c.localScale = size * k;

            // 1. Climb: move up, arms swap left/right, fade in at the start
            for (float t = 0f; t < 1f; t += Time.deltaTime / climbTime)
            {
                c.localPosition = Vector3.Lerp(climbStart, climbEnd, t) + Vector3.right * Mathf.Sin(t * 30f) * 0.03f;
                sr.flipX = Mathf.FloorToInt(t * climbTime / 0.12f) % 2 == 1;
                sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.15f));
                yield return null;
            }
            sr.flipX = false;
            sr.color = Color.white;

            // 2. Jump up onto the top of the E
            if (tayinJump != null) sr.sprite = tayinJump;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                c.localPosition = Vector3.Lerp(climbEnd, place, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.6f;
                yield return null;
            }

            // 3. Sit down with a small squash
            sr.sprite = sit;
            c.localPosition = place;
            yield return StartCoroutine(Squash(c, size));
        }

        // A character peeks up from behind its letter, then hops over the edge and sits.
        // hiddenDown / peekDown: how far below its final place it starts / peeks (in units).
        IEnumerator PeekIn(int i, float hiddenDown, float peekDown, float delay, bool fadeIn, bool lookAround)
        {
            Transform c = characters[i];
            SpriteRenderer sr = c.GetComponent<SpriteRenderer>();
            if (sr == null) { yield return StartCoroutine(PopIn(i)); yield break; }
            if (delay > 0f) yield return new WaitForSeconds(delay);

            Vector3 place = charPlace[i], size = charSize[i];
            int frontOrder = sr.sortingOrder;
            Vector3 hidden = place + Vector3.down * hiddenDown;   // behind the letter
            Vector3 peek = place + Vector3.down * peekDown;       // only the head above the letter

            c.gameObject.SetActive(true);
            c.localScale = size;
            sr.sortingOrder = 8;                                  // behind the words (10)

            // 1. Slowly peek up (fading in if the letter has gaps she could be seen through)
            for (float t = 0f; t < 1f; t += Time.deltaTime / peekTime)
            {
                c.localPosition = Vector3.Lerp(hidden, peek, 1f - (1f - t) * (1f - t));
                if (fadeIn) sr.color = new Color(1f, 1f, 1f, t);
                yield return null;
            }
            c.localPosition = peek;
            sr.color = Color.white;

            // 2. Pause, or look left and right
            if (lookAround)
            {
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
                {
                    c.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 2f) * 10f);
                    yield return null;
                }
                c.localRotation = Quaternion.identity;
            }
            else
            {
                yield return new WaitForSeconds(0.3f);
            }

            // 3. Hop over the edge: comes to the front at the top of the hop
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                c.localPosition = Vector3.Lerp(peek, place, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.7f;
                if (t > 0.5f) sr.sortingOrder = frontOrder;
                yield return null;
            }
            sr.sortingOrder = frontOrder;
            c.localPosition = place;
            yield return StartCoroutine(Squash(c, size));
        }

        IEnumerator Squash(Transform c, Vector3 size)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.2f)
            {
                float s = Mathf.Sin(t * Mathf.PI) * 0.12f;
                c.localScale = new Vector3(size.x * (1f + s), size.y * (1f - s), size.z);
                yield return null;
            }
            c.localScale = size;
        }

        static float BackOut(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        void PlaySound(AudioClip clip, float volume = 0.7f)
        {
            if (clip != null && Camera.main != null)
                AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, volume);
        }
    }
}
