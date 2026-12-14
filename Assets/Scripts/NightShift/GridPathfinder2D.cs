using System.Collections.Generic;
using UnityEngine;

namespace NightShiftLastCheckout
{
    /// <summary>Small runtime A* grid for the cashier. It samples only the existing 2D obstacle layer.</summary>
    public static class GridPathfinder2D
    {
        const float CellSize = .7f;
        static readonly Vector2 Origin = new Vector2(-18.2f, -9.4f);
        const int Width = 52;
        const int Height = 26;

        struct OpenNode { public int index; public float score; public OpenNode(int i, float s) { index = i; score = s; } }

        public static List<Vector2> FindPath(Vector2 start, Vector2 goal, LayerMask obstacles, float clearance)
        {
            var blocked = new bool[Width * Height];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    blocked[Index(x, y)] = IsBlocked(Position(x, y), clearance, obstacles);

            Vector2Int from = NearestOpen(Cell(start), blocked);
            Vector2Int to = NearestOpen(Cell(goal), blocked);
            if (from.x < 0 || to.x < 0) return new List<Vector2>();
            int startIndex = Index(from.x, from.y), goalIndex = Index(to.x, to.y);
            var previous = new int[blocked.Length]; var cost = new float[blocked.Length]; var closed = new bool[blocked.Length];
            for (int i = 0; i < blocked.Length; i++) { previous[i] = -1; cost[i] = float.PositiveInfinity; }
            cost[startIndex] = 0;
            var open = new List<OpenNode> { new OpenNode(startIndex, Heuristic(from, to)) };
            int[] dx = { -1, 0, 1, -1, 1, -1, 0, 1 };
            int[] dy = { -1, -1, -1, 0, 0, 1, 1, 1 };
            while (open.Count > 0)
            {
                OpenNode nextNode = PopBest(open); int current = nextNode.index;
                if (closed[current]) continue;
                if (current == goalIndex) break;
                closed[current] = true;
                int cx = current % Width, cy = current / Width;
                for (int n = 0; n < dx.Length; n++)
                {
                    int nx = cx + dx[n], ny = cy + dy[n];
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    int next = Index(nx, ny); if (blocked[next] || closed[next]) continue;
                    if (dx[n] != 0 && dy[n] != 0 && (blocked[Index(cx + dx[n], cy)] || blocked[Index(cx, cy + dy[n])])) continue;
                    float nextCost = cost[current] + (dx[n] != 0 && dy[n] != 0 ? 1.4142f : 1f);
                    if (nextCost >= cost[next]) continue;
                    cost[next] = nextCost; previous[next] = current;
                    open.Add(new OpenNode(next, nextCost + Heuristic(new Vector2Int(nx, ny), to)));
                }
            }

            if (startIndex != goalIndex && previous[goalIndex] < 0) return new List<Vector2> { Position(to.x, to.y) };
            var path = new List<Vector2>();
            for (int at = goalIndex; at != startIndex && at >= 0; at = previous[at]) path.Add(Position(at % Width, at / Width));
            path.Reverse();
            Vector2Int requestedGoalCell = Cell(goal);
            if (!blocked[Index(requestedGoalCell.x, requestedGoalCell.y)] &&
                (path.Count == 0 || Vector2.Distance(path[path.Count - 1], goal) > .5f)) path.Add(goal);
            return path;
        }

        static OpenNode PopBest(List<OpenNode> open)
        {
            int best = 0;
            for (int i = 1; i < open.Count; i++) if (open[i].score < open[best].score) best = i;
            OpenNode node = open[best]; open[best] = open[open.Count - 1]; open[open.Count - 1] = node;
            open.RemoveAt(open.Count - 1); return node;
        }

        static Vector2Int Cell(Vector2 world) => new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((world.x - Origin.x) / CellSize), 0, Width - 1), Mathf.Clamp(Mathf.RoundToInt((world.y - Origin.y) / CellSize), 0, Height - 1));
        static Vector2 Position(int x, int y) => Origin + new Vector2(x * CellSize, y * CellSize);
        static int Index(int x, int y) => y * Width + x;
        static float Heuristic(Vector2Int a, Vector2Int b) { int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y); return Mathf.Max(dx, dy) + .4142f * Mathf.Min(dx, dy); }
        public static bool IsBlocked(Vector2 feetPosition, float clearance, LayerMask obstacles)
        {
            float height = clearance * 2f + .26f;
            Vector2 size = new Vector2(clearance * 2f, height);
            return Physics2D.OverlapCapsule(feetPosition + Vector2.up * (height * .5f), size, CapsuleDirection2D.Vertical, 0f, obstacles) != null;
        }
        static Vector2Int NearestOpen(Vector2Int origin, bool[] blocked)
        {
            if (!blocked[Index(origin.x, origin.y)]) return origin;
            for (int radius = 1; radius < 8; radius++)
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (Mathf.Abs(x) != radius && Mathf.Abs(y) != radius) continue;
                        int nx = origin.x + x, ny = origin.y + y;
                        if (nx >= 0 && ny >= 0 && nx < Width && ny < Height && !blocked[Index(nx, ny)]) return new Vector2Int(nx, ny);
                    }
            return new Vector2Int(-1, -1);
        }
    }
}
