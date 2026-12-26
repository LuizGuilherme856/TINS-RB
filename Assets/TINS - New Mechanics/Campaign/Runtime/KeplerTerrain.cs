using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace TINS.Campaign
{
    // All map coordinates are source pixels, measured from the top left, as in Geada/idle.json.
    internal sealed class KeplerTerrain : MonoBehaviour
    {
        private const string Root = "Geada/";
        private static readonly string[] Maps = { "01-Passo-da-Geada", "02-Tres-Ventos", "03-Olho-Azul", "04-Coroa-do-Norte" };
        private static readonly Vector2[] Hearths = { new(483, 320), new(620, 390), new(242, 305), new(480, 228) };
        private static readonly Vector2[] PreviewCenters = { new(822, 310), new(590, 414), new(564, 302), new(606, 248) };
        private static readonly int[] Defenses = { 0, 1, 2, 0, 3 };
        private readonly List<(SpriteRenderer renderer, Sprite[] frames)> animated = new();
        private int frameCount, currentFrame;
        private float frameSeconds, elapsed;
        private Vector2 hearth;
        private float ppu;
        internal SpriteRenderer Floor { get; private set; }
        internal string Location { get; private set; }

        private static int MapIndex(int victories) => Defenses[victories % Defenses.Length];

        internal static Sprite Preview(int victories, float aspect)
        {
            int index = MapIndex(victories);
            var map = Resources.Load<Sprite>(Root + Maps[index]);
            if (!map) return null;
            var tex = map.texture;
            int width = Mathf.Min(560, tex.width);
            int height = Mathf.Min(tex.height, Mathf.RoundToInt(width / Mathf.Max(1f, aspect)));
            Vector2 center = PreviewCenters[index];
            int x = Mathf.Clamp((int)center.x - width / 2, 0, tex.width - width);
            int y = Mathf.Clamp(tex.height - (int)center.y - height / 2, 0, tex.height - height);
            return Sprite.Create(tex, new Rect(x, y, width, height), Vector2.one * .5f,
                map.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        internal static KeplerTerrain Create(int victories, Transform core, Material material)
        {
            int index = MapIndex(victories);
            string key = Maps[index];
            var map = Resources.Load<Sprite>(Root + key);
            var timing = Resources.Load<TextAsset>(Root + "idle");
            if (!map || !timing)
            {
                Debug.LogError("Geada: faltam o mapa " + key + " ou as posições de animação.");
                return null;
            }

            var data = JObject.Parse(timing.text);
            var floor = new GameObject(key).AddComponent<SpriteRenderer>();
            floor.sharedMaterial = material;
            floor.sortingOrder = -4;
            floor.sprite = map;
            var terrain = new GameObject("Geada").AddComponent<KeplerTerrain>();
            terrain.Floor = floor;
            terrain.transform.SetParent(floor.transform, false);
            terrain.gameObject.layer = LayerMask.NameToLayer("Obstacle");
            terrain.ppu = (int)data["pixelsPerUnit"];
            terrain.hearth = Hearths[index];
            floor.transform.position = core.position + (Vector3)terrain.Local(map.rect.width / 2, map.rect.height / 2);
            terrain.transform.position = core.position;
            terrain.frameCount = (int)data["frameCount"];
            terrain.frameSeconds = (int)data["frameDurationMs"] / 1000f;
            foreach (var item in data["maps"][key]) terrain.AddAnimation(item, material);
            terrain.BuildLayout(index);
            return terrain;
        }

        // The final purification wave reveals the entire floor. Keep the rendered
        // viewport inside its actual sprite bounds, including aim offsets and shakes.
        internal void ConfineView(Camera view) => ConfineView(view, Floor, ppu);

        internal static void ConfineView(Camera view, SpriteRenderer floor, float density)
        {
            Bounds bounds = floor.bounds;
            float inset = 1f / density;
            float width = bounds.extents.x - inset;
            float height = bounds.extents.y - inset;
            float halfHeight = Mathf.Min(view.orthographicSize, Mathf.Min(height, width / view.aspect));
            if (view.orthographicSize > halfHeight) view.orthographicSize = halfHeight;
            float dx = Mathf.Max(0f, width - halfHeight * view.aspect);
            float dy = Mathf.Max(0f, height - halfHeight);
            Vector3 position = view.transform.position;
            position.x = Mathf.Clamp(position.x, bounds.center.x - dx, bounds.center.x + dx);
            position.y = Mathf.Clamp(position.y, bounds.center.y - dy, bounds.center.y + dy);
            view.transform.position = position;
        }

        private Vector2 Local(float x, float y) => new((x - hearth.x) / ppu, (hearth.y - y) / ppu);

        private void AddAnimation(JToken item, Material material)
        {
            string id = (string)item["sprite"];
            int w = (int)item["width"], h = (int)item["height"];
            var sheet = Resources.Load<Texture2D>($"{Root}{id}-Idle-{w}x{h}");
            if (!sheet || sheet.width != w * frameCount || sheet.height != h)
            {
                Debug.LogError("Geada: sequência inválida para " + id);
                return;
            }

            var frames = new Sprite[frameCount];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(sheet, new Rect(i * w, 0, w, h), new Vector2(.5f, 0f), ppu, 0, SpriteMeshType.FullRect);
            var sprite = new GameObject(id).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform, false);
            float x = (int)item["x"] + w * .5f, y = (int)item["y"] + h;
            sprite.transform.localPosition = Local(x, y);
            sprite.sharedMaterial = material;
            sprite.sortingLayerName = "Player";
            sprite.sortingOrder = SpriteLayerByYValue.OrderAt(sprite.transform.position.y);
            sprite.sprite = frames[0];
            animated.Add((sprite, frames));
            Footprint(x - w * .15f, y - 6, id == "Marco" ? 34 : 19, 10);
        }

        private void Update()
        {
            elapsed = (elapsed + Time.deltaTime) % (frameCount * frameSeconds);
            int next = Mathf.Min(frameCount - 1, (int)(elapsed / frameSeconds));
            if (next == currentFrame) return;
            currentFrame = next;
            foreach (var item in animated) item.renderer.sprite = item.frames[next];
        }

        private void OnDestroy()
        {
            foreach (var item in animated)
                foreach (var sprite in item.frames) Destroy(sprite);
        }

        // Centre lines and half widths in the same pixel coordinates as the scenery.
        // Keep the branches separate so walking across a bend or junction never cuts a corner.
        private readonly List<IceSegment> channels = new();

        private readonly struct IceSegment
        {
            private readonly Vector2 start, axis;
            private readonly float inverseLengthSquared, startRadius, endRadius;

            internal IceSegment(Vector2 a, Vector2 b, float r0, float r1)
            {
                start = a;
                axis = b - a;
                inverseLengthSquared = 1f / axis.sqrMagnitude;
                startRadius = r0;
                endRadius = r1;
            }

            internal bool Contains(Vector2 point)
            {
                Vector2 delta = point - start;
                float t = Mathf.Clamp01(Vector2.Dot(delta, axis) * inverseLengthSquared);
                float radius = Mathf.LerpUnclamped(startRadius, endRadius, t);
                return (delta - axis * t).sqrMagnitude <= radius * radius;
            }
        }

        private void Channel(params Vector3[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                channels.Add(new IceSegment(Local(a.x, a.y), Local(b.x, b.y), a.z / ppu, b.z / ppu));
            }
        }

        internal bool IsIce(Vector2 world)
        {
            Vector2 point = world - (Vector2)transform.position;
            foreach (var segment in channels)
                if (segment.Contains(point)) return true;
            return false;
        }

        private void Footprint(float x, float y, float width, float height)
        {
            var box = gameObject.AddComponent<BoxCollider2D>();
            box.offset = Local(x, y);
            box.size = new Vector2(width, height) / ppu;
        }

        private void Rim(params Vector2[] points)
        {
            var path = new Vector2[points.Length + 1];
            // Keep the player sprite and charge display on screen when the camera
            // stops at a map edge. The same outline is used to place caches and cats.
            Rect map = Floor.sprite.rect;
            for (int i = 0; i < points.Length; i++)
                path[i] = Local(Mathf.Clamp(points[i].x, 16f, map.width - 16f),
                    Mathf.Clamp(points[i].y, 40f, map.height - 16f));
            path[points.Length] = path[0];
            var edge = gameObject.AddComponent<EdgeCollider2D>();
            edge.points = path;
            edge.edgeRadius = .18f;
        }

        // Shorelines are closed even outside the initial light. The dark blue ice channels are passable.
        private void BuildLayout(int index)
        {
            switch (index)
            {
                case 0:
                    Location = CampaignText.Get("kepler.terrain.frost.pass");
                    Channel(new(0,496,31), new(111,525,28), new(239,570,31), new(300,561,30),
                        new(375,537,30), new(421,505,29), new(482,435,33), new(556,346,37),
                        new(612,286,25), new(700,226,19), new(788,176,31), new(854,149,33),
                        new(905,137,29), new(973,145,18), new(1088,164,18), new(1200,191,34));
                    Rim(new(6,194), new(104,76), new(230,6), new(1194,6), new(1194,306),
                        new(1116,310), new(1033,377), new(927,448), new(859,447), new(789,482),
                        new(752,550), new(694,562), new(558,640), new(445,690), new(405,704), new(6,704));
                    Footprint(218,139,91,24);
                    Footprint(798,378,47,16);
                    Footprint(1058,287,87,23);
                    Footprint(622,468,36,14);
                    break;
                case 1:
                    Location = CampaignText.Get("kepler.terrain.three.winds");
                    Channel(new(111,0,37), new(176,100,34), new(214,165,22), new(255,201,19),
                        new(338,232,29), new(421,258,34), new(483,292,30), new(544,333,28),
                        new(521,414,32), new(521,456,30), new(540,504,31), new(577,575,30),
                        new(592,656,26), new(604,710,30));
                    Channel(new(540,320,28), new(628,303,34), new(704,287,27), new(771,252,20),
                        new(847,204,20), new(916,172,31), new(1015,166,32), new(1091,151,21),
                        new(1200,111,15));
                    Rim(new(6,6), new(1000,6), new(1194,52), new(1194,353), new(1148,381),
                        new(1033,438), new(956,448), new(914,502), new(841,618), new(724,668),
                        new(698,704), new(418,704), new(313,568), new(279,514), new(155,467),
                        new(130,413), new(6,327));
                    Footprint(786,463,90,24);
                    Footprint(1060,95,52,16);
                    Footprint(74,236,88,23);
                    Footprint(714,481,31,13);
                    break;
                case 2:
                    Location = CampaignText.Get("kepler.terrain.blue.eye");
                    Channel(new(0,447,28), new(105,423,26), new(190,392,32), new(246,365,25),
                        new(290,277,33), new(346,227,30), new(430,178,29), new(546,140,34),
                        new(644,119,21), new(719,115,19), new(799,128,32), new(870,144,33),
                        new(919,180,29), new(956,229,21), new(1000,253,19), new(1080,252,20),
                        new(1200,224,28));
                    Channel(new(240,367,21), new(277,392,23), new(329,469,32), new(397,518,31),
                        new(491,560,29), new(599,559,34), new(665,544,34), new(739,521,23),
                        new(841,478,20), new(899,419,32), new(943,350,34), new(965,301,26),
                        new(997,254,18));
                    Rim(new(6,183), new(116,77), new(282,6), new(1020,6), new(1194,115),
                        new(1194,444), new(1107,452), new(1054,493), new(955,591), new(791,704),
                        new(309,704), new(157,652), new(6,540));
                    Rim(new(377,361), new(419,316), new(520,247), new(597,236), new(647,211),
                        new(702,228), new(777,239), new(834,281), new(841,325), new(809,369),
                        new(736,413), new(660,420), new(591,457), new(515,444), new(448,455), new(376,409));
                    Footprint(142,551,93,24);
                    Footprint(1065,410,54,15);
                    Footprint(545,220,54,15);
                    Footprint(181,223,32,14);
                    break;
                default:
                    Location = CampaignText.Get("kepler.terrain.crown.of.the.north");
                    Channel(new(173,710,33), new(223,633,27), new(249,587,18), new(261,492,19),
                        new(278,433,32), new(316,344,34), new(352,289,25), new(390,241,19),
                        new(467,178,33), new(550,134,34), new(646,116,31), new(708,123,28),
                        new(791,162,30), new(851,208,31), new(881,255,29), new(913,370,30),
                        new(989,456,31), new(1030,537,28), new(1051,616,29), new(1082,710,29));
                    Rim(new(6,285), new(185,98), new(389,6), new(969,6), new(1087,78), new(1194,218),
                        new(1194,557), new(1131,704), new(952,704), new(887,566), new(786,478),
                        new(759,400), new(679,339), new(586,374), new(516,399), new(429,458),
                        new(332,704), new(112,704), new(6,557));
                    Footprint(567,309,35,22);
                    Footprint(648,309,35,22);
                    Footprint(422,442,49,17);
                    Footprint(1070,310,90,25);
                    Footprint(319,151,89,22);
                    break;
            }
        }
    }
}
