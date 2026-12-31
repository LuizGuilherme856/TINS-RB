using UnityEngine;

namespace TINS.Campaign
{
    // All invaders share one route map, built once from the colliders of the authored city.
    internal sealed class CampaignCityRoutes
    {
        private const float Step = .5f;
        private const int Blocked = -2, Unvisited = -1;
        private static readonly Vector2 Clearance = new(2.05f, 1.35f);
        private readonly Vector2 origin;
        private readonly int width;
        private readonly int[] next;

        internal bool Bounded { get; }
        internal Vector2 FarthestPoint { get; }

        internal static CampaignCityRoutes Build(Transform scenery, Vector2 core)
        {
            int layer = LayerMask.NameToLayer("Obstacle");
            // Match the ground footprint, leaving the lid free for actors walking behind it.
            // Register before baking routes so physics and enemy steering agree.
            foreach (var prop in scenery.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!prop.sprite || !prop.sprite.name.StartsWith("Cacamba_", System.StringComparison.Ordinal) ||
                    prop.TryGetComponent<Collider2D>(out _)) continue;
                Bounds local = prop.localBounds;
                prop.gameObject.layer = layer;
                var box = prop.gameObject.AddComponent<BoxCollider2D>();
                box.size = new Vector2(local.size.x * .88f, local.size.y * .48f);
                box.offset = new Vector2(local.center.x, local.min.y + local.size.y * .32f);
            }
            var boxes = scenery.GetComponentsInChildren<BoxCollider2D>();
            var obstacles = System.Array.FindAll(boxes, b => b.enabled && !b.isTrigger && b.gameObject.layer == layer);
            var rims = scenery.TryGetComponent<KeplerTerrain>(out _) ? scenery.GetComponents<EdgeCollider2D>() : null;
            if (obstacles.Length == 0 && rims == null) return null;
            var area = new Bounds(core, Vector3.zero);
            foreach (var box in obstacles) area.Encapsulate(box.bounds);
            if (rims != null)
                foreach (var rim in rims) area.Encapsulate(rim.bounds);
            Vector2 extent = Vector2.Max((Vector2)area.max - core, core - (Vector2)area.min);
            int half = Mathf.CeilToInt((Mathf.Max(extent.x, extent.y) + 5f) / Step);
            return new CampaignCityRoutes(core, half, obstacles, rims);
        }

        private CampaignCityRoutes(Vector2 core, int half, BoxCollider2D[] obstacles, EdgeCollider2D[] rims)
        {
            origin = core - Vector2.one * (half * Step);
            width = half * 2 + 1;
            next = new int[width * width];
            System.Array.Fill(next, Unvisited);
            // Include the offset feet of the largest invaders and leave room to round corners.
            foreach (var box in obstacles)
            {
                var bounds = box.bounds;
                int min = Cell((Vector2)bounds.min - Clearance);
                int max = Cell((Vector2)bounds.max + Clearance);
                for (int y = min / width; y <= max / width; y++)
                    for (int x = min % width; x <= max % width; x++)
                        next[y * width + x] = Blocked;
            }

            // Trace the same closed contours that stop the player's feet, including the hole in Blue Eye.
            Bounded = rims != null;
            if (Bounded)
            {
                foreach (var rim in rims)
                {
                    var points = rim.points;
                    for (int i = 1; i < points.Length; i++)
                    {
                        Vector2 a = rim.transform.TransformPoint(points[i - 1]);
                        Vector2 b = rim.transform.TransformPoint(points[i]);
                        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Step));
                        for (int j = 0; j <= steps; j++)
                        {
                            int cell = Cell(Vector2.Lerp(a, b, (float)j / steps));
                            for (int y = -2; y <= 2; y++)
                                for (int x = -3; x <= 3; x++)
                                    next[cell + y * width + x] = Blocked;
                        }
                    }
                }
            }

            FarthestPoint = core;
            int center = Cell(core);
            next[center] = center;
            var queue = new int[next.Length];
            int count = 0;
            queue[count++] = center;
            int[] offsets = { 1, -1, width, -width, width + 1, width - 1, 1 - width, -1 - width };
            for (int head = 0; head < count; head++)
            {
                int from = queue[head];
                if (Bounded && (Position(from) - core).sqrMagnitude > (FarthestPoint - core).sqrMagnitude)
                    FarthestPoint = Position(from);
                foreach (int offset in offsets)
                {
                    int to = from + offset;
                    if (to < 0 || to >= next.Length || next[to] != Unvisited) continue;
                    int dx = to % width - from % width;
                    if (Mathf.Abs(dx) > 1 || next[from + dx] == Blocked || next[to - dx] == Blocked) continue;
                    next[to] = from;
                    queue[count++] = to;
                }
            }
        }

        private int Cell(Vector2 point)
        {
            Vector2 cell = (point - origin) / Step;
            return Mathf.Clamp(Mathf.RoundToInt(cell.y), 0, width - 1) * width
                 + Mathf.Clamp(Mathf.RoundToInt(cell.x), 0, width - 1);
        }

        private Vector2 Position(int index) => origin + new Vector2(index % width, index / width) * Step;

        internal bool CanSpawn(Vector2 point) => next[Cell(point)] >= 0;

        // Work back from a reachable landing cell along the existing collision map.
        // The two exploration nodes approach the same furnace from opposite sides.
        internal void TraceTrail(Vector2 core, Vector2 landing, Vector2[] stops)
        {
            int cell = Cell(core);
            float best = float.PositiveInfinity;
            for (int i = 0; i < next.Length; i++)
            {
                if (next[i] < 0) continue;
                Vector2 point = Position(i);
                float score = (point - landing).sqrMagnitude;
                if (score >= best || (point - core).sqrMagnitude > 19f * 19f) continue;
                best = score;
                cell = i;
            }

            var path = new System.Collections.Generic.List<Vector2> { Position(cell) };
            float distance = 0;
            while (next[cell] != cell)
            {
                cell = next[cell];
                Vector2 point = Position(cell);
                distance += Vector2.Distance(path[path.Count - 1], point);
                path.Add(point);
            }

            // Drop any long detour at the beginning so dim light pools still overlap.
            float step = Mathf.Min(4.25f, distance / stops.Length);
            float remaining = 0;
            int j = path.Count - 1;
            for (int i = stops.Length - 1; i >= 0; i--)
            {
                remaining += step;
                while (j > 0 && remaining > 0)
                {
                    remaining -= Vector2.Distance(path[j], path[j - 1]);
                    j--;
                }
                stops[i] = path[j];
            }
        }

        internal static Vector2 Direction(Vector2 from, Transform target)
        {
            Vector2 direct = (Vector2)target.position - from;
            var mission = CampaignMissionRuntime.Active;
            if (mission == null || target != mission.DefenseCore || mission.CityRoutes == null || direct.sqrMagnitude < 25f)
                return direct.normalized;
            return mission.CityRoutes.Steer(from, direct);
        }

        private Vector2 Steer(Vector2 from, Vector2 direct)
        {
            int cell = Cell(from);
            if (next[cell] < 0)
            {
                // Knockback or crowd pressure can push an enemy inside the clearance margin.
                float best = float.PositiveInfinity;
                int exit = -1;
                int row = cell / width, col = cell % width;
                for (int y = Mathf.Max(0, row - 5); y <= Mathf.Min(width - 1, row + 5); y++)
                    for (int x = Mathf.Max(0, col - 5); x <= Mathf.Min(width - 1, col + 5); x++)
                    {
                        int candidate = y * width + x;
                        if (next[candidate] < 0) continue;
                        float distance = (Position(candidate) - from).sqrMagnitude;
                        if (distance >= best) continue;
                        best = distance;
                        exit = candidate;
                    }
                if (exit < 0) return direct.normalized;
                cell = exit;
            }
            // Aim ahead to smooth the grid steps, without skipping narrow turns.
            for (int i = 0; i < 3; i++) cell = next[cell];
            return (Position(cell) - from).normalized;
        }
    }
}
