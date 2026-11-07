// 程序化小物件的网格拼装器：管子、锥、圆柱、椭球、叶片、小蘑菇、雪团。
// 每个顶点把所属小物件的枢轴写进 UV2，毛毡着色器据此让装饰随季节长出 / 缩回。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public class MeshCombiner
    {
        readonly List<Vector3> pos = new List<Vector3>();
        readonly List<Vector3> nrm = new List<Vector3>();
        readonly List<Color> col = new List<Color>();
        readonly List<Vector3> piv = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();
        public int VertexCount => pos.Count;

        /// <summary>从第 start 个顶点起，按（位置, 法线, 原颜色）重新上色（做渐变、果霜、背光面暗一点）。</summary>
        public void Recolor(int start, System.Func<Vector3, Vector3, Color, Color> f)
        {
            for (int i = start; i < pos.Count; i++) col[i] = f(pos[i], nrm[i], col[i]);
        }

        int V(Vector3 p, Vector3 n, Color c, Vector3 pivot, Vector2 t = default)
        {
            pos.Add(p); nrm.Add(n); col.Add(c); piv.Add(pivot); uv.Add(t);
            return pos.Count - 1;
        }
        void T(int a, int b, int c) { tri.Add(a); tri.Add(b); tri.Add(c); }

        static void Basis(Vector3 dir, out Vector3 x, out Vector3 z)
        {
            dir.Normalize();
            x = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
            z = Vector3.Cross(x, dir).normalized;
        }

        /// <summary>沿折线的管子（半径从 r0 渐变到 r1，末端收尖）。</summary>
        public void Tube(IList<Vector3> pts, float r0, float r1, int sides, Color? c = null, Vector3? pivot = null)
        {
            var cc = c ?? Color.white; var pv = pivot ?? pts[0];
            int start = pos.Count;
            for (int i = 0; i < pts.Count; i++)
            {
                var d = (i < pts.Count - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                Basis(d, out var x, out var z);
                float r = Mathf.Lerp(r0, r1, i / (float)(pts.Count - 1));
                for (int k = 0; k <= sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2;
                    var n = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                    V(pts[i] + n * r, n, cc, pv, new Vector2(k / (float)sides, i / (float)(pts.Count - 1)));
                }
            }
            int rw = sides + 1;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = start + i * rw + k, a1 = a0 + 1, b0 = a0 + rw, b1 = b0 + 1;
                    T(a0, a1, b0); T(a1, b1, b0);
                }
            // 两端用小半球收口：以前管子两头是空的，近看能从端口看进管子里（漏面）
            int pc = pts.Count;
            if (pc >= 2)
            {
                var d1 = (pts[pc - 1] - pts[pc - 2]).normalized;
                Dome(start + (pc - 1) * rw, pts[pc - 1], d1, r1, sides, cc, pv, true);
                var d0 = (pts[1] - pts[0]).normalized;
                Dome(start, pts[0], -d0, r0, sides, cc, pv, false);
            }
        }

        /// <summary>接在管子端环 ring0 外面的半球帽（3 圈 + 极点），forward=true 表示沿管子方向延伸（末端），否则往回（起点）。</summary>
        void Dome(int ring0, Vector3 center, Vector3 outDir, float r, int sides, Color c, Vector3 pv, bool forward)
        {
            if (r < 1e-5f) return;
            int rw = sides + 1, prev = ring0;
            var baseOff = new Vector3[rw];
            for (int k = 0; k < rw; k++) baseOff[k] = pos[ring0 + k] - center;
            for (int j = 1; j <= 3; j++)
            {
                float th = Mathf.PI * 0.5f * j / 3f, cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                int cur = pos.Count;
                for (int k = 0; k < rw; k++)
                {
                    var radial = baseOff[k].sqrMagnitude > 1e-12f ? baseOff[k].normalized : Vector3.zero;
                    V(center + baseOff[k] * cs + outDir * (r * sn), (radial * cs + outDir * sn).normalized, c, pv, new Vector2(k / (float)sides, forward ? 1 : 0));
                }
                for (int k = 0; k < sides; k++)
                {
                    int a0 = prev + k, a1 = a0 + 1, b0 = cur + k, b1 = b0 + 1;
                    if (forward) { T(a0, a1, b0); T(a1, b1, b0); }
                    else { T(b0, b1, a0); T(b1, a1, a0); }
                }
                prev = cur;
            }
        }

        public void Cone(Vector3 basePos, Vector3 dir, float r, float h, int sides, Vector3 pivot, Color? c = null)
        {
            var cc = c ?? Color.white;
            Basis(dir, out var x, out var z);
            var tip = basePos + dir.normalized * h;
            int start = pos.Count;
            for (int k = 0; k <= sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2;
                var rd = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                var n = (rd * h + dir.normalized * r).normalized;
                V(basePos + rd * r, n, cc, pivot);
                V(tip, n, cc, pivot);
            }
            for (int k = 0; k < sides; k++) { int a0 = start + k * 2; T(a0, a0 + 2, a0 + 1); }
            // 底面封口（以前锥底是空的，从下面能看进去）
            int cb = V(basePos, -dir.normalized, cc, pivot), rs = pos.Count;
            for (int k = 0; k <= sides; k++) V(pos[start + k * 2], -dir.normalized, cc, pivot);
            for (int k = 0; k < sides; k++) T(rs + k + 1, rs + k, cb);
        }

        public void Cylinder(Vector3 a, Vector3 b, float r, Color c, Vector3 pivot, int sides = 5)
        {
            Tube(new[] { a, b }, r, r, sides, c, pivot);
        }

        /// <summary>椭球（半轴 radii，旋转 rot）。</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, Quaternion rot, Color c, Vector3? pivot = null, int seg = 8, int rings = 6)
        {
            var pv = pivot ?? center;
            int start = pos.Count;
            for (int i = 0; i <= rings; i++)
            {
                float v = i / (float)rings, phi = v * Mathf.PI;
                for (int k = 0; k <= seg; k++)
                {
                    float u = k / (float)seg, th = u * Mathf.PI * 2;
                    var unit = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    var p = Vector3.Scale(unit, radii);
                    var n = new Vector3(unit.x / Mathf.Max(radii.x, 1e-5f), unit.y / Mathf.Max(radii.y, 1e-5f), unit.z / Mathf.Max(radii.z, 1e-5f)).normalized;
                    V(center + rot * p, rot * n, c, pv, new Vector2(u, v));
                }
            }
            int rw = seg + 1;
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a0 = start + i * rw + k, a1 = a0 + 1, b0 = a0 + rw, b1 = b0 + 1;
                    T(a0, a1, b0); T(a1, b1, b0);
                }
        }

        /// <summary>一片毛毡叶（落叶 / 小叶子）：卵形、有叶尖、中脉压一道浅沟、两边略往上卷；平躺时 dirUp = 上。</summary>
        public void LeafShape(Vector3 p, Quaternion rot, float len, float width, float thick, Color c, Vector3 pivot, int seg = 10, int rings = 6)
        {
            int start = pos.Count;
            Ellipsoid(Vector3.zero, Vector3.one, Quaternion.identity, c, pivot, seg, rings);
            for (int i = start; i < pos.Count; i++)
            {
                var q = pos[i];                      // 单位球：z 叶长、x 叶宽、y 厚
                float u = (q.z + 1) * 0.5f;          // 0 叶柄 → 1 叶尖
                float w = width * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Min(1, u * 1.05f))), 0.75f) * (1 - 0.25f * u);
                float t = thick * (0.5f + 0.5f * Mathf.Sin(Mathf.PI * u));
                float vein = q.y > 0 ? thick * 0.5f * Mathf.Exp(-(q.x / 0.18f) * (q.x / 0.18f)) : 0;
                var lp = new Vector3(q.x * w, q.y * t - vein + 0.28f * width * q.x * q.x, (u - 0.45f) * len);
                pos[i] = p + rot * lp;
                nrm[i] = (rot * new Vector3(q.x / Mathf.Max(w, 1e-4f) * 0.4f, q.y / Mathf.Max(t, 1e-4f), 0)).normalized;
            }
        }

        /// <summary>平躺的落叶（随机朝向、略翘）。</summary>
        public void Leaf(Vector3 p, float yawDeg, float size, Color c, float rnd)
        {
            var rot = Quaternion.Euler(-6 + rnd * 12, yawDeg, -8 + rnd * 16);
            LeafShape(p + Vector3.up * size * 0.06f, rot, size * 1.2f, size * 0.42f, size * 0.07f, c, p, 10, 6);
        }

        /// <summary>小蘑菇：微微收腰的菌柄 + 圆顶菌盖（红盖带白点）+ 盖下一圈奶白菌褶。</summary>
        public void Mushroom(Vector3 p, float size, Color cap)
        {
            var cream = SeasonDirector.Hex("#f3ead6");
            Tube(new[] { p - Vector3.up * size * 0.1f, p + Vector3.up * size * 0.5f + Vector3.right * size * 0.05f, p + Vector3.up * size * 1.05f }, size * 0.3f, size * 0.24f, 10, cream, p);
            var top = p + Vector3.up * size * 1.05f;
            Ellipsoid(top + Vector3.up * size * 0.05f, new Vector3(size * 0.82f, size * 0.5f, size * 0.82f), Quaternion.identity, cap, p, 14, 8);
            Ellipsoid(top - Vector3.up * size * 0.02f, new Vector3(size * 0.74f, size * 0.12f, size * 0.74f), Quaternion.identity, cream * 0.95f, p, 14, 4);
            if (cap.r > cap.g * 1.6f)                                   // 红蘑菇：白点
                for (int k = 0; k < 5; k++)
                {
                    float a = k * 2.4f + p.x * 31, el = 0.5f + 0.35f * Mathf.Sin(k * 1.7f + p.z * 17);
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(a) * Mathf.Cos(el));
                    var dp = top + Vector3.up * size * 0.05f + Vector3.Scale(d, new Vector3(size * 0.82f, size * 0.5f, size * 0.82f));
                    Ellipsoid(dp, new Vector3(size * 0.13f, size * 0.05f, size * 0.13f), Quaternion.FromToRotation(Vector3.up, d), new Color(1, 0.98f, 0.94f), p, 6, 3);
                }
        }

        /// <summary>把一个平面轮廓（局部 XY，逆时针）挤出厚度 thick（沿局部 Z），侧面法线向外。用于木牌这类有形状的薄板。</summary>
        public void Extrude(IList<Vector2> outline, float thick, Vector3 center, Quaternion rot, Color c)
        {
            int n = outline.Count;
            foreach (float side in new[] { -1f, 1f })
            {
                int st = pos.Count; var nn = rot * new Vector3(0, 0, side);
                foreach (var q in outline) V(center + rot * new Vector3(q.x, q.y, side * thick * 0.5f), nn, c, center);
                int ci = V(center + rot * new Vector3(0, 0, side * thick * 0.5f), nn, c, center);
                for (int i = 0; i < n; i++) T(ci, st + i, st + (i + 1) % n);
            }
            for (int i = 0; i < n; i++)
            {
                var a = outline[i]; var b2 = outline[(i + 1) % n];
                var e = (b2 - a).normalized; var nl = rot * new Vector3(e.y, -e.x, 0);
                int st = pos.Count;
                V(center + rot * new Vector3(a.x, a.y, -thick * 0.5f), nl, c, center); V(center + rot * new Vector3(b2.x, b2.y, -thick * 0.5f), nl, c, center);
                V(center + rot * new Vector3(a.x, a.y, thick * 0.5f), nl, c, center); V(center + rot * new Vector3(b2.x, b2.y, thick * 0.5f), nl, c, center);
                T(st, st + 1, st + 2); T(st + 1, st + 3, st + 2);
            }
        }

        /// <summary>极坐标网格（k 绕圈 0..N，j 从中心 0 到外圈 M）；f 给出每个点的位置和颜色。法线按朝上绕序算。</summary>
        public void Bowl(int N, int M, System.Func<int, int, (Vector3 p, Color c)> f)
        {
            int start = pos.Count;
            var P = new Vector3[N + 1, M + 1];
            for (int k = 0; k <= N; k++) for (int j = 0; j <= M; j++) { var (p, c) = f(k % N, j); P[k, j] = p; V(p, Vector3.up, c, p); }
            for (int k = 0; k <= N; k++)
                for (int j = 0; j <= M; j++)
                {
                    var dk = P[(k + 1) % (N + 1) == 0 ? 1 : k + 1, j] - P[k == 0 ? N - 1 : k - 1, j];
                    var dj = j == 0 ? Vector3.zero : P[k, Mathf.Min(M, j + 1)] - P[k, j - 1];
                    var n = j == 0 ? Vector3.up : Vector3.Cross(dk, dj).normalized;
                    if (n.y < 0) n = -n;
                    nrm[start + k * (M + 1) + j] = n;
                }
            for (int k = 0; k < N; k++)
                for (int j = 0; j < M; j++)
                {
                    int a0 = start + k * (M + 1) + j, a1 = a0 + 1, b0 = a0 + M + 1, b1 = b0 + 1;
                    T(a0, b0, a1); T(a1, b0, b1);
                }
        }

        /// <summary>环向闭合的曲面网格（k 绕圈 0..N 闭合，j 沿长度 0..M）；f 给出每个点的位置和颜色，法线由相邻点差分求出（k 增大方向 × j 增大方向）。</summary>
        public void Surface(int N, int M, System.Func<int, int, (Vector3 p, Color c)> f, Vector3 pivot)
        {
            int start = pos.Count;
            var P = new Vector3[N, M + 1];
            for (int k = 0; k < N; k++) for (int j = 0; j <= M; j++) P[k, j] = f(k, j).p;
            for (int k = 0; k <= N; k++)
                for (int j = 0; j <= M; j++)
                {
                    int kk = k % N;
                    var dk = P[(kk + 1) % N, j] - P[(kk + N - 1) % N, j];
                    var dj = P[kk, Mathf.Min(M, j + 1)] - P[kk, Mathf.Max(0, j - 1)];
                    V(P[kk, j], Vector3.Cross(dk, dj).normalized, f(kk, j).c, pivot);
                }
            for (int k = 0; k < N; k++)
                for (int j = 0; j < M; j++)
                {
                    int a0 = start + k * (M + 1) + j, a1 = a0 + 1, b0 = a0 + M + 1, b1 = b0 + 1;
                    T(a0, a1, b0); T(a1, b1, b0);
                }
        }

        /// <summary>接触阴影：贴地的方块（UV -1~1，顶点 alpha = 暗度），配 Siji/ContactShadow 材质；rx / rz 是两个方向的半径，dir 是 rx 的方向。</summary>
        public void ShadowBlob(Vector3 c, float rx, float rz, float strength, Vector3? dir = null)
        {
            var x = (dir ?? Vector3.right); x.y = 0; x = x.sqrMagnitude > 1e-8f ? x.normalized : Vector3.right;
            var z = Vector3.Cross(x, Vector3.up);
            var col = new Color(1, 1, 1, Mathf.Clamp01(strength * 1.5f));
            rx *= 1.3f; rz *= 1.3f;
            c += Vector3.up * 0.0018f;   // 抬起一点，盖过地面细小起伏（乘法混合，浮一点看不出来）
            int s0 = pos.Count;
            V(c - x * rx - z * rz, Vector3.up, col, c, new Vector2(-1, -1));
            V(c + x * rx - z * rz, Vector3.up, col, c, new Vector2(1, -1));
            V(c + x * rx + z * rz, Vector3.up, col, c, new Vector2(1, 1));
            V(c - x * rx + z * rz, Vector3.up, col, c, new Vector2(-1, 1));
            T(s0, s0 + 2, s0 + 1); T(s0, s0 + 3, s0 + 2);
        }

        /// <summary>一片草叶：从 basePos 往 up 方向长 len，叶尖往 bendDir 弯；截面是扁菱形（宽 width、厚约 1/3），叶根略窄、中段最宽、收成尖。</summary>
        public void Blade(Vector3 basePos, Vector3 up, Vector3 bendDir, float len, float width, Color c, Vector3 pivot, int segs = 4)
        {
            up.Normalize(); bendDir = (bendDir - up * Vector3.Dot(bendDir, up)).normalized;
            var side = Vector3.Cross(up, bendDir).normalized;
            int start = pos.Count;
            Vector3 P(float t) => basePos + up * len * t * (1 - 0.18f * t) + bendDir * len * 0.42f * t * t;
            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)segs;
                var p = P(t);
                var tan = (P(t + 0.02f) - p).normalized;
                var nn = Vector3.Cross(side, tan).normalized;          // 叶面法线（朝弯曲的外侧）
                float w = width * (0.55f + 0.45f * Mathf.Sin(Mathf.PI * Mathf.Min(1, t * 1.6f + 0.1f))) * (1 - 0.55f * t);
                float th = w * 0.32f;
                V(p + side * w, side, c, pivot); V(p + nn * th, nn, c, pivot); V(p - side * w, -side, c, pivot); V(p - nn * th, -nn, c, pivot);
            }
            int tip = V(P(1), (P(1) - P(0.95f)).normalized, c, pivot);
            for (int i = 0; i < segs - 1; i++)
                for (int k = 0; k < 4; k++)
                {
                    int a0 = start + i * 4 + k, a1 = start + i * 4 + (k + 1) % 4, b0 = a0 + 4, b1 = a1 + 4;
                    T(a0, b0, a1); T(a1, b0, b1);
                }
            int last = start + (segs - 1) * 4;
            for (int k = 0; k < 4; k++) T(last + k, tip, last + (k + 1) % 4);
        }

        /// <summary>一团手戳的羊毛（灌木、苔团）：椭球表面用低频起伏打出几个鼓包，底部压平坐在地上。</summary>
        public void Lump(Vector3 basePos, Vector3 radii, float seed, Color c, Vector3? pivot = null, int seg = 14, int rings = 10)
        {
            int start = pos.Count;
            Ellipsoid(basePos + Vector3.up * radii.y * 0.7f, radii, Quaternion.Euler(0, seed * 57.3f, 0), c, pivot ?? basePos, seg, rings);
            var cen = basePos + Vector3.up * radii.y * 0.7f;
            for (int i = start; i < pos.Count; i++)
            {
                var d = pos[i] - cen; var n = d.normalized;
                float k = 1 + 0.13f * Mathf.Sin(n.x * 4.1f + seed) * Mathf.Sin(n.z * 3.7f + seed * 1.3f) + 0.07f * Mathf.Sin(n.y * 6.3f + n.x * 2.9f + seed * 2.1f);
                var p = cen + d * k;
                if (p.y < basePos.y) p.y = basePos.y + (p.y - basePos.y) * 0.25f;   // 底部压平
                pos[i] = p;
            }
            // 起伏改了形状：法线按邻近面重算（这一段的三角形）
            var acc = new Vector3[pos.Count - start];
            for (int t = 0; t < tri.Count; t += 3)
            {
                int a = tri[t], b = tri[t + 1], cc = tri[t + 2];
                if (a < start) continue;
                var fn = Vector3.Cross(pos[b] - pos[a], pos[cc] - pos[a]);
                acc[a - start] += fn; acc[b - start] += fn; acc[cc - start] += fn;
            }
            for (int i = start; i < pos.Count; i++) { var n = acc[i - start].normalized; if (Vector3.Dot(n, pos[i] - cen) < 0) n = -n; nrm[i] = n; }
        }

        /// <summary>压扁的团子（雪团、卵石）。</summary>
        public void Blob(Vector3 p, float r, float flatten, Color c)
        {
            Ellipsoid(p + Vector3.up * r * flatten * 0.35f, new Vector3(r, r * flatten, r * (0.85f + 0.3f * Mathf.Repeat(p.x * 97, 1))), Quaternion.Euler(0, p.z * 997 % 360, 0), c, p);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = pos.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            // 自动校正绕序：三角形朝向要和顶点法线一致（Unity 顺时针为正面，面法线 = cross(b-a, c-a)）
            for (int i = 0; i < tri.Count; i += 3)
            {
                Vector3 a = pos[tri[i]], b = pos[tri[i + 1]], c = pos[tri[i + 2]];
                var fn = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(fn, nrm[tri[i]] + nrm[tri[i + 1]] + nrm[tri[i + 2]]) < 0) { int t = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = t; }
            }
            m.SetVertices(pos); m.SetNormals(nrm); m.SetColors(col); m.SetUVs(0, uv); m.SetUVs(1, piv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        public GameObject Build(string name, Transform parent, Material mat, Material overlay, bool shadows = true)
        {
            var go = Build(name, parent, mat, shadows);
            if (go && overlay) go.GetComponent<MeshRenderer>().sharedMaterials = new[] { mat, overlay };
            return go;
        }

        public GameObject Build(string name, Transform parent, Material mat, bool shadows = true)
        {
            if (pos.Count == 0) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
