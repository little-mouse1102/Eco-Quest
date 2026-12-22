using System.Collections;
using UnityEngine;

namespace EcoQuest
{
    // Part C of the ending: the team walks in one by one, turns to the front with a hop,
    // and their name appears under their feet. At the end they stand in a row like a group photo.
    public class CreditsRoll : MonoBehaviour
    {
        [System.Serializable]
        public class Member
        {
            public string name;
            public Sprite walk;     // side view, facing right
            public Sprite walk2;    // the same, with the other leg forward
            public Sprite[] steps;  // walk cycle: stride, two in-betweens, standing (legs together)
            public Sprite front;    // front pose
            public float scale = 1f;  // a little bigger or smaller, to match the others' look
        }

        [Header("Team (left to right in the final photo)")]
        public Member[] members;
        public float[] spots = { -4.6f, -2.3f, 0f, 2.3f, 4.6f };   // where each one stops (x)
        public float height = 2.4f;          // how tall each person is (units)
        public float feetY = -4.0f;          // the grass line their feet stand on (same as Tayin and Ashi)
        public float enterFrom = 8.8f;       // they start just outside the screen (x)
        public float walkSpeed = 3.6f;       // units per second
        public float stepRate = 3.2f;        // steps per second (the little bounce)
        public float nextAfter = 0.35f;
        public float frameTime = 0.065f;     // how long each walk picture shows (like the Login girl)
        public int[] stepOrder = { 0, 1, 2, 3, 2, 1 };   // stride, legs come together, pass, open to the next stride
        public float walkHeight = 0.93f;     // walking pictures have bigger heads, so they are drawn a bit smaller      // the next person starts this long after one arrives

        [Header("Text")]
        public Font font;
        public string heading = "Made by";
        public float headingY = 1.25f;
        public float headingSize = 0.14f;    // bigger = larger "Made by"
        public float nameY = -4.55f;
        public float nameMaxWidth = 2.1f;    // names shrink to fit so they never touch each other
        public Color textColor = Color.white;
        public Color outlineColor = new Color(0.15f, 0.22f, 0.36f);

        [Header("Sound")]
        public AudioClip popSound;
        AudioSource audioSource;
        AudioClip poseSparkle;
        float nameScale = 1f;

        void Awake()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            poseSparkle = Resources.Load<AudioClip>("CreditsPoseSparkle");
        }

        public IEnumerator Play()
        {
            // one size for every name: the longest name decides, so all names look the same size
            nameScale = 1f;
            foreach (var mm in members)
                if (mm != null) nameScale = Mathf.Min(nameScale, Fit(mm.name, 0.065f, nameMaxWidth));

            var head = MakeText(heading, new Vector3(0f, headingY, 0f), headingSize, 9);
            yield return StartCoroutine(PopIn(head.transform, 1f));

            // nobody walks past someone already standing: the spots nearest the middle are filled first,
            // taking turns from the left and the right (middle one comes from the left)
            var left = new System.Collections.Generic.List<int>();
            var right = new System.Collections.Generic.List<int>();
            for (int i = 0; i < members.Length && i < spots.Length; i++)
                if (members[i] != null && members[i].walk != null) (spots[i] <= 0f ? left : right).Add(i);
            left.Sort((a, b) => spots[b].CompareTo(spots[a]));    // 0, -2.3, -4.6
            right.Sort((a, b) => spots[a].CompareTo(spots[b]));   // 2.3, 4.6
            int li = 0, ri = 0;
            bool fromLeft = true;
            while (li < left.Count || ri < right.Count)
            {
                if (fromLeft && li >= left.Count) fromLeft = false;
                if (!fromLeft && ri >= right.Count) fromLeft = true;
                int i = fromLeft ? left[li++] : right[ri++];
                yield return StartCoroutine(WalkIn(members[i], spots[i], fromLeft ? -enterFrom : enterFrom));
                yield return new WaitForSeconds(nextAfter);
                fromLeft = !fromLeft;
            }
        }

        IEnumerator WalkIn(Member m, float spotX, float startX)
        {
            var go = new GameObject("Credit_" + m.name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = m.walk;
            sr.sortingOrder = 7;
            sr.flipX = startX > spotX;                       // pictures face right; walking left needs a flip
            float tall = height * (m.scale > 0f ? m.scale : 1f);
            float s = tall * walkHeight / m.walk.bounds.size.y;
            Vector3 size = new Vector3(s, s, 1f);
            go.transform.localScale = size;
            float half = m.walk.bounds.extents.y * s;
            Vector3 ground = new Vector3(spotX, feetY + half, 0f);

            bool hasSteps = m.steps != null && m.steps.Length >= 4;
            Sprite side = hasSteps ? m.steps[3] : m.walk;
            var rig = CreditWalkRig.Create(sr, side);
            float distance = Mathf.Abs(spotX - startX);
            float duration = distance / Mathf.Max(.01f, walkSpeed);
            const float stepFraction = .29f;
            float stepLength = tall * walkHeight * stepFraction;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                // Ease out over the last step, keeping the original arrival time.
                float u = t / duration;
                float tail = Mathf.Min(.5f, stepLength / distance);
                float end = Mathf.Max(0, u - (1 - tail));
                float progress = (u - .5f * end * end / tail) / (1 - .5f * tail);
                go.transform.position = new Vector3(Mathf.Lerp(startX, spotX, progress), ground.y, 0);
                if (rig != null)
                {
                    float steps = distance * progress / stepLength;
                    float weight = Mathf.SmoothStep(0, 1, distance * (1 - progress) / stepLength);
                    rig.Pose(steps, side.rect.height * stepFraction, weight);
                }
                else if (hasSteps)
                    sr.sprite = m.steps[stepOrder[(int)(t / frameTime) % stepOrder.Length]];
                else if (m.walk2 != null) sr.sprite = ((int)(t * stepRate)) % 2 == 0 ? m.walk : m.walk2;
                yield return null;
            }
            go.transform.position = ground;
            if (rig != null) rig.Pose(0, 0, 0);
            else sr.sprite = side;

            // crouch a little
            for (float e = 0f; e < 0.12f; e += Time.deltaTime)
            {
                float q = Mathf.Sin(e / 0.12f * Mathf.PI * 0.5f) * 0.12f;
                go.transform.localScale = new Vector3(s * (1f + q), s * (1f - q), 1f);
                go.transform.position = ground - new Vector3(0f, half * q, 0f);
                yield return null;
            }

            // hop up and turn to the front at the top
            Sprite front = m.front != null ? m.front : m.walk;
            float fs = tall / front.bounds.size.y;
            float fhalf = front.bounds.extents.y * fs;
            Vector3 fground = new Vector3(spotX, feetY + fhalf, 0f);
            bool turned = false;
            const float hop = 0.42f, h = 0.55f;
            for (float e = 0f; e < hop; e += Time.deltaTime)
            {
                float k = e / hop;
                if (!turned && k >= 0.5f)
                {
                    turned = true;
                    if (rig != null)
                    {
                        rig.gameObject.SetActive(false);
                        Destroy(rig.gameObject);
                        sr.enabled = true;
                    }
                    sr.sprite = front;
                    sr.flipX = false;
                    Play(poseSparkle != null ? poseSparkle : popSound);
                }
                float sc = turned ? fs : s;
                float baseY = turned ? fground.y : ground.y;
                float st = 0.08f * (1f - Mathf.Sin(k * Mathf.PI));
                go.transform.localScale = new Vector3(sc * (1f - st), sc * (1f + st), 1f);
                go.transform.position = new Vector3(spotX, baseY + 4f * h * k * (1f - k), 0f);
                yield return null;
            }
            go.transform.localScale = new Vector3(fs, fs, 1f);
            go.transform.position = fground;

            // land with a squash, and the name pops up under the feet
            var label = MakeText(m.name, new Vector3(spotX, nameY, 0f), 0.065f, 9);
            StartCoroutine(PopIn(label.transform, nameScale));
            for (float e = 0f; e < 0.16f; e += Time.deltaTime)
            {
                float q = Mathf.Sin(e / 0.16f * Mathf.PI) * 0.12f;
                go.transform.localScale = new Vector3(fs * (1f + q), fs * (1f - q), 1f);
                go.transform.position = fground - new Vector3(0f, fhalf * q, 0f);
                yield return null;
            }
            go.transform.localScale = new Vector3(fs, fs, 1f);
            go.transform.position = fground;
            StartCoroutine(Breathe(go.transform, fs, fground, fhalf));
        }

        // a gentle idle so they do not look frozen in the group photo
        IEnumerator Breathe(Transform t, float s, Vector3 ground, float half)
        {
            float off = Random.Range(0f, 6f);
            for (float e = 0f; ; e += Time.deltaTime)
            {
                float q = Mathf.Sin(e * 2.4f + off) * 0.015f;
                t.localScale = new Vector3(s * (1f - q), s * (1f + q), 1f);
                t.position = ground + new Vector3(0f, half * q, 0f);
                yield return null;
            }
        }

        IEnumerator PopIn(Transform t, float target)
        {
            t.gameObject.SetActive(true);
            for (float e = 0f; e < 0.3f; e += Time.deltaTime)
            {
                float k = e / 0.3f;
                float s = k < 0.7f ? Mathf.Lerp(0f, 1.15f, k / 0.7f) : Mathf.Lerp(1.15f, 1f, (k - 0.7f) / 0.3f);
                t.localScale = Vector3.one * target * s;
                yield return null;
            }
            t.localScale = Vector3.one * target;
        }

        // how much to shrink a line of text so it is no wider than maxWidth
        float Fit(string text, float charSize, float maxWidth)
        {
            if (font == null) return 1f;
            font.RequestCharactersInTexture(text, 100);
            float w = 0f;
            foreach (char ch in text)
                if (font.GetCharacterInfo(ch, out CharacterInfo info, 100)) w += info.advance;
            w *= charSize * 0.1f;                       // TextMesh: world size = pixels x characterSize / 10
            return w > maxWidth ? maxWidth / w : 1f;
        }

        // white text with a dark outline (eight shadow copies around it)
        GameObject MakeText(string text, Vector3 pos, float charSize, int order)
        {
            var root = new GameObject("Text_" + text);
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            float o = charSize * 0.9f;
            Vector2[] offs = { new Vector2(-o, 0), new Vector2(o, 0), new Vector2(0, -o), new Vector2(0, o),
                               new Vector2(-o, -o), new Vector2(o, o), new Vector2(-o, o), new Vector2(o, -o) };
            foreach (var d in offs) Line(root.transform, text, d, charSize, outlineColor, order);
            Line(root.transform, text, Vector2.zero, charSize, textColor, order + 1);
            root.transform.localScale = Vector3.zero;
            return root;
        }

        void Line(Transform parent, string text, Vector2 off, float charSize, Color c, int order)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = off;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = font;
            tm.fontSize = 100;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            if (font != null) mr.sharedMaterial = font.material;
            mr.sortingOrder = order;
        }

        void Play(AudioClip clip)
        {
            if (clip != null && audioSource != null) audioSource.PlayOneShot(clip);
        }
    }
}
