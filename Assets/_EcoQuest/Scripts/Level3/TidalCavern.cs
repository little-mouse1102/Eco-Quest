using UnityEngine;

namespace EcoQuest
{
    public sealed class TidalCavern : MonoBehaviour
    {
        [SerializeField] private Level1Game level;
        [SerializeField] private Transform water;
        [SerializeField] private Transform[] hiddenRocks;
        [SerializeField] private float dryHeight;
        [SerializeField] private float floodHeight;
        [SerializeField] private AudioClip tideLoop;
        [SerializeField] private float tideLoopVolume = .35f;

        // Optional local basin. The original caverns flood across the whole map.
        [SerializeField] private BoxCollider2D basin;
        [SerializeField] private FloatingCrate tideCrate;
        [SerializeField] private FloatingCrate counterweight;

        private bool InBasin(float x) =>
            basin == null || (x >= basin.bounds.min.x && x <= basin.bounds.max.x);

        private SnowHoist snowHoist;
        private Rigidbody2D playerBody;
        private Collider2D playerShape;
        private Vector3 waterStart;
        private Vector2 lastPosition;
        private float elapsed;
        private float stillTime;
        private bool waiting;
        private AudioSource tideAudio;

        public float Elapsed => elapsed;

        public void RestoreElapsed(float value) => elapsed = Mathf.Max(0f, value);

        private void Start()
        {
            if (counterweight != null) snowHoist = FindObjectOfType<SnowHoist>();
            playerBody = level.Player.GetComponent<Rigidbody2D>();
            playerShape = level.Player.GetComponent<Collider2D>();
            lastPosition = playerBody.position;
            waterStart = water.localPosition;

            if (tideLoop != null)
            {
                tideAudio = gameObject.AddComponent<AudioSource>();
                tideAudio.clip = tideLoop;
                tideAudio.loop = true;
                tideAudio.volume = 0f;
                tideAudio.playOnAwake = false;
                tideAudio.Play();
            }
        }

        private void Update() => Advance(Time.deltaTime);

        private void Advance(float delta)
        {
            if (delta <= 0f) return;
            elapsed += delta;
            float phase = Mathf.Repeat(elapsed, 30f);
            bool active = elapsed >= 30f && phase < 12f;
            float tide = active ? Mathf.Clamp01(Mathf.Min(phase, 12f - phase) / 4f) : 0f;
            float surface = Mathf.Lerp(dryHeight, floodHeight, tide);
            if (tideCrate != null) tideCrate.SetWaterHeight(surface);
            if (counterweight != null) counterweight.SetWaterHeight(surface);
            water.localPosition = waterStart + Vector3.up * (surface - dryHeight);

            if (tideAudio != null)
                tideAudio.volume = Mathf.MoveTowards(tideAudio.volume, active ? tideLoopVolume : 0f,
                    delta * .5f);

            if (waiting && !active)
            {
                waiting = false;
                level.SetTideWaiting(false);
            }
            else if (!waiting && active)
            {
                bool girlInWater = InBasin(playerBody.position.x) && playerShape.bounds.min.y < surface;
                Vector3 dog = level.ashi.transform.position;
                bool ashiInWater = InBasin(dog.x) && dog.y < surface - .06f;
                // The lift may move away under Ashi when Tayin recalls it.
                // If the rider on the pad is safe, recover only the companion.
                if (ashiInWater && !girlInWater && snowHoist != null && snowHoist.PlayerOnPlate)
                {
                    float behind = level.Player.IsFacingRight ? -.55f : .55f;
                    level.ashi.RestorePosition(new Vector2(playerBody.position.x + behind, playerShape.bounds.min.y));
                }
                else if (girlInWater || ashiInWater)
                {
                    waiting = true;
                    stillTime = 0f;
                    level.SetTideWaiting(true, girlInWater);   // tell the level whether the girl herself was reached
                }
            }

            Vector2 position = playerBody.position;
            bool nearRock = false;
            foreach (Transform rock in hiddenRocks)
            {
                if (rock.gameObject.activeInHierarchy &&
                    Mathf.Abs(rock.position.x - position.x) <= 1.25f &&
                    Mathf.Abs(rock.position.y - playerShape.bounds.min.y) <= .9f)
                {
                    nearRock = true;
                    break;
                }
            }
            bool moving = (position - lastPosition).sqrMagnitude > .000001f ||
                playerBody.velocity.sqrMagnitude > .01f || !level.Player.IsGrounded;
            lastPosition = position;
            stillTime = !waiting && nearRock && !moving ? stillTime + delta : 0f;
            level.ashi.SetTideCue(!waiting && phase >= 25f, stillTime >= 3f);
        }
    }
}
