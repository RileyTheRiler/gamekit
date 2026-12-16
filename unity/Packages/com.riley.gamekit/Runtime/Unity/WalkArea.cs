using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Walkable XZ floor with blocked rectangles, string-pulled A* paths, and turn-gated actor motion.
    /// Ports GameKit's staging/walk_area.gd (including PR #7 turn facing and clear-line string pull).
    /// </summary>
    public sealed class WalkArea : MonoBehaviour
    {
        public Rect Limits = new Rect(-5f, -5f, 10f, 10f);
        public List<Rect> Obstacles = new List<Rect>();
        public float Cell = 0.2f;
        public float Speed = 2.0f;
        public float Arrive = 0.055f;
        public float TurnRate = 9.0f;
        public float TurnGateDegrees = 12.0f;

        private readonly List<Vector3> _path = new List<Vector3>();
        public IReadOnlyList<Vector3> Path { get { return _path; } }

        public bool Clear(Vector3 p)
        {
            var flat = new Vector2(p.x, p.z);
            if (!Limits.Contains(flat)) return false;
            for (int i = 0; i < Obstacles.Count; i++)
            {
                if (Obstacles[i].Contains(flat)) return false;
            }
            return true;
        }

        public bool ClearLine(Vector3 a, Vector3 b)
        {
            if (!Clear(a) || !Clear(b)) return false;
            var p = new Vector2(a.x, a.z);
            var q = new Vector2(b.x, b.z);
            for (int i = 0; i < Obstacles.Count; i++)
            {
                var r = Obstacles[i];
                var c0 = new Vector2(r.xMin, r.yMin);
                var c1 = new Vector2(r.xMax, r.yMin);
                var c2 = new Vector2(r.xMax, r.yMax);
                var c3 = new Vector2(r.xMin, r.yMax);
                if (SegmentsIntersect(p, q, c0, c1) ||
                    SegmentsIntersect(p, q, c1, c2) ||
                    SegmentsIntersect(p, q, c2, c3) ||
                    SegmentsIntersect(p, q, c3, c0))
                    return false;
            }
            return true;
        }

        public bool PlanTo(Vector3 from, Vector3 to)
        {
            _path.Clear();
            from.y = 0f;
            to.y = 0f;
            if (!Clear(to)) return false;
            if (ClearLine(from, to))
            {
                _path.Add(to);
                return true;
            }

            int minX = Mathf.FloorToInt(Limits.xMin / Cell) - 1;
            int minZ = Mathf.FloorToInt(Limits.yMin / Cell) - 1;
            int maxX = Mathf.CeilToInt(Limits.xMax / Cell) + 1;
            int maxZ = Mathf.CeilToInt(Limits.yMax / Cell) + 1;

            var startCell = FindNearestOpen(from, minX, maxX, minZ, maxZ);
            var goalCell = FindNearestOpen(to, minX, maxX, minZ, maxZ);
            if (!startCell.HasValue || !goalCell.HasValue) return false;

            var route = RunAStar(startCell.Value, goalCell.Value, minX, maxX, minZ, maxZ);
            if (route == null || route.Count == 0) return false;

            var raw = new List<Vector3>(route.Count + 1);
            for (int i = 0; i < route.Count; i++)
                raw.Add(new Vector3(route[i].x * Cell, 0f, route[i].y * Cell));
            raw.Add(to);

            PullString(from, raw, _path);
            return _path.Count > 0;
        }

        /// <summary>
        /// Steps an actor along the planned path (or WASD input when no path is active),
        /// gating forward translation on sharp turns so the actor never slides sideways.
        /// </summary>
        public bool MoveActor(Transform actor, Vector2 wasdInput, float dt)
        {
            Vector3 dir = Vector3.zero;
            float maxStep = Speed * dt;

            if (wasdInput.sqrMagnitude > 0.001f)
            {
                _path.Clear();
                dir = new Vector3(wasdInput.x, 0f, wasdInput.y).normalized;
            }
            else if (_path.Count > 0)
            {
                Vector3 target = _path[0];
                Vector3 delta = new Vector3(target.x - actor.position.x, 0f, target.z - actor.position.z);
                float dist = delta.magnitude;
                if (dist <= Arrive)
                {
                    actor.position = new Vector3(target.x, actor.position.y, target.z);
                    _path.RemoveAt(0);
                    return _path.Count > 0;
                }
                dir = delta / dist;
                maxStep = Mathf.Min(maxStep, dist);
            }
            else
            {
                return false;
            }

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            float t = 1f - Mathf.Exp(-TurnRate * dt);
            actor.rotation = Quaternion.Slerp(actor.rotation, targetRot, t);

            float angle = Quaternion.Angle(actor.rotation, targetRot);
            float speedScale = 1f;
            if (TurnGateDegrees > 0f)
            {
                float half = TurnGateDegrees * 0.5f;
                if (angle >= TurnGateDegrees) speedScale = 0f;
                else if (angle > half) speedScale = 1f - (angle - half) / half;
            }

            if (speedScale > 0f)
            {
                Vector3 next = actor.position + dir * (maxStep * speedScale);
                if (Clear(next))
                    actor.position = next;
            }
            return true;
        }

        private bool IsCellOpen(Vector2Int c)
        {
            float cx = c.x * Cell;
            float cz = c.y * Cell;
            float half = Cell * 0.5f;
            var box = new Rect(cx - half, cz - half, Cell, Cell);
            if (!Limits.Contains(new Vector2(box.xMin, box.yMin)) ||
                !Limits.Contains(new Vector2(box.xMax, box.yMax)))
                return false;
            for (int i = 0; i < Obstacles.Count; i++)
            {
                if (Obstacles[i].Overlaps(box)) return false;
            }
            return true;
        }

        private Vector2Int? FindNearestOpen(Vector3 worldPos, int minX, int maxX, int minZ, int maxZ)
        {
            var center = new Vector2Int(Mathf.RoundToInt(worldPos.x / Cell), Mathf.RoundToInt(worldPos.z / Cell));
            if (IsCellOpen(center)) return center;
            Vector2Int? best = null;
            float bestDist = float.PositiveInfinity;
            for (int r = 1; r <= 3; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        var c = new Vector2Int(center.x + dx, center.y + dz);
                        if (c.x < minX || c.x > maxX || c.y < minZ || c.y > maxZ) continue;
                        if (!IsCellOpen(c)) continue;
                        var p = new Vector3(c.x * Cell, 0f, c.y * Cell);
                        if (!ClearLine(worldPos, p)) continue;
                        float d = (p - worldPos).sqrMagnitude;
                        if (d < bestDist) { bestDist = d; best = c; }
                    }
                }
                if (best.HasValue) return best;
            }
            return null;
        }

        private List<Vector2Int> RunAStar(Vector2Int start, Vector2Int goal, int minX, int maxX, int minZ, int maxZ)
        {
            var open = new List<Vector2Int> { start };
            var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
            var gScore = new Dictionary<Vector2Int, float> { { start, 0f } };
            var fScore = new Dictionary<Vector2Int, float> { { start, Vector2Int.Distance(start, goal) } };
            var closed = new HashSet<Vector2Int>();

            while (open.Count > 0)
            {
                int bestIdx = 0;
                float bestF = fScore[open[0]];
                for (int i = 1; i < open.Count; i++)
                {
                    float f = fScore[open[i]];
                    if (f < bestF) { bestF = f; bestIdx = i; }
                }
                var cur = open[bestIdx];
                if (cur == goal)
                {
                    var result = new List<Vector2Int>();
                    var step = cur;
                    result.Add(step);
                    while (cameFrom.TryGetValue(step, out step))
                        result.Add(step);
                    result.Reverse();
                    return result;
                }
                open.RemoveAt(bestIdx);
                closed.Add(cur);

                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        var nb = new Vector2Int(cur.x + dx, cur.y + dz);
                        if (nb.x < minX || nb.x > maxX || nb.y < minZ || nb.y > maxZ) continue;
                        if (closed.Contains(nb) || !IsCellOpen(nb)) continue;
                        if (dx != 0 && dz != 0)
                        {
                            if (!IsCellOpen(new Vector2Int(cur.x + dx, cur.y)) ||
                                !IsCellOpen(new Vector2Int(cur.x, cur.y + dz)))
                                continue;
                        }
                        float stepCost = (dx != 0 && dz != 0) ? 1.41421356f : 1.0f;
                        float tentativeG = gScore[cur] + stepCost;
                        float existingG;
                        if (!gScore.TryGetValue(nb, out existingG) || tentativeG < existingG)
                        {
                            cameFrom[nb] = cur;
                            gScore[nb] = tentativeG;
                            fScore[nb] = tentativeG + Vector2Int.Distance(nb, goal);
                            if (!open.Contains(nb)) open.Add(nb);
                        }
                    }
                }
            }
            return null;
        }

        private void PullString(Vector3 from, List<Vector3> points, List<Vector3> output)
        {
            Vector3 at = from;
            int i = 0;
            while (i < points.Count)
            {
                int j = points.Count - 1;
                while (j > i && !ClearLine(at, points[j])) j--;
                output.Add(points[j]);
                at = points[j];
                i = j + 1;
            }
        }

        private static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            float d1 = Cross(q2 - q1, p1 - q1);
            float d2 = Cross(q2 - q1, p2 - q1);
            float d3 = Cross(p2 - p1, q1 - p1);
            float d4 = Cross(p2 - p1, q2 - p1);
            if (((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
                ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f)))
                return true;
            return false;
        }

        private static float Cross(Vector2 a, Vector2 b) { return a.x * b.y - a.y * b.x; }
    }
}
