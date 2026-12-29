using UnityEngine;

namespace TINS.Campaign
{
    // Owned only by the live Geada terrain. No changes to prefab drag, pooled enemies or UI canvases.
    internal sealed class KeplerWeather : MonoBehaviour
    {
        private const float Warning = 5f, Gale = 7.5f, Recovery = 2f;
        private const float PlayerGrip = .50f, EnemyGrip = .24f;
        private static readonly int Flow = Shader.PropertyToID("_Flow");
        private static readonly int Focus = Shader.PropertyToID("_Focus");

        private readonly System.Random random = new();
        private KeplerTerrain terrain;
        private CampaignMissionRuntime mission;
        private Transform player;
        private SpriteRenderer snow;
        private Material veil, skidMaterial;
        private Vector2 direction;
        private float clock, travel, visibility, gust;

        internal bool Started { get; private set; }
        internal int Countdown => Mathf.Clamp(Mathf.CeilToInt(Warning - clock), 1, 5);
        internal bool WarningActive => Running && clock > 0f && clock < Warning;
        private ParticleSystem skates;
        private Vector3 previousPosition;

        internal bool Running => isActiveAndEnabled && mission && !mission.IsResolved && mission.FurnaceReady &&
            !CampaignMissionVignette.IsLoading && !CampaignJourneyPopup.IsOpen && Time.timeScale > 0f;

        private int stage;
        internal void Initialize(CampaignMissionRuntime owner, KeplerTerrain ground, Transform hero, int victories = 1)
        {
            stage = victories;
            mission = owner;
            terrain = ground;
            player = hero;
            previousPosition = hero.position;
            skates = new GameObject("Ice skids").AddComponent<ParticleSystem>();
            skates.transform.SetParent(ground.transform, false);
            skates.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = skates.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = .22f;
            main.startSize = .08f;
            main.startSpeed = 0;
            main.startColor = (Color)new Color32(201, 255, 255, 222);
            main.maxParticles = 25;
            var shape = skates.shape;
            shape.enabled = false;
            var emission = skates.emission;
            emission.enabled = false;
            var renderer = skates.GetComponent<ParticleSystemRenderer>();
            renderer.sortingLayerName = "Player";
            renderer.sortingOrder = 2;
            var shaderForIce = Shader.Find("Sprites/Default");
            if (shaderForIce) renderer.sharedMaterial = skidMaterial = new Material(shaderForIce);
            BeginCalm(stage == 3 ? 6f : 14f);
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
            if (!Running || stage == 0) return;
            clock += Time.fixedDeltaTime;
            if (clock <= 0f) return;
            if(clock>=Warning)Started=true;
            if (clock >= Warning + Gale + Recovery)
            {
                BeginCalm(stage == 3 ? random.Next(8, 13) : random.Next(21, 30));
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
            Vector3 travelDelta = player.position - previousPosition;
            if (travelDelta.sqrMagnitude > .015f)
            {
                if (terrain.IsIce(player.position))
                {
                    var p = new ParticleSystem.EmitParams { position = player.position + Vector3.down * .38f,
                        velocity = -travelDelta.normalized * 1.4f + Vector3.up * .35f };
                    skates.Emit(p, 1);
                }
                previousPosition = player.position;
            }
            snow.enabled = visibility > 0f;
            if (!snow.enabled) return;
            Vector3 origin = mission.TowerLight.transform.position;
            veil.SetVector("_Shelter", new Vector4(origin.x, origin.y, mission.TowerLight.Radius, mission.EnemySpawnBoundary));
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
            float drift = hero ? 3.6f : 6f;
            if (onIce) drift *= 1.32f;
            float susceptibility = hero && body.TryGetComponent<Health>(out var avatar) ? avatar.IncomingImpulseScale : 1f;
            return drive + direction * (gust * drift * grip * drag * susceptibility);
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
            if (skates) Destroy(skates.gameObject);
            if (skidMaterial) Destroy(skidMaterial);
        }
    }
}