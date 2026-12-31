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

        private readonly Sheet hatch, ring, shaft, pulse;
        private readonly ExtractionParticles motes;
        private readonly SpriteRenderer shadow;
        private readonly Light2D ground;
        private readonly Material material;
        private readonly Transform origin;
        private readonly float scale;
        private readonly CampaignMissionRuntime mission;
        private const float BeamLength = 102f / 16f;
        private const float RingRadius = 34f / 16f;
        internal Vector2 Radii => scale * new Vector2(RingRadius, 18f / 16f);

        internal CouracadaDock(Transform root, float radius, CampaignMissionRuntime mission)
        {
            origin = root;
            this.mission = mission;
            scale = Mathf.Max(1f, radius / RingRadius);
            material = new Material(Shader.Find("Sprites/Default"));
            string planet = mission?.Planet?.id;
            var feet = new Vector2(.5f, 22f / 128f);
            hatch = new Sheet(root, material, "Escotilha", 5, 6, new Vector2(.5f, 27f / 224f), "HUD", 92);
            ring = new Sheet(root, material, "Aro", 8, 4, Vector2.one * .5f, "Player", -20);
            shaft = new Sheet(root, material, "Feixe", 6, 4, feet, "AbovePlayer", 80);
            motes = new ExtractionParticles(root, material, planet, scale);
            pulse = new Sheet(root, material, "Pulso", 1, 1, Vector2.one * .5f, "HUD", 93);
            shadow = new GameObject("Sombra da Couraçada").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(root, false);
            shadow.sharedMaterial = material;
            // Padded, prefiltered hull silhouette. Only the shadow uses bilinear sampling.
            shadow.sprite = Resources.Load<Sprite>("Extraction/SombraCouracada");
            shadow.transform.localScale = new Vector3(.94f * scale, .56f * scale, 1);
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

        // The beam, passengers and hatch share a world-space height, independent of zoom.
        internal float Lip => 6f * scale;

        // Let either player walk behind the hull without moving the ship out of the way.
        private float Occlusion(Transform actor, float x, float y)
        {
            if (!actor) return 0;
            Vector2 delta = (actor.position - origin.position - new Vector3(x, y)) / scale;
            return Ease(-3.5f, -1.8f, delta.y) * (1 - Ease(12, 14, delta.y))
                * (1 - Ease(11.5f, 13.5f, Mathf.Abs(delta.x)));
        }

        internal void Draw(float age, float lift, bool boarding)
        {
            float fall = 1 - Ease(0, 1.34f, age);
            float leave = Ease(1.97f, 2.52f, lift);
            float contact = Ease(1.05f, 2, age);
            float charge = Ease(0, 1.27f, lift);
            float collapse = Ease(1.65f, 2, lift);
            float open = Ease(.68f, 1.15f, age);
            float flash = CampaignAccess.Flash;
            // Finish the lateral approach before the beam extends to the ground.
            float x = ((1 - Ease(0, 1.05f, age)) * 15f - leave * 9f) * scale;
            float altitude = (fall * 6.5f + leave * 5.4f + Mathf.Sin(age * 2.86f) * .054f) * scale;
            float y = Lip + altitude;
            float obscured = 0;
            if (!boarding && mission)
            {
                obscured = Occlusion(mission.SpawnPlayer, x, y);
                if (mission.Duo && mission.Duo.Guest)
                    obscured = Mathf.Max(obscured, Occlusion(mission.Duo.Guest.transform, x, y));
            }
            shadow.transform.localPosition = new Vector3(x, 2.2f * scale + altitude * .42f, 0);
            shadow.color = new Color(.04f, .04f, .12f, .37f * Ease(0, .84f, age) * (1 - leave));
            int door = open < 1 ? Mathf.RoundToInt(14 * open) : 15 + (int)(age * 14f) % 7;
            if (lift > 1.69f) door = 22 + Mathf.RoundToInt(7 * Ease(1.69f, 2.04f, lift));
            hatch.Draw(door, x, y, scale, scale, (1 - .82f * obscured) * (1 - leave));
            float strength = contact * (1 - collapse);
            float light = (.58f + .07f * Mathf.Sin(age * 6) + .35f * charge * flash);
            ground.intensity = strength * light;
            int rim = age < 2 ? Mathf.RoundToInt(15 * Mathf.InverseLerp(.43f, 2, age)) : 16 + (int)(age * 15) % 16;
            float ringScale = scale * (1 - collapse);
            ring.Draw(rim, 0, 0, ringScale, ringScale, Ease(.35f, .67f, age) * (1 - collapse));
            float descent = contact * (1 - Ease(1.79f, 2.06f, lift));
            shaft.Draw((int)(age * 24) % 24, 0, y * (1 - descent), ringScale, y * descent / BeamLength,
                light * (1 - collapse));
            motes.Draw(age, lift, y / scale, flash);
            float capture = Ease(1.41f, 1.69f, lift) * (1 - Ease(1.69f, 2.02f, lift));
            pulse.Draw(0, 0, y, scale, scale, capture * flash);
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
