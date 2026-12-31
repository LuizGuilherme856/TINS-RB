using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // Temporary pixel art. The map, prop footprints and the moving front share local
    // coordinates, so artists can replace the visuals independently of the rules.
    internal sealed class FrontierTerrain : MonoBehaviour
    {
        private const int Size = 1280, Ppu = 12;
        private const float Tau = 2 * Mathf.PI;
        private enum Biome { Tide, Sand, Grove, Blight, Sun }
        private Biome zone;
        private int layout;
        private float angle, time, nextEvent, eventEnd, eventStart, nextScan;
        private Vector2 axis, across, strike;
        private CampaignMissionRuntime mission;
        private Health hero;
        private readonly List<SpriteRenderer> flora = new();
        private readonly List<Sprite> visuals = new();
        private readonly List<Rigidbody2D> invaders = new();
        private readonly List<SpriteRenderer> marks = new();
        private SpriteRenderer danger, front;
        private Color32[] colors;
        internal SpriteRenderer Floor { get; private set; }
        internal string Location { get; private set; }
        internal static bool Supports(string id) => id is "asterim" or "marevia" or "dorsalia" or "varkora" or "sun";

        internal static FrontierTerrain Create(CampaignPlanet planet, Transform core, int step, Material material)
        {
            var floor = new GameObject("Expedition floor").AddComponent<SpriteRenderer>();
            floor.transform.position = core.position;
            var scene = new GameObject("Frontier").AddComponent<FrontierTerrain>();
            scene.transform.SetParent(floor.transform, false);
            scene.Floor = floor;
            floor.sortingOrder = -4;
            floor.sharedMaterial = material;
            scene.zone = planet.id switch
            {
                "marevia" => Biome.Tide,
                "asterim" => Biome.Sand,
                "dorsalia" => Biome.Grove,
                "sun" => Biome.Sun,
                _ => Biome.Blight
            };
            scene.layout = new[] { 0, 1, 2, 0, 3 }[step % 5];
            scene.Location = scene.LocationName();
            scene.angle = scene.layout * .81f + (int)scene.zone * .32f;
            scene.axis = new Vector2(Mathf.Cos(scene.angle), Mathf.Sin(scene.angle));
            scene.across = Vector2.Perpendicular(scene.axis);
            scene.colors = scene.Palette();
            scene.Build(material, step);
            return scene;
        }

        private string LocationName()
        {
            if (zone == Biome.Sun) return null;
            return CampaignText.Get("terrain." + zone.ToString().ToLowerInvariant() + "." + layout);
        }

        private Color32[] Palette()
        {
            uint[] rgb = zone switch
            {
                Biome.Tide => new uint[] { 0x19375a, 0x205674, 0x318899, 0x409ea1, 0x66c4af, 0xb5ebce, 0xf9ac9c, 0xd65a70 },
                Biome.Sand => new uint[] { 0x472c48, 0x784155, 0xa45849, 0xc27754, 0xe1995d, 0xffd98c, 0x80d6cd, 0x317897 },
                Biome.Grove => new uint[] { 0x1b2546, 0x24455b, 0x276458, 0x388258, 0x67a763, 0xbce584, 0xf1c5ff, 0x9555bb },
                Biome.Sun => new uint[] { 0x301535, 0x642040, 0xa7334e, 0xde5642, 0xfaa248, 0xffeda0, 0xffedec, 0xd04189 },
                _ => new uint[] { 0x100f23, 0x291c3e, 0x412748, 0x5f365f, 0x805581, 0xe09299, 0xff618d, 0xad245e }
            };
            var p = new Color32[8];
            for (int i = 0; i < p.Length; i++) p[i] = new Color32((byte)(rgb[i] >> 16), (byte)(rgb[i] >> 8), (byte)rgb[i], 255);
            return p;
        }

        private Sprite Art(string id, Color32[] pixels, int w, int h, float density, float pivot = .5f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = id,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(.5f, pivot), density, 0, SpriteMeshType.FullRect);
            s.name = id;
            visuals.Add(s);
            return s;
        }

        private float Channel(float x) => (layout == 1 ? 2.2f : 1.2f) * Mathf.Sin(x * .33f + layout) + .04f * x;
        private void Build(Material material, int step)
        {
            var rng = new System.Random(801 + layout * 151 + (int)zone * 371);
            var map = new Color32[Size * Size];
            // Distinct islands, dunes, growth rings and fissures. Quantize to pixel clusters.
            for (int j = 0; j < Size; j += 2)
                for (int i = 0; i < Size; i += 2)
                {
                    var v = new Vector2(i - Size * .5f, j - Size * .5f) / Ppu;
                    float x = Vector2.Dot(v, axis), y = Vector2.Dot(v, across);
                    float n = Mathf.PerlinNoise(100f + x * .35f, 90f + y * .4f + layout * 9);
                    float noise = Mathf.PerlinNoise(x * .1f + 30, y * .1f + 60);
                    float d = Mathf.Abs(y - Channel(x));
                    float m = zone switch
                    {
                        Biome.Sand => Mathf.Repeat((y + 1.2f * Mathf.Sin(.32f * x) + noise * 4) * .23f, 1),
                        Biome.Grove => Mathf.Abs(Mathf.Sin(.69f * v.magnitude + noise * 4f)),
                        Biome.Tide => Mathf.Clamp01((d + n * .65f - 1.5f) * .6f),
                        _ => Mathf.Abs(Mathf.Sin(x * .32f - y * .24f + noise * 5.4f + n * .6f))
                    };
                    int level = Mathf.Clamp(Mathf.FloorToInt(m * 2.2f + n * 1.4f + noise), 0, 4);
                    if (zone == Biome.Tide && d > 2.45f && d < 2.67f + n * .27f) level = 5;
                    if (zone >= Biome.Blight && m < .085f) level = m < .032f ? 6 : 7;
                    if (v.sqrMagnitude < 14f) level = n > .62f ? 4 : 3;
                    if (Mathf.Abs(v.magnitude - 3.25f) < .09f && n > .26f) level = 5;
                    var tint = colors[level];
                    int k = j * Size + i;
                    map[k] = map[k + 1] = map[k + Size] = map[k + Size + 1] = tint;
                }
            for (int i = 0; i < 23000; i++)
            {
                int k = rng.Next(Size * Size - Size - 5);
                Color32 pigment = Color.Lerp(map[k], colors[rng.Next(0, 2) * 5], .38f);
                map[k] = map[k + 1] = pigment;
                if (i % 3 == 0) map[k + 2] = map[k + 3] = map[k + Size + 1] = pigment;
            }
            Floor.sprite = Art(Location ?? "Sun", map, Size, Size, Ppu);
            var shapes = new Sprite[3];
            for (int i = 0; i < 3; i++) shapes[i] = Prop(i, rng);
            var obstacleLayer = LayerMask.NameToLayer("Obstacle");
            for (int ring = 0; ring < 5; ring++)
            {
                int count = 5 + 2 * ring;
                for (int index = 0; index < count; index++)
                {
                    // Leave a deliberate opening for a route across each ring.
                    if ((index + ring + layout) % 5 == 0) continue;
                    float a = angle + index * Tau / count + ring * (.21f + layout * .24f);
                    Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (7.3f + ring * 5.45f + (float)rng.NextDouble() * 1.2f);
                    if (zone == Biome.Tide && Mathf.Abs(Vector2.Dot(v, across) - Channel(Vector2.Dot(v, axis))) < 2) continue;
                    var prop = SpriteAt("Formation", shapes[rng.Next(3)], v, material, -3);
                    prop.flipX = rng.Next(2) == 0;
                    if (obstacleLayer >= 0) prop.gameObject.layer = obstacleLayer;
                    var hitbox = prop.gameObject.AddComponent<BoxCollider2D>();
                    hitbox.size = new Vector2(1.65f, 1.05f);
                    hitbox.offset = new Vector2(0, .12f);
                    flora.Add(prop);
                }
            }
            var mask = new Color32[64 * 64];
            for (int i = 0; i < mask.Length; i++)
            {
                float d = new Vector2(i % 64 - 31.5f, i / 64 - 31.5f).magnitude;
                if (d < 31) mask[i] = new Color32(255, 255, 255, (byte)(d > 28 ? 255 : 62));
            }
            var disc = Art("Frontier warning", mask, 64, 64, 32);
            danger = SpriteAt("Burrow", disc, Vector2.zero, material, -2);
            danger.enabled = false;
            var block = Art("Front", new[] { new Color32(255, 255, 255, 255) }, 1, 1, 1);
            front = SpriteAt("Wind", block, Vector2.zero, material, -2);
            front.enabled = false;
            if (zone == Biome.Tide)
                for (int i = -24; i <= 24; i++)
                {
                    float x = i * 1.5f;
                    var marker = SpriteAt("Water", block, axis * x + across * Channel(x), material, -2);
                    marker.transform.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
                    marks.Add(marker);
                }
            // Purified routes regain their accent color, even between missions.
            foreach (var prop in flora)
                prop.color = Color.Lerp(new Color(.76f, .68f, .84f), Color.white, step * .25f);
            nextEvent = 7;
            Physics2D.SyncTransforms();
        }

        private Sprite Prop(int variant, System.Random rng)
        {
            const int w = 48, h = 58;
            var p = new Color32[w * h];
            void Dot(int x, int y, int pigment)
            {
                if (x >= 0 && y >= 0 && x < w && y < h) p[y * w + x] = colors[pigment];
            }
            void Blob(int x, int y, int rx, int ry, int tint)
            {
                for (int a = -rx; a <= rx; a++)
                    for (int b = -ry; b <= ry; b++)
                    {
                        float q = (float)(a * a) / (rx * rx) + (float)(b * b) / (ry * ry);
                        if (q < 1) Dot(x + a, y + b, q > .78f ? 0 : b > ry / 3 ? tint : tint == 6 ? 7 : 2);
                    }
            }
            Blob(24, 8, 22, 7, 3);
            if (zone == Biome.Grove || zone == Biome.Tide)
            {
                for (int b = -2; b <= 2; b++)
                {
                    int height = 20 + rng.Next(9) + (2 - Mathf.Abs(b)) * 7;
                    int x = 24;
                    for (int j = 0; j < height; j++)
                    {
                        x = 24 + Mathf.RoundToInt(b * Mathf.Min(8, j * .34f));
                        for (int u = -2; u <= 2; u++) Dot(x + u, 8 + j, Mathf.Abs(u) == 2 ? 0 : u < 0 ? 4 : 1);
                    }
                    Blob(x, 8 + height, zone == Biome.Tide ? 4 : 9, zone == Biome.Tide ? 5 : 8, zone == Biome.Tide || b == variant ? 6 : 5);
                }
            }
            else
            {
                for (int b = -1; b <= 1; b++)
                {
                    int height = rng.Next(20, 32) + (b == 0 ? 14 : 0);
                    for (int j = 0; j < height; j++)
                    {
                        int width = 8 - Mathf.FloorToInt(j * 8f / height);
                        int x = 24 + b * (9 + j / 4);
                        for (int u = -width; u <= width; u++)
                            Dot(x + u, 8 + j, Mathf.Abs(u) == width ? 0 : u < 0 ? u == -width + 1 ? 5 : 6 : 7);
                    }
                }
            }
            for (int i = 0; i < 9; i++) Blob(rng.Next(8, 38), rng.Next(6, 13), rng.Next(2, 6), 3, 4);
            return Art(Location + " " + variant, p, w, h, Ppu, .14f);
        }

        private SpriteRenderer SpriteAt(string id, Sprite s, Vector2 pos, Material material, int order)
        {
            var sr = new GameObject(id).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.transform.localPosition = pos;
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.sharedMaterial = material;
            return sr;
        }

        internal void Bind(CampaignMissionRuntime owner, Health actor)
        {
            mission = owner;
            hero = actor;
        }

        private void FixedUpdate()
        {
            if (!mission || mission.IsResolved || !mission.FurnaceReady || !hero || !hero.IsAlive() || CampaignMissionVignette.IsLoading) return;
            float dt = Time.fixedDeltaTime;
            time += dt;
            if (time >= nextScan)
            {
                invaders.Clear();
                foreach (var unit in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
                    if (unit.currentHealth > 0 && unit.TryGetComponent(out Rigidbody2D rb)) invaders.Add(rb);
                nextScan = time + .35f;
            }
            Vector2 center = transform.position;
            float light = mission.TowerLight.Radius;
            var player = hero.GetComponent<Rigidbody2D>();
            if (zone == Biome.Tide)
            {
                float swell = .5f + .5f * Mathf.Sin(time * .4f);
                float width = .25f + swell * 2.5f;
                foreach (var mark in marks)
                {
                    mark.transform.localScale = new Vector3(1.52f, width * 2, 1);
                    mark.color = new Color(.23f, .8f, .97f, .12f + swell * .34f);
                }
                Current(player, width, center, dt);
                foreach (var body in invaders) Current(body, width, center, dt);
            }
            if (zone == Biome.Grove)
            {
                foreach (var prop in flora)
                {
                    bool lit = Vector2.Distance(center, prop.transform.position) < light;
                    prop.color = Color.Lerp(prop.color, lit ? new Color(.95f, 1f, .6f) : new Color(.6f, .44f, .76f), dt * 4);
                    if (!lit) continue;
                    foreach (var body in invaders)
                        if (body && body.simulated && (body.position - (Vector2)prop.transform.position).sqrMagnitude < 9f)
                            body.linearVelocity *= Mathf.Exp(-18f * dt);
                }
            }
            if (zone == Biome.Sand)
            {
                float x = Mathf.Repeat(time * 4, 76) - 38;
                front.enabled = true;
                front.transform.localPosition = axis * x;
                front.transform.localScale = new Vector3(6, 90, 1);
                front.transform.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
                front.color = new Color(.95f, .7f, .31f, .42f);
                if (Mathf.Abs(Vector2.Dot(player.position - center, axis) - x) < 3) player.AddForce(axis * player.mass * 28f * hero.IncomingImpulseScale);
                foreach (var body in invaders)
                    if (body && body.simulated && Mathf.Abs(Vector2.Dot(body.position - center, axis) - x) < 3)
                        body.AddForce(axis * body.mass * 46f);
            }
            if (zone is not (Biome.Sand or Biome.Blight)) return;
            if (time >= nextEvent)
            {
                eventStart = time;
                eventEnd = time + (zone == Biome.Sand ? 1.5f : 3f);
                nextEvent = time + (zone == Biome.Sand ? 6.8f : 10);
                strike = zone == Biome.Sand ? player.position : center + axis * light * .75f;
                if (zone == Biome.Blight) axis = -axis;
                danger.transform.position = strike;
                danger.enabled = true;
            }
            if (!danger.enabled) return;
            float progress = Mathf.InverseLerp(eventStart, eventEnd, time);
            danger.transform.localScale = Vector3.one * (zone == Biome.Sand ? 1.75f : 2.4f);
            danger.color = Color.Lerp(new Color(1, .68f, .2f, .8f), new Color(1, .09f, .31f), progress);
            if (time < eventEnd) return;
            danger.enabled = false;
            if (zone == Biome.Sand)
            {
                if ((player.position - strike).sqrMagnitude < 1.75f * 1.75f) mission.RepelExplorer(strike);
            }
            // A living invader left inside the fracture when it closes recaptures light.
            else if (light < mission.Planet.missionTargetRadius)
            {
                foreach (var body in invaders)
                    if (body && body.simulated && (body.position - strike).sqrMagnitude < 5.76f)
                    {
                        mission.TowerLight.Radius = Mathf.Max(mission.Planet.initialLightRadius, light - .55f);
                        break;
                    }
            }
        }

        private void Current(Rigidbody2D body, float width, Vector2 origin, float dt)
        {
            if (!body || !body.simulated || body.bodyType != RigidbodyType2D.Dynamic) return;
            Vector2 d = body.position - origin;
            float x = Vector2.Dot(d, axis);
            if (d.sqrMagnitude < 12 || Mathf.Abs(Vector2.Dot(d, across) - Channel(x)) > width) return;
            body.linearVelocity *= Mathf.Exp(-12 * dt);
            body.AddForce(axis * (Mathf.Sin(time * .2f) * body.mass * 38));
        }

        private void OnDestroy()
        {
            foreach (var s in visuals)
            {
                if (!s) continue;
                Destroy(s.texture);
                Destroy(s);
            }
        }
    }
}
