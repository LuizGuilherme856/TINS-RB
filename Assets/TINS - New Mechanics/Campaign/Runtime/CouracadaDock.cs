using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TINS.Campaign
{
    // Art is authored at 16 px/unit. All positions are local to the ground marker.
    internal sealed class CouracadaDock
    {
        private sealed class Sheet
        {
            internal readonly SpriteRenderer Image;
            private readonly Sprite[] cells;

            internal Sheet(Transform parent, Material material, string name, int columns, int rows,
                Vector2 pivot, string layer, int order)
            {
                Image = new GameObject(name).AddComponent<SpriteRenderer>();
                Image.transform.SetParent(parent, false);
                Image.sharedMaterial = material;
                Image.sortingLayerName = layer;
                Image.sortingOrder = order;
                var texture = Resources.Load<Texture2D>("Extraction/" + name);
                int w = texture.width / columns, h = texture.height / rows;
                cells = new Sprite[columns * rows];
                for (int i = 0; i < cells.Length; i++)
                {
                    var rect = new Rect(i % columns * w, (rows - 1 - i / columns) * h, w, h);
                    cells[i] = Sprite.Create(texture, rect, pivot, 16f, 0, SpriteMeshType.FullRect);
                }
            }

            internal void Draw(int frame, float x, float y, float width, float height, float alpha)
            {
                Image.enabled = alpha > .001f && width > .001f && height > .001f;
                if (!Image.enabled) return;
                Image.sprite = cells[frame];
                Image.transform.localPosition = new Vector3(x, y, 0);
                Image.transform.localScale = new Vector3(width, height, 1);
                Image.color = new Color(1, 1, 1, Mathf.Clamp01(alpha));
            }

            internal void Release()
            {
                foreach (var sprite in cells) Object.Destroy(sprite);
            }
        }

        private readonly Sheet hatch, ring, shaft, motes, pulse;
        private readonly SpriteRenderer shadow;
        private readonly Light2D ground;
        private readonly Material material;
        private readonly Transform origin;
        private readonly float scale;
        private readonly Camera view;
        private const float BeamLength = 102f / 16f;
        private const float RingRadius = 34f / 16f;
        internal Vector2 Radii => scale * new Vector2(RingRadius, 18f / 16f);

        internal CouracadaDock(Transform root, Camera camera, float radius, string planet)
        {
            origin = root;
            view = camera;
            scale = Mathf.Max(1f, radius / RingRadius);
            material = new Material(Shader.Find("Sprites/Default"));
            string region = planet == "velaria" ? "Dumont" : planet == "nivora" ? "Kepler" : "Energia";
            var feet = new Vector2(.5f, 22f / 128f);
            hatch = new Sheet(root, material, "Escotilha", 5, 6, new Vector2(.5f, 27f / 224f), "HUD", 92);
            ring = new Sheet(root, material, "Aro", 8, 4, Vector2.one * .5f, "Player", -20);
            shaft = new Sheet(root, material, "Feixe", 6, 4, feet, "AbovePlayer", 80);
            motes = new Sheet(root, material, region, 12, 8, feet, "HUD", 88);
            pulse = new Sheet(root, material, "Pulso", 1, 1, Vector2.one * .5f, "HUD", 93);
            shadow = new GameObject("Sombra da Couraçada").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(root, false);
            shadow.sharedMaterial = material;
            shadow.sprite = Resources.Load<Sprite>("Mission Travel/Couracada");
            shadow.sortingLayerName = "Player";
            shadow.sortingOrder = -25;
            ground = root.gameObject.AddComponent<Light2D>();
            ground.lightType = Light2D.LightType.Point;
            ground.color = new Color32(140, 245, 231, 255);
            ground.pointLightInnerRadius = Radii.x * .52f;
            ground.pointLightOuterRadius = Radii.x * 1.52f;
        }

        private static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        // A moving camera changes the visible length of the beam, never the size of the passengers.
        internal float Lip
        {
            get
            {
                if (!view) return 6f;
                float cameraY = view.transform.position.y - origin.position.y;
                return Mathf.Max(4.3f, cameraY + view.orthographicSize * .58f);
            }
        }

        internal void Draw(float age, float lift, bool boarding)
        {
            float span = view ? view.orthographicSize : 5.625f;
            float width = span * (view ? view.aspect : 16f / 9f);
            float fall = 1 - Ease(0, 1.34f, age);
            float leave = Ease(1.97f, 2.52f, lift);
            float contact = Ease(1.05f, 2, age);
            float charge = Ease(0, 1.27f, lift);
            float collapse = Ease(1.65f, 2, lift);
            float open = Ease(.68f, 1.15f, age);
            float flash = CampaignAccess.Flash;
            float shipScale = Mathf.Max(scale, span / 5.625f);
            float x = (fall * 4.2f - leave * 5.4f) * shipScale;
            float y = Lip + (fall * 4.2f + leave * 5.4f + Mathf.Sin(age * 2.86f) * .054f) * shipScale;
            // If the beacon is far below the camera, the ship stays above the visible play area.
            float proximity = boarding || !view ? 1 : 1 - Ease(.7f, 1.28f,
                Vector2.Distance(view.transform.position, origin.position) / span);
            y += (1 - proximity) * span;
            float sweep = Ease(.01f, 1.44f, age) + Ease(1.77f, 2.58f, lift);
            shadow.transform.localPosition = new Vector3((1 - sweep) * 2.7f * width, 2.4f + (1 - sweep) * span, 0);
            shadow.transform.localScale = new Vector3(5.65f, 3.45f, 1) * shipScale;
            shadow.color = new Color(.04f, .04f, .12f, .34f * proximity * (1 - leave));
            int door = open < 1 ? Mathf.RoundToInt(14 * open) : 15 + (int)(age * 14f) % 7;
            if (lift > 1.69f) door = 22 + Mathf.RoundToInt(7 * Ease(1.69f, 2.04f, lift));
            hatch.Draw(door, x, y, Mathf.Max(shipScale, width / 10f), shipScale, proximity * (1 - leave));
            float strength = contact * (1 - collapse);
            float light = (.58f + .07f * Mathf.Sin(age * 6) + .35f * charge * flash);
            ground.intensity = strength * light;
            int rim = age < 2 ? Mathf.RoundToInt(15 * Mathf.InverseLerp(.43f, 2, age)) : 16 + (int)(age * 15) % 16;
            float ringScale = scale * (1 - collapse);
            ring.Draw(rim, 0, 0, ringScale, ringScale, Ease(.35f, .67f, age) * (1 - collapse));
            float descent = contact * (1 - Ease(1.79f, 2.06f, lift));
            shaft.Draw((int)(age * 24) % 24, 0, y * (1 - descent), ringScale, y * descent / BeamLength,
                light * (1 - collapse));
            // The idle loop only uses the floating frames. The accelerating frames are exclusive to boarding.
            float idle = Mathf.Max(0, age - Mathf.Max(0, lift) - 2.02f);
            if (idle > .7f) idle = .7f + Mathf.PingPong(idle - .7f, .3f);
            float sample = Mathf.Lerp(idle, 1.33f + lift, Ease(0, .43f, lift));
            float particleOpacity = Ease(2, 2.4f, age) * (1 - Ease(1.51f, 1.65f, lift));
            motes.Draw(Mathf.Min(95, (int)(sample * 32)), 0, 0, scale, y / BeamLength, particleOpacity);
            float capture = Ease(1.41f, 1.69f, lift) * (1 - Ease(1.69f, 2.02f, lift));
            pulse.Draw(0, 0, y, shipScale, shipScale, capture * flash);
        }

        internal void Release()
        {
            hatch.Release();
            ring.Release();
            shaft.Release();
            motes.Release();
            pulse.Release();
            Object.Destroy(material);
        }
    }
}
