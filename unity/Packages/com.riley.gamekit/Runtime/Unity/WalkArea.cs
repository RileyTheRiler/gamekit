using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GameKit.Unity
{
    /// <summary>
    /// Walkable XZ floor with blocked rectangles, string-pulled A* paths, turn-gated actor motion,
    /// and a green/red walkmask debug overlay + PNG exporter for paint-to-fix navigation checks.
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

        [Header("Walkmask Debug Overlay")]
        public bool ShowDebugOverlay = false;
        public float OverlayHeight = 0.025f;
        public int OverlayPixelsPerCell = 8;

        private readonly List<Vector3> _path = new List<Vector3>();
        private GameObject _overlayQuad;
        private Texture2D _overlayTex;
        private Material _overlayMat;

        public IReadOnlyList<Vector3> Path { get { return _path; } }

        private void Start()
        {
            if (ShowDebugOverlay)
                SetDebugOverlayVisible(true);
        }

        private void OnDestroy()
        {
            DisposeOverlay();
        }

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
                if (Crosses(p, q, Obstacles[i])) return false;
            }
            return true;
        }

        public bool PlanTo(Vector3 from, Vector3 to)
        {
            return PlanPath(from, to, _path);
        }

        /// <summary>
        /// Plans a string-pulled A* path into caller-owned outPath so multiple actors can navigate simultaneously.
        /// </summary>
        public bool PlanPath(Vector3 from, Vector3 to, List<Vector3> outPath)
        {
            if (outPath == null) return false;
            outPath.Clear();
            from.y = 0f;
            to.y = 0f;
            if (!Clear(to)) return false;
            if (ClearLine(from, to))
            {
                outPath.Add(to);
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

            PullString(from, raw, outPath);
            return outPath.Count > 0;
        }

        /// <summary>
        /// Finds the open floor closest to p, within maxDistance. With reachableFrom, only floor that can
        /// be walked to from there counts. Use it for spots inside furniture, such as a chair.
        /// </summary>
        public bool TryFindOpenNear(Vector3 p, float maxDistance, Vector3? reachableFrom, out Vector3 spot)
        {
            spot = p;
            HashSet<Vector2Int> reachable = null;
            if (reachableFrom.HasValue)
            {
                reachable = ReachableCells(reachableFrom.Value);
                if (reachable == null) return false;
            }
            int reach = Mathf.CeilToInt(maxDistance / Cell);
            var center = new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
            float best = maxDistance * maxDistance;
            bool found = false;
            for (int dx = -reach; dx <= reach; dx++)
            {
                for (int dz = -reach; dz <= reach; dz++)
                {
                    var c = new Vector2Int(center.x + dx, center.y + dz);
                    var at = new Vector3(c.x * Cell, p.y, c.y * Cell);
                    float d = (at - p).sqrMagnitude;
                    if (d > best || (found && d == best) || !IsCellOpen(c)) continue;
                    if (reachable != null && !reachable.Contains(c)) continue;
                    best = d;
                    spot = at;
                    found = true;
                }
            }
            return found;
        }

        private HashSet<Vector2Int> ReachableCells(Vector3 from)
        {
            from.y = 0f;
            var start = FindNearestOpen(from, int.MinValue, int.MaxValue, int.MinValue, int.MaxValue);
            if (!start.HasValue) return null;
            var seen = new HashSet<Vector2Int> { start.Value };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start.Value);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                for (int side = 0; side < 4; side++)
                {
                    var next = new Vector2Int(c.x + (side == 0 ? 1 : side == 1 ? -1 : 0), c.y + (side == 2 ? 1 : side == 3 ? -1 : 0));
                    // Cells outside Limits are never open, so this always ends.
                    if (!seen.Contains(next) && IsCellOpen(next))
                    {
                        seen.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
            return seen;
        }

        /// <summary>
        /// Steps an actor along the planned path (or WASD input when no path is active),
        /// gating forward translation on sharp turns so the actor never slides sideways.
        /// </summary>
        public bool MoveActor(Transform actor, Vector2 wasdInput, float dt)
        {
            if (wasdInput.sqrMagnitude > 0.001f)
            {
                _path.Clear();
                Vector3 dir = new Vector3(wasdInput.x, 0f, wasdInput.y).normalized;
                StepActorDirection(actor, dir, Speed * dt, dt);
                return true;
            }
            return MoveActorAlongPath(actor, _path, dt);
        }

        /// <summary>
        /// Steps an actor along a caller-owned waypoint list with turn-gated motion.
        /// Returns true while still moving, false once the path completes or is empty.
        /// </summary>
        public bool MoveActorAlongPath(Transform actor, List<Vector3> path, float dt)
        {
            if (actor == null || path == null || path.Count == 0)
                return false;

            Vector3 target = path[0];
            Vector3 delta = new Vector3(target.x - actor.position.x, 0f, target.z - actor.position.z);
            float dist = delta.magnitude;
            if (dist <= Arrive)
            {
                actor.position = new Vector3(target.x, actor.position.y, target.z);
                path.RemoveAt(0);
                return path.Count > 0;
            }

            Vector3 dir = delta / dist;
            float maxStep = Mathf.Min(Speed * dt, dist);
            StepActorDirection(actor, dir, maxStep, dt);
            return true;
        }

        private void StepActorDirection(Transform actor, Vector3 dir, float maxStep, float dt)
        {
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
        }

        public bool IsCellWalkable(int cellX, int cellZ)
        {
            return IsCellOpen(new Vector2Int(cellX, cellZ));
        }

        /// <summary>
        /// Renders a north-up (+Z at top, +X at right) green/red clearance map of Limits & Obstacles.
        /// Green = walkable, amber = clearance edge, red = blocked, cyan = planned path.
        /// </summary>
        public Texture2D RenderWalkmaskTexture(int pixelsPerCell = 8, bool includePath = true, Vector3? actorPos = null)
        {
            int ppc = Mathf.Clamp(pixelsPerCell, 2, 32);
            float cellSize = Mathf.Max(0.05f, Cell);
            int cols = Mathf.Max(1, Mathf.CeilToInt(Limits.width / cellSize));
            int rows = Mathf.Max(1, Mathf.CeilToInt(Limits.height / cellSize));
            int w = cols * ppc;
            int h = rows * ppc;

            var pixels = new Color32[w * h];
            var walkable = new Color32(46, 196, 78, 155);
            var walkableGrid = new Color32(34, 156, 60, 165);
            var marginBlocked = new Color32(230, 128, 36, 185);
            var solidBlocked = new Color32(218, 42, 42, 200);
            var blockedGrid = new Color32(165, 26, 26, 205);

            float half = cellSize * 0.5f;
            for (int r = 0; r < rows; r++)
            {
                float cz = Limits.yMin + (r + 0.5f) * cellSize;
                for (int c = 0; c < cols; c++)
                {
                    float cx = Limits.xMin + (c + 0.5f) * cellSize;
                    bool centerClear = Clear(new Vector3(cx, 0f, cz));
                    bool boxOpen = centerClear && IsBoxOpen(cx, cz, half);

                    Color32 fill = boxOpen ? walkable : (centerClear ? marginBlocked : solidBlocked);
                    Color32 edge = boxOpen ? walkableGrid : blockedGrid;

                    int baseX = c * ppc;
                    int baseY = r * ppc;
                    for (int py = 0; py < ppc; py++)
                    {
                        int rowOff = (baseY + py) * w;
                        for (int px = 0; px < ppc; px++)
                        {
                            bool isGrid = ppc >= 4 && (px == 0 || py == 0);
                            pixels[rowOff + baseX + px] = isGrid ? edge : fill;
                        }
                    }
                }
            }

            // Crisp obstacle rect outlines for paint-to-fix clarity
            var outline = new Color32(255, 225, 225, 235);
            for (int i = 0; i < Obstacles.Count; i++)
            {
                Rect ob = Obstacles[i];
                int x0 = WorldXToPixel(ob.xMin, w);
                int x1 = WorldXToPixel(ob.xMax, w);
                int y0 = WorldZToPixel(ob.yMin, h);
                int y1 = WorldZToPixel(ob.yMax, h);
                DrawLine(pixels, w, h, x0, y0, x1, y0, outline);
                DrawLine(pixels, w, h, x1, y0, x1, y1, outline);
                DrawLine(pixels, w, h, x1, y1, x0, y1, outline);
                DrawLine(pixels, w, h, x0, y1, x0, y0, outline);
            }

            if (includePath && _path.Count > 0)
            {
                var pathCol = new Color32(45, 235, 255, 255);
                Vector3 prev = actorPos.HasValue ? actorPos.Value : _path[0];
                for (int i = 0; i < _path.Count; i++)
                {
                    int x0 = WorldXToPixel(prev.x, w);
                    int y0 = WorldZToPixel(prev.z, h);
                    int x1 = WorldXToPixel(_path[i].x, w);
                    int y1 = WorldZToPixel(_path[i].z, h);
                    DrawLine(pixels, w, h, x0, y0, x1, y1, pathCol);
                    DrawDisc(pixels, w, h, x1, y1, 2, pathCol);
                    prev = _path[i];
                }
            }

            if (actorPos.HasValue)
            {
                int ax = WorldXToPixel(actorPos.Value.x, w);
                int ay = WorldZToPixel(actorPos.Value.z, h);
                DrawDisc(pixels, w, h, ax, ay, 3, new Color32(255, 255, 255, 255));
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "WalkmaskOverlay";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Exports the green/red walkmask texture directly to a PNG file for visual inspection or paint-to-fix edits.
        /// </summary>
        public string ExportWalkmaskPng(string filePath, int pixelsPerCell = 8, bool includePath = true, Vector3? actorPos = null)
        {
            string dir = System.IO.Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            Texture2D tex = RenderWalkmaskTexture(pixelsPerCell, includePath, actorPos);
            try
            {
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
            }
            finally
            {
                DestroyImmediate(tex);
            }
            return filePath;
        }

        public void SetDebugOverlayVisible(bool visible, Vector3? actorPos = null)
        {
            ShowDebugOverlay = visible;
            if (!visible)
            {
                if (_overlayQuad != null) _overlayQuad.SetActive(false);
                return;
            }
            RefreshDebugOverlay(actorPos);
        }

        public void RefreshDebugOverlay(Vector3? actorPos = null)
        {
            if (_overlayQuad == null)
            {
                _overlayQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _overlayQuad.name = "WalkmaskOverlay";
                _overlayQuad.transform.SetParent(transform, false);
                var col = _overlayQuad.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                _overlayMat = new Material(shader);
                _overlayMat.name = "WalkmaskOverlayMat";
                var mr = _overlayQuad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _overlayMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            if (_overlayTex != null)
            {
                if (Application.isPlaying) Destroy(_overlayTex);
                else DestroyImmediate(_overlayTex);
            }

            _overlayTex = RenderWalkmaskTexture(OverlayPixelsPerCell, true, actorPos);
            _overlayMat.mainTexture = _overlayTex;
            if (_overlayMat.HasProperty("_BaseMap"))
                _overlayMat.SetTexture("_BaseMap", _overlayTex);

            _overlayQuad.transform.position = new Vector3(Limits.center.x, OverlayHeight, Limits.center.y);
            _overlayQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _overlayQuad.transform.localScale = new Vector3(Limits.width, Limits.height, 1f);
            _overlayQuad.SetActive(true);
        }

        private void DisposeOverlay()
        {
            if (_overlayTex != null)
            {
                if (Application.isPlaying) Destroy(_overlayTex);
                else DestroyImmediate(_overlayTex);
                _overlayTex = null;
            }
            if (_overlayMat != null)
            {
                if (Application.isPlaying) Destroy(_overlayMat);
                else DestroyImmediate(_overlayMat);
                _overlayMat = null;
            }
            if (_overlayQuad != null)
            {
                if (Application.isPlaying) Destroy(_overlayQuad);
                else DestroyImmediate(_overlayQuad);
                _overlayQuad = null;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.18f, 0.85f, 0.35f, 0.9f);
            Gizmos.DrawWireCube(
                new Vector3(Limits.center.x, 0.05f, Limits.center.y),
                new Vector3(Limits.width, 0.02f, Limits.height));

            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.45f);
            for (int i = 0; i < Obstacles.Count; i++)
            {
                Rect r = Obstacles[i];
                Gizmos.DrawCube(
                    new Vector3(r.center.x, 0.08f, r.center.y),
                    new Vector3(r.width, 0.12f, r.height));
            }

            if (_path.Count > 1)
            {
                Gizmos.color = Color.cyan;
                for (int i = 1; i < _path.Count; i++)
                    Gizmos.DrawLine(_path[i - 1] + Vector3.up * 0.1f, _path[i] + Vector3.up * 0.1f);
            }
        }

        private bool IsBoxOpen(float cx, float cz, float half)
        {
            var box = new Rect(cx - half, cz - half, half * 2f, half * 2f);
            if (!Limits.Contains(new Vector2(box.xMin, box.yMin)) ||
                !Limits.Contains(new Vector2(box.xMax, box.yMax)))
                return false;
            for (int i = 0; i < Obstacles.Count; i++)
            {
                if (Obstacles[i].Overlaps(box)) return false;
            }
            return true;
        }

        private int WorldXToPixel(float x, int width)
        {
            float t = Limits.width > 0.0001f ? (x - Limits.xMin) / Limits.width : 0f;
            return Mathf.Clamp(Mathf.RoundToInt(t * (width - 1)), 0, width - 1);
        }

        private int WorldZToPixel(float z, int height)
        {
            float t = Limits.height > 0.0001f ? (z - Limits.yMin) / Limits.height : 0f;
            return Mathf.Clamp(Mathf.RoundToInt(t * (height - 1)), 0, height - 1);
        }

        private static void DrawLine(Color32[] pixels, int w, int h, int x0, int y0, int x1, int y1, Color32 col)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            while (true)
            {
                if (x0 >= 0 && x0 < w && y0 >= 0 && y0 < h)
                    pixels[y0 * w + x0] = col;
                if (x0 == x1 && y0 == y1) break;
                int e2 = err * 2;
                if (e2 > -dy) { err -= dy; x0 += sx; }
                if (e2 < dx) { err += dx; y0 += sy; }
            }
        }

        private static void DrawDisc(Color32[] pixels, int w, int h, int cx, int cy, int r, Color32 col)
        {
            int r2 = r * r;
            for (int dy = -r; dy <= r; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= h) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r2) continue;
                    int px = cx + dx;
                    if (px >= 0 && px < w) pixels[py * w + px] = col;
                }
            }
        }

        private bool IsCellOpen(Vector2Int c)
        {
            return IsBoxOpen(c.x * Cell, c.y * Cell, Cell * 0.5f);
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

        /// <summary>
        /// True when any point of the line from p to q is inside the rect. Like Rect.Contains, the min
        /// edges count as inside and the max edges don't, so a clear line is one an actor can walk.
        /// </summary>
        private static bool Crosses(Vector2 p, Vector2 q, Rect r)
        {
            float enter = 0f, exit = 1f;
            bool enterInside = true, exitInside = true;
            return Clip(p.x, q.x - p.x, r.xMin, r.xMax, ref enter, ref enterInside, ref exit, ref exitInside)
                && Clip(p.y, q.y - p.y, r.yMin, r.yMax, ref enter, ref enterInside, ref exit, ref exitInside)
                && (enter < exit || (enter == exit && enterInside && exitInside));
        }

        /// <summary>Narrows the part of the line, from 0 to 1, that lies between min and max on one axis.</summary>
        private static bool Clip(float start, float delta, float min, float max,
            ref float enter, ref bool enterInside, ref float exit, ref bool exitInside)
        {
            if (delta == 0f) return start >= min && start < max;
            float atMin = (min - start) / delta;
            float atMax = (max - start) / delta;
            float first = delta > 0f ? atMin : atMax;
            float last = delta > 0f ? atMax : atMin;
            // Only the end that lies on the min edge is inside.
            if (first > enter) { enter = first; enterInside = delta > 0f; }
            else if (first == enter) enterInside &= delta > 0f;
            if (last < exit) { exit = last; exitInside = delta < 0f; }
            else if (last == exit) exitInside &= delta < 0f;
            return true;
        }
    }
}
