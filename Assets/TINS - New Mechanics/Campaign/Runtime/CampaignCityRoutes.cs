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

        internal static CampaignCityRoutes Build(Transform scenery, Vector2 core)
        {
            var boxes = scenery.GetComponentsInChildren<BoxCollider2D>();
            int layer = LayerMask.NameToLayer("Obstacle");
            var obstacles = System.Array.FindAll(boxes, b => b.enabled && !b.isTrigger && b.gameObject.layer == layer);
            if (obstacles.Length == 0) return null;
            var area = new Bounds(core, Vector3.zero);
            foreach (var box in obstacles) area.Encapsulate(box.bounds);
            Vector2 extent = Vector2.Max((Vector2)area.max - core, core - (Vector2)area.min);
            int half = Mathf.CeilToInt((Mathf.Max(extent.x, extent.y) + 5f) / Step);
            return new CampaignCityRoutes(core, half, obstacles);
        }

        private CampaignCityRoutes(Vector2 core, int half, BoxCollider2D[] obstacles)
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

            int center = Cell(core);
            next[center] = center;
            var queue = new int[next.Length];
            int count = 0;
            queue[count++] = center;
            int[] offsets = { 1, -1, width, -width, width + 1, width - 1, 1 - width, -1 - width };
            for (int head = 0; head < count; head++)
            {
                int from = queue[head];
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
