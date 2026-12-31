using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // All paths use the beacon's clock, including on a paused guest or during emergency pickup.
    internal sealed class ExtractionParticles
    {
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly List<Vector3> vertices = new(256);
        private readonly List<Color32> colors = new(256);
        private readonly List<int> indices = new(384);
        private readonly bool ice, debris;
        private bool boarding;
        private static readonly Color Mint = new Color32(91, 255, 225, 255);
        private static readonly Color Core = new Color32(226, 255, 252, 255);

        internal ExtractionParticles(Transform parent, Material material, string planet, float scale)
        {
            ice = planet == "nivora";
            debris = ice || planet == "velaria";
            var root = new GameObject("Partículas de extração");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            mesh = new Mesh { name = "Sucção da Couraçada" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingLayerName = "Player";
            renderer.sortingOrder = -10;
            renderer.enabled = false;
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color start, Color end)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            colors.Add(start); colors.Add(start); colors.Add(end); colors.Add(end);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        private void Fleck(Vector2 p, float w, float h, Color color)
        {
            Quad(p + new Vector2(-w, -h), p + new Vector2(w, -h),
                 p + new Vector2(w, h), p + new Vector2(-w, h), color, color);
        }

        private static float Ease(float start, float end, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        private static float Side(int i) => (i & 1) == 0 ? -1 : 1;
        private static float Phase(int i) => Mathf.Repeat((i + 1) * .618034f, 1);

        internal void Draw(float age, float lift, float height, float flash)
        {
            if (age < 1.88f || lift >= 1.65f)
            {
                renderer.enabled = false;
                return;
            }

            // The passengers change sorting groups when they lift off. Stay behind them.
            if (boarding != (lift >= 0))
            {
                boarding = lift >= 0;
                renderer.sortingLayerName = boarding ? "HUD" : "Player";
                renderer.sortingOrder = boarding ? 84 : -10;
            }

            vertices.Clear();
            colors.Clear();
            indices.Clear();
            float time = age - 1.88f;
            float opacity = Ease(0, .3f, time) * (1 - Ease(1.47f, 1.65f, lift));
            if (debris)
                for (int i = 0; i < 6; i++) Fragment(i, time, lift, height, opacity);
            for (int i = 0; i < 14; i++) Dust(i, time, lift, height, opacity);
            for (int i = 0; i < 10; i++) Stream(i, time, lift, height, opacity, flash);

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            renderer.enabled = vertices.Count > 0;
        }

        // The ground samples sit on the sides of the footprint, away from the faces in the middle.
        private void Fragment(int i, float time, float lift, float height, float opacity)
        {
            bool heavy = i == 2 || i == 5;
            float seed = Phase(i);
            float phase = seed * 6.28f + time * (heavy ? 1.9f : 3.1f);
            float hover = Ease(.36f * seed, .36f * seed + .48f, time);
            float start = (heavy ? .47f : .14f) + seed * .24f;
            float t = Mathf.InverseLerp(start, 1.01f + seed * .42f + (heavy ? .14f : 0), lift);
            float up = t * t;
            float alpha = opacity * Ease(0, .21f, time - seed * .32f) * (1 - Ease(.88f, 1, up));
            if (alpha < .01f) return;

            var ground = new Vector2(Side(i) * (1.08f + seed * .58f), (i / 2 - 1) * .48f);
            float drift = Mathf.Sin(phase + 3 * up);
            float x = ground.x + hover * drift * (heavy ? .05f : .17f);
            float y = ground.y + hover * (heavy ? .19f : .53f + .1f * Mathf.Sin(phase));
            var p = new Vector2(x * (1 - .71f * up), Mathf.Lerp(y, height, up));
            if (up < .1f)
                Fleck(ground, .094f, .026f, new Color(.05f, .12f, .16f, .4f * alpha * (1 - up * 10)));

            float angle = (ice ? 1.45f : .4f) + drift * .52f + t * Side(i) * (ice ? 1.4f : 3.7f);
            var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float length = (heavy ? .078f : .135f + seed * .042f) * (1 - .3f * up);
            var across = new Vector2(-axis.y, axis.x) * (heavy ? .06f : .05f + .022f * drift);
            var tip = p + axis * length;
            var basePoint = p - axis * length;
            Color dark = ice ? new Color32(36, 110, 166, 255) : heavy ? new Color32(61, 52, 66, 255) : new Color32(132, 68, 34, 255);
            Color lit = ice ? new Color32(170, 241, 255, 255) : heavy ? new Color32(167, 154, 139, 255) : new Color32(243, 178, 77, 255);
            dark.a = lit.a = alpha;
            Quad(basePoint, p - across, tip, p + across, dark, lit);
            if (!heavy)
            {
                Color edge = ice ? Color.white : new Color32(255, 228, 143, 255);
                edge.a = alpha;
                Quad(basePoint, p, tip, p + across * .66f, lit, edge);
            }
        }

        private void Dust(int i, float time, float lift, float height, float opacity)
        {
            float seed = Phase(i);
            float launch = .24f * seed;
            float driftTime = time - Mathf.Max(0, lift - launch);
            float cycle = Mathf.Repeat(seed + driftTime * (.35f + .2f * seed), 1);
            float t = Mathf.InverseLerp(launch, .74f + .73f * seed, lift);
            float alpha = opacity * Mathf.Sin(cycle * Mathf.PI) * (1 - Ease(.89f, 1, t));
            float x = Side(i) * (.54f + 1.08f * Phase(i * 3)) + .12f * Mathf.Sin(time * 3 + i);
            float y = (seed - .5f) * 1.05f + cycle * (1.02f + .52f * seed);
            var p = new Vector2(x * (1 - .6f * t * t), Mathf.Lerp(y, height, t * t));
            Color color = !debris ? Core : ice ? Color.white : new Color32(255, 212, 147, 255);
            color.a = alpha * .84f;
            float radius = .021f + .022f * seed;
            Fleck(p, radius, radius * (1 + t), color);
        }

        // Staggered filaments start at the rim. Their tails grow with the upward velocity.
        private void Stream(int i, float time, float lift, float height, float opacity, float flash)
        {
            float seed = Phase(i);
            float side = Side(i);
            float launch = .08f * (i % 5) + .3f * seed;
            float idle = Mathf.Repeat(seed + (time - Mathf.Max(0, lift - launch)) * .34f, 1);
            float t = Mathf.InverseLerp(launch, launch + .68f + .36f * seed, lift);
            float up = t * t;
            float alpha = opacity * (1 - Ease(.88f, 1, up)) * Mathf.Lerp(.42f * Mathf.Sin(idle * Mathf.PI), 1, Ease(0, .28f, t));
            if (alpha < .01f) return;
            float x = (1.18f + .52f * seed) * side + .1f * Mathf.Sin(time * 2 + i);
            float y = Mathf.Lerp(idle * 1.34f - .37f, height, up);
            var head = new Vector2(x * (1 - .74f * up), y);
            var tail = head + new Vector2(.17f * x, -.77f - .24f * seed) * (.11f + t);
            var w = Vector2.right * (.015f + .012f * seed);
            var glow = Mint;
            glow.a = .26f * alpha * flash;
            var core = Core;
            core.a = alpha * (.62f + .38f * flash);
            Quad(tail - w, tail + w, head + w * 4, head - w * 4, new Color(Mint.r, Mint.g, Mint.b, 0), glow);
            Quad(tail, tail, head + w, head - w, new Color(Core.r, Core.g, Core.b, 0), core);
            Fleck(head, w.x, w.x * 1.65f, core);
        }

        internal void Release() => Object.Destroy(mesh);
    }
}
