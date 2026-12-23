using UnityEngine;

namespace TINS.Campaign
{
    // Owned only by the live Geada terrain. No changes to prefab drag, pooled enemies or UI canvases.
    internal sealed class KeplerWeather : MonoBehaviour
    {
        private const float Warning = 2.2f, Gale = 5.5f, Recovery = 2f;
        private const float PlayerGrip = .78f, EnemyGrip = .24f;
        private static readonly int Flow = Shader.PropertyToID("_Flow");
        private static readonly int Focus = Shader.PropertyToID("_Focus");

        private readonly System.Random random = new();
        private KeplerTerrain terrain;
        private CampaignMissionRuntime mission;
        private Transform player;
        private SpriteRenderer snow;
        private Material veil;
        private Vector2 direction;
        private float clock, travel, visibility, gust;

        internal bool Running => isActiveAndEnabled && mission && !mission.IsResolved && mission.FurnaceReady &&
            !CampaignMissionVignette.IsLoading && !CampaignJourneyPopup.IsOpen && Time.timeScale > 0f;

        internal void Initialize(CampaignMissionRuntime owner, KeplerTerrain ground, Transform hero)
        {
            mission = owner;
            terrain = ground;
            player = hero;
            BeginCalm(8f);
            var shader = Resources.Load<Shader>("Geada/KeplerSnow");
            if (!shader)
            {
                Debug.LogError("Kepler: missing snow shader.", this);
                enabled = false;
                return;
            }
            veil = new Material(shader);
            snow = new GameObject("Kepler snow").AddComponent<SpriteRenderer>();
            snow.transform.SetParent(ground.Floor.transform, false);
            snow.sprite = ground.Floor.sprite;
            snow.sharedMaterial = veil;
            snow.sortingLayerName = "HUD";
            snow.sortingOrder = short.MinValue + 1;
            snow.enabled = false;
        }

        private void BeginCalm(float seconds)
        {
            clock = -seconds;
            travel = visibility = gust = 0f;
            // Pick a heading between squalls, never during a warning or a gust.
            direction = new Vector2(random.Next(2) == 0 ? -1f : 1f, -.18f - .42f * (float)random.NextDouble()).normalized;
        }

        private void FixedUpdate()
        {
            if (!Running) return;
            clock += Time.fixedDeltaTime;
            if (clock <= 0f) return;
            if (clock >= Warning + Gale + Recovery)
            {
                BeginCalm(random.Next(13, 20));
                return;
            }

            float fade = 1f - Mathf.SmoothStep(0f, 1f, (clock - Warning - Gale) / Recovery);
            float strength = Mathf.SmoothStep(0f, 1f, (clock - Warning) / .9f) * fade;
            gust = strength * (.88f + .12f * Mathf.Sin(clock * 4.5f));
            visibility = Mathf.SmoothStep(0f, .34f, clock / Warning) * fade + .66f * strength;
            travel += (6f + gust * 16f) * Time.fixedDeltaTime;
        }

        private void LateUpdate()
        {
            if (!snow) return;
            if (!mission || mission.IsResolved || !player)
            {
                snow.enabled = false;
                return;
            }
            // A pause may arrive between a physics step and this camera frame.
            if (!Running) return;
            snow.enabled = visibility > 0f;
            if (!snow.enabled) return;
            veil.SetVector(Flow, new Vector4(direction.x, direction.y, travel, visibility));
            veil.SetVector(Focus, new Vector4(player.position.x, player.position.y, gust, clock));
        }

        internal bool Slippery(Vector2 position) => Running && terrain.IsIce(position);
        internal bool Windy => gust > .001f && Running;

        // Reduce steering and refund the same fraction of drag. Coasting lasts longer without
        // increasing steady walking speed. Limit the refund so a dash or knockback still decays.
        private Vector2 Force(Rigidbody2D body, Vector2 drive, bool onIce, bool hero)
        {
            float grip = !onIce ? 1f : hero ? PlayerGrip : EnemyGrip;
            float drag = body.mass * body.linearDamping;
            if (onIce && drag > 0f)
            {
                var coast = Vector2.ClampMagnitude(body.linearVelocity, hero ? 10f : 6f);
                drive = drive * grip + coast * (drag * (1f - grip));
            }
            float drift = hero ? 2.8f : 4.8f;
            if (onIce) drift *= 1.32f;
            return drive + direction * (gust * drift * grip * drag);
        }

        internal Vector2 WalkForce(Rigidbody2D body, Vector2 drive, bool onIce) =>
            Force(body, drive, onIce, true);

        internal void MoveEnemy(Rigidbody2D body, Vector2 drive)
        {
            if (Running && body.bodyType == RigidbodyType2D.Dynamic)
                drive = Force(body, drive, terrain.IsIce(body.position), false);
            body.AddForce(drive);
        }

        private void OnDisable()
        {
            if (snow) snow.enabled = false;
        }

        private void OnDestroy()
        {
            if (snow) Destroy(snow.gameObject);
            if (veil) Destroy(veil);
        }
    }
}