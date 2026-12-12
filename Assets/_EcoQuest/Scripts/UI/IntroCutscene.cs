using System.Collections;
using UnityEngine;

public class IntroCutscene : MonoBehaviour
{
    public Transform tayin;          // the girl
    public Animator tayinAnimator;   // her Animator (switched off during the intro, the script swaps pictures itself)
    public Transform portalCenter;   // the invisible point on the heart
    public float walkSpeed = 3f;     // how fast she walks
    public float suckTime = 0.6f;    // how long the "sucked in" part takes (smaller = faster)
    public EcoQuest.TitleReveal titleReveal;   // the title that falls in after she disappears

    [Header("Pictures")]
    public Sprite[] walkFrames;      // 12-frame walk cycle (legs and arm swing forward and back)
    public Sprite standSprite;       // legs straight
    public Sprite backSprite;        // seen from behind, looking at the portal
    public Sprite surprisedSprite;   // seen from behind, with "!"
    public float frameTime = 0.06f;  // how long each walking frame shows (0.06 = about 16 frames per second)

    private SpriteRenderer sr;

    IEnumerator Start()
    {
        sr = tayin.GetComponent<SpriteRenderer>();
        bool usePictures = walkFrames != null && walkFrames.Length > 0 && standSprite != null;
        if (usePictures && tayinAnimator != null) tayinAnimator.enabled = false;

        // 1. Walk to the spot under the heart, playing the walk cycle frame by frame
        if (!usePictures)
        {
            tayinAnimator.SetBool("IsGrounded", true);
            tayinAnimator.SetFloat("Speed", 1f);
        }
        Vector3 stop = new Vector3(portalCenter.position.x, tayin.position.y, 0f);
        float baseY = tayin.position.y;
        float walked = 0f;
        while (Mathf.Abs(tayin.position.x - stop.x) > 0.05f)
        {
            float x = Mathf.MoveTowards(tayin.position.x, stop.x, walkSpeed * Time.deltaTime);
            walked += Time.deltaTime;
            if (usePictures)
            {
                int frame = Mathf.FloorToInt(walked / frameTime) % walkFrames.Length;
                sr.sprite = walkFrames[frame];   // the frames already include the up-and-down body movement
            }
            tayin.position = new Vector3(x, baseY, 0f);
            yield return null;
        }
        tayin.position = new Vector3(stop.x, baseY, 0f);
        if (usePictures) sr.sprite = standSprite;
        else tayinAnimator.SetFloat("Speed", 0f);
        yield return new WaitForSeconds(0.2f);

        // 2. Turn around to face the portal
        if (backSprite != null)
        {
            SetSprite(backSprite);
            yield return new WaitForSeconds(0.6f);
        }

        // 3. Surprised: "!" and a small jump
        if (surprisedSprite != null)
        {
            SetSprite(surprisedSprite);
            Vector3 p = tayin.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
            {
                tayin.position = p + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.3f;
                yield return null;
            }
            tayin.position = p;
            yield return new WaitForSeconds(0.35f);
            // the "!" goes away, then she is pulled in
            if (backSprite != null) SetSprite(backSprite);
            yield return new WaitForSeconds(0.1f);
        }
        else
        {
            yield return new WaitForSeconds(0.3f);
        }

        // 4. Sucked in: fly to the heart, spin, shrink and fade out
        Vector3 from = tayin.position;
        Vector3 startScale = tayin.localScale;
        for (float t = 0f; t < 1f; t += Time.deltaTime / suckTime)
        {
            float e = t * t;   // slow at first, then faster
            tayin.position = Vector3.Lerp(from, portalCenter.position, e);
            tayin.localScale = Vector3.Lerp(startScale, Vector3.zero, e);
            tayin.Rotate(0f, 0f, 720f * Time.deltaTime);
            sr.color = new Color(1f, 1f, 1f, 1f - e);
            yield return null;
        }
        tayin.gameObject.SetActive(false);

        // 5. Show the title: words fall in, then the characters and flowers appear
        if (titleReveal != null) titleReveal.Play();
    }

    // Change the picture but keep her feet on the same spot (pictures have different sizes)
    void SetSprite(Sprite s)
    {
        float feet = sr.bounds.min.y;
        float centreX = sr.bounds.center.x;
        sr.sprite = s;
        tayin.position += new Vector3(centreX - sr.bounds.center.x, feet - sr.bounds.min.y, 0f);
    }
}
