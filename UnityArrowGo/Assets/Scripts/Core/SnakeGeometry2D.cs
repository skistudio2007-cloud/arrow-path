using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.Core
{
    public sealed class SnakeGeometryScratch
    {
        public readonly List<Vector2> RawPoints = new List<Vector2>(64);
        public readonly List<Vector2> SmoothPoints = new List<Vector2>(192);
        public readonly List<float> CumulativeLengths = new List<float>(256);
        public readonly List<Vector2> ExtendedPoints = new List<Vector2>(256);
        public readonly List<Vector2> SlicedPoints = new List<Vector2>(256);

        public readonly List<Vector3> Vertices = new List<Vector3>(768);
        public readonly List<Vector2> Uvs = new List<Vector2>(768);
        public readonly List<Color32> Colors = new List<Color32>(768);
        public readonly List<int> Triangles = new List<int>(1536);

        public void ClearMeshBuffers()
        {
            Vertices.Clear();
            Uvs.Clear();
            Colors.Clear();
            Triangles.Clear();
        }
    }

    public static class SnakeGeometry2D
    {
        public const float DefaultCellSize = GameConstants.BaseCellSize; // 36f
        public const int BezierSteps = 6;
        public const float HalfPi = Mathf.PI * 0.5f;

        public static float GetCornerRadius(float cellSize) => Mathf.Max(7f, cellSize * 0.28f);
        public static float GetArrowHeadSize(float cellSize) => Mathf.Max(11f, cellSize * 0.38f);
        public static float GetStrokeWidth(float cellSize) => Mathf.Clamp(cellSize * 0.12f, 3.6f, 5.2f);

        public static Vector2 GridToWorld(int r, int c, int rows, int cols, float cellSize = DefaultCellSize)
        {
            float boardW = cols * cellSize;
            float boardH = rows * cellSize;
            float x = (c + 0.5f) * cellSize - boardW * 0.5f;
            float y = boardH * 0.5f - (r + 0.5f) * cellSize;
            return new Vector2(x, y);
        }

        public static void PopulateRawPoints(ArrowData arrow, int rows, int cols, float cellSize, List<Vector2> dst)
        {
            dst.Clear();
            if (arrow == null || arrow.r == null) return;
            for (int i = 0; i < arrow.r.Length; i++)
            {
                dst.Add(GridToWorld(arrow.r[i], arrow.c[i], rows, cols, cellSize));
            }
        }

        public static void BuildSmoothPoints(List<Vector2> points, float cornerRadius, List<Vector2> dst)
        {
            dst.Clear();
            int count = points.Count;
            if (count == 0) return;
            if (count < 2)
            {
                dst.Add(points[0]);
                return;
            }

            dst.Add(points[0]);
            for (int i = 1; i < count - 1; i++)
            {
                Vector2 pPrev = points[i - 1];
                Vector2 pCurr = points[i];
                Vector2 pNext = points[i + 1];

                Vector2 dIn = pCurr - pPrev;
                float lenIn = dIn.magnitude;
                Vector2 dOut = pNext - pCurr;
                float lenOut = dOut.magnitude;

                if (lenIn < 0.001f || lenOut < 0.001f)
                {
                    dst.Add(pCurr);
                    continue;
                }

                Vector2 uIn = dIn / lenIn;
                Vector2 uOut = dOut / lenOut;

                if (Vector2.Dot(uIn, uOut) > 0.995f)
                {
                    dst.Add(pCurr);
                    continue;
                }

                float r = Mathf.Min(cornerRadius, lenIn * 0.45f, lenOut * 0.45f);
                Vector2 bStart = pCurr - uIn * r;
                Vector2 bEnd = pCurr + uOut * r;

                for (int s = 0; s <= BezierSteps; s++)
                {
                    float t = s / (float)BezierSteps;
                    float omt = 1f - t;
                    Vector2 pt = (omt * omt) * bStart + (2f * omt * t) * pCurr + (t * t) * bEnd;
                    if ((dst[dst.Count - 1] - pt).sqrMagnitude > 0.0001f)
                    {
                        dst.Add(pt);
                    }
                }
            }

            Vector2 last = points[count - 1];
            if ((dst[dst.Count - 1] - last).sqrMagnitude > 0.0001f)
            {
                dst.Add(last);
            }
        }

        public static float ComputeCumulativeLengths(List<Vector2> pts, List<float> lengths)
        {
            lengths.Clear();
            if (pts.Count == 0) return 0f;
            float acc = 0f;
            lengths.Add(0f);
            for (int i = 1; i < pts.Count; i++)
            {
                acc += Vector2.Distance(pts[i - 1], pts[i]);
                lengths.Add(acc);
            }
            return acc;
        }

        public static Vector2 SamplePolyline(List<Vector2> pts, List<float> lengths, float targetDist, out Vector2 tangent)
        {
            int n = pts.Count;
            if (n == 0) { tangent = Vector2.right; return Vector2.zero; }
            if (n == 1) { tangent = Vector2.right; return pts[0]; }

            float total = lengths[n - 1];
            if (targetDist <= 0f)
            {
                Vector2 d0 = pts[1] - pts[0];
                tangent = d0.sqrMagnitude > 1e-6f ? d0.normalized : Vector2.right;
                return pts[0] + tangent * targetDist;
            }
            if (targetDist >= total)
            {
                Vector2 dn = pts[n - 1] - pts[n - 2];
                tangent = dn.sqrMagnitude > 1e-6f ? dn.normalized : Vector2.right;
                return pts[n - 1] + tangent * (targetDist - total);
            }

            int lo = 0;
            int hi = n - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (lengths[mid] <= targetDist) lo = mid;
                else hi = mid - 1;
            }

            float segStart = lengths[lo];
            float segEnd = lengths[lo + 1];
            float segLen = segEnd - segStart;
            float frac = segLen > 1e-5f ? (targetDist - segStart) / segLen : 0f;
            Vector2 d = pts[lo + 1] - pts[lo];
            tangent = d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right;
            return Vector2.LerpUnclamped(pts[lo], pts[lo + 1], frac);
        }

        public static void BuildExtendedPath(
            List<Vector2> baseSmooth,
            Vector2 headDir,
            float extensionDist,
            List<Vector2> dst)
        {
            dst.Clear();
            if (baseSmooth.Count == 0) return;
            for (int i = 0; i < baseSmooth.Count; i++)
                dst.Add(baseSmooth[i]);

            if (extensionDist > 0.01f)
            {
                Vector2 last = baseSmooth[baseSmooth.Count - 1];
                dst.Add(last + headDir * extensionDist);
            }
        }

        public static void SlicePolyline(
            List<Vector2> pts,
            List<float> lengths,
            float startDist,
            float endDist,
            List<Vector2> dst,
            out Vector2 headTangent)
        {
            dst.Clear();
            headTangent = Vector2.right;
            int n = pts.Count;
            if (n < 2)
            {
                if (n == 1) dst.Add(pts[0]);
                return;
            }

            float sDist = Mathf.Max(0f, startDist);
            float eDist = Mathf.Max(sDist, endDist);

            Vector2 startPt = SamplePolyline(pts, lengths, sDist, out _);
            dst.Add(startPt);

            for (int i = 1; i < n - 1; i++)
            {
                float d = lengths[i];
                if (d > sDist + 0.01f && d < eDist - 0.01f)
                {
                    dst.Add(pts[i]);
                }
            }

            Vector2 endPt = SamplePolyline(pts, lengths, eDist, out headTangent);
            if ((dst[dst.Count - 1] - endPt).sqrMagnitude > 0.0001f)
            {
                dst.Add(endPt);
            }
            else if (dst.Count == 1)
            {
                dst.Add(endPt + headTangent * 0.01f);
            }
        }

        private static Color32 SampleGradient(Color32[] stops, float t, byte alphaOverride = 255)
        {
            if (stops == null || stops.Length == 0) return new Color32(15, 23, 42, alphaOverride);
            if (stops.Length == 1) { var c = stops[0]; c.a = alphaOverride; return c; }
            float scaled = Mathf.Clamp01(t) * (stops.Length - 1);
            int idx = Mathf.Min(stops.Length - 2, Mathf.FloorToInt(scaled));
            float frac = scaled - idx;
            Color32 a = stops[idx];
            Color32 b = stops[idx + 1];
            return new Color32(
                (byte)Mathf.RoundToInt(a.r + (b.r - a.r) * frac),
                (byte)Mathf.RoundToInt(a.g + (b.g - a.g) * frac),
                (byte)Mathf.RoundToInt(a.b + (b.b - a.b) * frac),
                alphaOverride);
        }

        /// <summary>
        /// Emits anti-aliased spline ribbon + rounded tail cap + exact triangular arrowhead into Mesh.
        /// Supports solid color, multi-stop per-vertex arc-length gradient, background halo glow pass,
        /// and arrowhead spring scale pop for draw-in animations!
        /// </summary>
        public static void BuildArrowMesh(
            Mesh mesh,
            SnakeGeometryScratch scratch,
            List<Vector2> pathPoints,
            Vector2 headDir,
            float strokeWidth,
            float headSize,
            Color32 mainColor,
            Color32? shadowColor = null,
            Vector2 shadowOffset = default,
            Color32[] gradientStops = null,
            Color32? haloColor = null,
            float haloExtraWidth = 0f,
            float headScale = 1f)
        {
            scratch.ClearMeshBuffers();
            if (pathPoints == null || pathPoints.Count < 2)
            {
                mesh.Clear();
                return;
            }

            float halfW = strokeWidth * 0.5f;
            Vector2 tip = pathPoints[pathPoints.Count - 1];
            Vector2 headNorm = headDir.sqrMagnitude > 1e-6f ? headDir.normalized : Vector2.up;
            Vector2 headPerp = new Vector2(-headNorm.y, headNorm.x);

            float totalLen = 0f;
            for (int i = 1; i < pathPoints.Count; i++)
                totalLen += Vector2.Distance(pathPoints[i - 1], pathPoints[i]);
            if (totalLen < 0.001f) totalLen = 1f;

            // Optional halo glow pass BEHIND arrow (hint blue glow / blocked red glow)
            if (haloColor.HasValue && haloColor.Value.a > 0 && haloExtraWidth > 0.1f)
            {
                EmitArrowPass(scratch, pathPoints, tip, headNorm, headPerp,
                    halfW + haloExtraWidth * 0.5f, headSize + haloExtraWidth * 0.7f,
                    totalLen, haloColor.Value, null, Vector2.zero, headScale > 0.01f ? headScale : 1f, includeHead: true);
            }

            // Optional subtle shadow pass (dark mode only in caller, matching MazeArrowRenderer.tsx:566)
            if (shadowColor.HasValue && shadowColor.Value.a > 0)
            {
                EmitArrowPass(scratch, pathPoints, tip, headNorm, headPerp,
                    halfW + 0.22f, headSize + 0.35f, totalLen, shadowColor.Value, null, shadowOffset, headScale, includeHead: headScale > 0.01f);
            }

            // Foreground crisp pass (with optional multi-stop tail->head gradient!)
            EmitArrowPass(scratch, pathPoints, tip, headNorm, headPerp,
                halfW, headSize, totalLen, mainColor, gradientStops, Vector2.zero, headScale, includeHead: headScale > 0.01f);

            mesh.Clear(false);
            mesh.SetVertices(scratch.Vertices);
            mesh.SetUVs(0, scratch.Uvs);
            mesh.SetColors(scratch.Colors);
            mesh.SetTriangles(scratch.Triangles, 0, true);
        }

        private static void EmitArrowPass(
            SnakeGeometryScratch scratch,
            List<Vector2> pathPoints,
            Vector2 tip,
            Vector2 headNorm,
            Vector2 headPerp,
            float halfW,
            float headSize,
            float totalLen,
            Color32 solidColor,
            Color32[] gradientStops,
            Vector2 offset,
            float headScale,
            bool includeHead)
        {
            int n = pathPoints.Count;
            var verts = scratch.Vertices;
            var uvs = scratch.Uvs;
            var cols = scratch.Colors;
            var tris = scratch.Triangles;

            float accumX = 0f;
            bool useGrad = gradientStops != null && gradientStops.Length >= 2;

            for (int i = 0; i < n; i++)
            {
                Vector2 curr = pathPoints[i];
                if (i == n - 1 && includeHead)
                {
                    // Pull shaft slightly back into aerodynamic arrowhead inner curve so tail never pokes out
                    curr -= headNorm * Mathf.Min((curr - pathPoints[n - 2]).magnitude * 0.65f, headSize * 0.55f * headScale);
                }

                if (i > 0) accumX += Vector2.Distance(pathPoints[i - 1], curr);
                Color32 c = useGrad ? SampleGradient(gradientStops, accumX / totalLen, solidColor.a) : solidColor;

                Vector2 tPrev = i > 0 ? (curr - pathPoints[i - 1]) : (pathPoints[1] - curr);
                Vector2 tNext = i < n - 1 ? (pathPoints[i + 1] - pathPoints[i]) : tPrev;
                Vector2 d0 = tPrev.sqrMagnitude > 1e-6f ? tPrev.normalized : headNorm;
                Vector2 d1 = tNext.sqrMagnitude > 1e-6f ? tNext.normalized : d0;

                Vector2 tangent = d0 + d1;
                if (tangent.sqrMagnitude < 1e-5f) tangent = d0;
                else tangent.Normalize();

                Vector2 normal = new Vector2(-tangent.y, tangent.x);
                float miterDot = Mathf.Max(0.45f, Vector2.Dot(normal, new Vector2(-d0.y, d0.x)));
                Vector2 miter = normal * (halfW / miterDot);

                int idx = verts.Count;
                verts.Add(new Vector3(curr.x + miter.x + offset.x, curr.y + miter.y + offset.y, 0f));
                verts.Add(new Vector3(curr.x - miter.x + offset.x, curr.y - miter.y + offset.y, 0f));
                uvs.Add(new Vector2(accumX, -1f));
                uvs.Add(new Vector2(accumX, 1f));
                cols.Add(c);
                cols.Add(c);

                if (i > 0)
                {
                    int p = idx - 2;
                    tris.Add(p);     tris.Add(p + 1); tris.Add(idx);
                    tris.Add(p + 1); tris.Add(idx + 1); tris.Add(idx);
                }
            }

            // Rounded semicircular tail cap at pathPoints[0]
            Color32 tailCol = useGrad ? SampleGradient(gradientStops, 0f, solidColor.a) : solidColor;
            Vector2 tail = pathPoints[0] + offset;
            Vector2 tailDir = pathPoints[1] - pathPoints[0];
            tailDir = tailDir.sqrMagnitude > 1e-6f ? tailDir.normalized : headNorm;
            Vector2 tailBack = -tailDir;
            Vector2 tailLeft = new Vector2(-tailDir.y, tailDir.x);

            int tailCenterIdx = verts.Count;
            verts.Add(new Vector3(tail.x, tail.y, 0f));
            uvs.Add(new Vector2(0f, 0f));
            cols.Add(tailCol);

            const int capSegs = 6;
            for (int s = 0; s <= capSegs; s++)
            {
                float ang = -HalfPi + Mathf.PI * (s / (float)capSegs);
                Vector2 radial = tailBack * Mathf.Cos(ang) + tailLeft * Mathf.Sin(ang);
                Vector2 vp = tail + radial * halfW;
                int vIdx = verts.Count;
                verts.Add(new Vector3(vp.x, vp.y, 0f));
                uvs.Add(new Vector2(0f, 1f));
                cols.Add(tailCol);
                if (s > 0)
                {
                    tris.Add(tailCenterIdx);
                    tris.Add(vIdx - 1);
                    tris.Add(vIdx);
                }
            }

            if (!includeHead) return;

            // Exact aerodynamic arrowhead matching src/utils/snakeGeometry.ts:buildArrowHeadAtPoint()
            // tip +0.20*size, wings at (-0.85*size, ±0.65*size), quadratic inner-back curve through -0.65*size
            Color32 headCol = useGrad ? SampleGradient(gradientStops, 1f, solidColor.a) : solidColor;
            float hs = headSize * headScale;
            Vector2 tipPt = tip + headNorm * (hs * 0.20f) + offset;
            Vector2 baseCenter = tip - headNorm * (hs * 0.85f) + offset;
            Vector2 leftWing = baseCenter + headPerp * (hs * 0.65f);
            Vector2 rightWing = baseCenter - headPerp * (hs * 0.65f);
            Vector2 innerCtrl = tip - headNorm * (hs * 0.65f) + offset;

            int iCenter = verts.Count;
            Vector2 headCentroid = tip - headNorm * (hs * 0.30f) + offset;
            verts.Add(new Vector3(headCentroid.x, headCentroid.y, 0f));
            uvs.Add(new Vector2(accumX, 0f));
            cols.Add(headCol);

            int iTip = verts.Count;
            verts.Add(new Vector3(tipPt.x, tipPt.y, 0f));
            uvs.Add(new Vector2(accumX, 0.82f));
            cols.Add(headCol);

            int iLeft = verts.Count;
            verts.Add(new Vector3(leftWing.x, leftWing.y, 0f));
            uvs.Add(new Vector2(accumX, 0.82f));
            cols.Add(headCol);

            tris.Add(iCenter); tris.Add(iTip); tris.Add(iLeft);

            // Smooth 4-segment quadratic inner back curve from leftWing -> innerCtrl -> rightWing
            int prevBack = iLeft;
            const int notchSegs = 4;
            for (int k = 1; k <= notchSegs; k++)
            {
                float t = k / (float)notchSegs;
                float omt = 1f - t;
                Vector2 bp = (omt * omt) * leftWing + (2f * omt * t) * innerCtrl + (t * t) * rightWing;
                int vi = verts.Count;
                verts.Add(new Vector3(bp.x, bp.y, 0f));
                uvs.Add(new Vector2(accumX, 0.52f));
                cols.Add(headCol);
                tris.Add(iCenter); tris.Add(prevBack); tris.Add(vi);
                prevBack = vi;
            }

            tris.Add(iCenter); tris.Add(prevBack); tris.Add(iTip);
        }

        public static void BuildDashedLineMesh(
            Mesh mesh,
            SnakeGeometryScratch scratch,
            Vector2 start,
            Vector2 end,
            float halfWidth,
            Color32 color,
            bool drawEndMarker = false)
        {
            scratch.ClearMeshBuffers();
            Vector2 d = end - start;
            float len = d.magnitude;
            if (len < 1f)
            {
                mesh.Clear();
                return;
            }
            Vector2 dir = d / len;
            Vector2 perp = new Vector2(-dir.y, dir.x) * halfWidth;

            Vector2 p0L = start + perp;
            Vector2 p0R = start - perp;
            Vector2 p1L = end + perp;
            Vector2 p1R = end - perp;

            scratch.Vertices.Add(p0L);
            scratch.Vertices.Add(p0R);
            scratch.Vertices.Add(p1L);
            scratch.Vertices.Add(p1R);

            scratch.Uvs.Add(new Vector2(0f, -1f));
            scratch.Uvs.Add(new Vector2(0f, 1f));
            scratch.Uvs.Add(new Vector2(len, -1f));
            scratch.Uvs.Add(new Vector2(len, 1f));

            scratch.Colors.Add(color);
            scratch.Colors.Add(color);
            scratch.Colors.Add(color);
            scratch.Colors.Add(color);

            scratch.Triangles.Add(0);
            scratch.Triangles.Add(1);
            scratch.Triangles.Add(2);
            scratch.Triangles.Add(1);
            scratch.Triangles.Add(3);
            scratch.Triangles.Add(2);

            if (drawEndMarker)
            {
                // Solid red impact cross/diamond dot at blocker cell (uv.x=0 so dash duty=1)
                int cIdx = scratch.Vertices.Count;
                float r = halfWidth * 3.4f;
                scratch.Vertices.Add(end);
                scratch.Uvs.Add(new Vector2(0.01f, 0f));
                scratch.Colors.Add(new Color32(color.r, color.g, color.b, 220));
                const int segs = 10;
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    int vi = scratch.Vertices.Count;
                    scratch.Vertices.Add(end + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
                    scratch.Uvs.Add(new Vector2(0.01f, 0.8f));
                    scratch.Colors.Add(new Color32(color.r, color.g, color.b, 220));
                    if (s > 0)
                    {
                        scratch.Triangles.Add(cIdx);
                        scratch.Triangles.Add(vi - 1);
                        scratch.Triangles.Add(vi);
                    }
                }
            }

            mesh.Clear(false);
            mesh.SetVertices(scratch.Vertices);
            mesh.SetUVs(0, scratch.Uvs);
            mesh.SetColors(scratch.Colors);
            mesh.SetTriangles(scratch.Triangles, 0, true);
        }

        public static float DistanceToPolylineSq(Vector2 pt, List<Vector2> pts)
        {
            float bestSq = float.MaxValue;
            if (pts == null || pts.Count == 0) return bestSq;
            if (pts.Count == 1) return (pt - pts[0]).sqrMagnitude;

            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector2.Dot(pt - a, ab) / lenSq) : 0f;
                Vector2 proj = a + ab * t;
                float dSq = (pt - proj).sqrMagnitude;
                if (dSq < bestSq) bestSq = dSq;
            }
            return bestSq;
        }
    }
}
