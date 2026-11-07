// 界面用的形体：鼓鼓的圆角毛毡垫（按钮）、五角星（毛毡星星）、圆角木板。都在本地 XY 平面、正面朝 -Z。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public static class UIShapes
    {
        /// <summary>圆角矩形轮廓（局部 XY，逆时针）。</summary>
        public static List<Vector2> RoundRect(float w, float h, float r, int seg = 6)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f);
            var o = new List<Vector2>();
            void Arc(float cx, float cy, float a0)
            {
                for (int k = 0; k <= seg; k++) { float a = (a0 + 90f * k / seg) * Mathf.Deg2Rad; o.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r)); }
            }
            Arc(w / 2 - r, -h / 2 + r, -90); Arc(w / 2 - r, h / 2 - r, 0); Arc(-w / 2 + r, h / 2 - r, 90); Arc(-w / 2 + r, -h / 2 + r, 180);
            return o;
        }

        public static List<Vector2> Star(float rOut, float rIn, int points = 5)
        {
            var o = new List<Vector2>();
            for (int k = 0; k < points * 2; k++)
            {
                float a = (90 + 180f * k / points) * Mathf.Deg2Rad, r = k % 2 == 0 ? rOut : rIn;
                o.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            o.Reverse();
            return o;
        }

        /// <summary>Pillow 的圆角参数 → 超椭圆指数。</summary>
        public static float CornerEx(float corner) => Mathf.Lerp(2.2f, 8f, 1 - corner);

        /// <summary>超椭圆轮廓（和 Pillow 同一种圆角，逆时针）。</summary>
        public static List<Vector2> SuperEllipse(float w, float h, float ex, int n = 96)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float se = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(ca), ex) + Mathf.Pow(Mathf.Abs(sa), ex), 1f / ex);
                o.Add(new Vector2(ca * se * w * 0.5f, sa * se * h * 0.5f));
            }
            return o;
        }

        /// <summary>Pillow 正面在点 p 处的鼓起高度（负数 = 朝 -Z）。</summary>
        public static float PillowZ(Vector2 p, float w, float h, float thick, float ex)
        {
            float fv = Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x / (w * 0.5f)), ex) + Mathf.Pow(Mathf.Abs(p.y / (h * 0.5f)), ex), 1f / ex);
            return -thick * Mathf.Pow(Mathf.Max(0, 1 - fv * fv), 0.45f);
        }

        /// <summary>胖乎乎的圆角星（羊毛戳出来的那种）。</summary>
        public static List<Vector2> ChubbyStar(float rOut, float rIn, int points = 5, int n = 120)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 0.5f + i / (float)n * Mathf.PI * 2;
                float f = Mathf.Pow((Mathf.Cos(points * (a - Mathf.PI * 0.5f)) + 1) * 0.5f, 1.7f);
                float r = Mathf.Lerp(rIn, rOut, f);
                o.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return o;
        }

        /// <summary>任意星形轮廓（相对原点可见）做成的鼓包：正面朝 -Z 鼓起，背面平。</summary>
        public static Mesh Puff(List<Vector2> outline, float thick, float power = 0.55f, int rings = 10)
        {
            int nu = outline.Count;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int side = 0; side < 2; side++)
            {
                int start = v.Count;
                for (int j = 0; j <= rings; j++)
                {
                    float fv = j / (float)rings;
                    float z = side == 0 ? -thick * Mathf.Pow(Mathf.Max(0, 1 - fv * fv), power) : 0;
                    for (int i = 0; i <= nu; i++)
                    {
                        var p = outline[i % nu] * Mathf.Max(fv, 0.001f);
                        v.Add(new Vector3(p.x, p.y, z)); uv.Add(p);
                    }
                }
                for (int j = 0; j < rings; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a0 = start + j * (nu + 1) + i, a1 = a0 + 1, b0 = a0 + nu + 1, b1 = b0 + 1;
                        if (side == 1) { t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1); }   // 背面朝 +Z
                        else { t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0); }            // 正面朝 -Z（朝玩家）
                    }
            }
            var m = new Mesh { name = "Puff" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            var col = new Color[v.Count]; for (int i = 0; i < col.Length; i++) col[i] = Color.white; m.colors = col;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>鼓鼓的毛毡垫：圆角矩形的底，正面鼓起（像小枕头），背面平。</summary>
        public static Mesh Pillow(float w, float h, float thick, float corner = 0.35f) => PillowEx(w, h, thick, CornerEx(corner));

        public static Mesh PillowEx(float w, float h, float thick, float ex)
        {
            int nu = Mathf.Clamp(Mathf.RoundToInt(28 * Mathf.Max(1, Mathf.Max(w, h) / 0.12f)), 28, 72), nv = 14;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            // 超椭圆参数化：正面网格（u 绕一圈，v 从中心到边）
            for (int side = 0; side < 2; side++)
            {
                int start = v.Count;
                for (int j = 0; j <= nv; j++)
                {
                    float fv = j / (float)nv;
                    for (int i = 0; i <= nu; i++)
                    {
                        float a = i / (float)nu * Mathf.PI * 2, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float se = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(ca), ex) + Mathf.Pow(Mathf.Abs(sa), ex), 1f / ex);
                        float x = ca * se * w * 0.5f * fv, y = sa * se * h * 0.5f * fv;
                        float bulge = side == 0 ? -thick * Mathf.Pow(Mathf.Max(0, 1 - fv * fv), 0.45f) : 0;   // 正面朝 -Z 鼓起
                        v.Add(new Vector3(x, y, bulge)); uv.Add(new Vector2(x / w + 0.5f, y / h + 0.5f)); n.Add(Vector3.zero);
                    }
                }
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a0 = start + j * (nu + 1) + i, a1 = a0 + 1, b0 = a0 + nu + 1, b1 = b0 + 1;
                        if (side == 1) { t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1); }   // 背面朝 +Z
                        else { t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0); }            // 正面朝 -Z（朝玩家）
                    }
            }
            var m = new Mesh { name = "Pillow" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            var col = new Color[v.Count]; for (int i = 0; i < col.Length; i++) col[i] = Color.white; m.colors = col;
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>挤出的板子（木牌、星星）：轮廓在 XY，厚度沿 Z（正面在 -Z）。</summary>
        public static Mesh Slab(List<Vector2> outline, float thick, Color c)
        {
            var mc = new MeshCombiner();
            mc.Extrude(outline, thick, Vector3.zero, Quaternion.identity, c);
            return mc.ToMesh("Slab");
        }
    }
}
