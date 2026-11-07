// 章节主题布景：主浮岛外围飘着三座主题小浮岛（不往主岛上加东西，免得和小路 / 机关 / 布景穿模），一眼看出这是哪一章——
//   第 1 章 小溪边：小水塘 + 蒲草 + 鹅卵石
//   第 2 章 山坡与风车：起伏的小山丘 + 一座小风车
//   第 3 章 河谷与候鸟：芦苇丛 + 鸟窝；另有三只毛毡大雁在房间上空慢慢绕圈飞
//   第 4 章 雪山：毛毡松树 + 覆雪的小雪峰
// 都挂在关卡根节点下（小岛模式跟着缩放），程序化毛毡网格，材质用 FeltWhite + 顶点色。
using UnityEngine;

namespace Siji
{
    public class ChapterDecor : MonoBehaviour
    {
        Transform[] islets = new Transform[3]; float[] phase = new float[3];
        // 每座小岛春夏秋冬四个版本（跟着浮岛的季节换：旧的压扁收起、新的长出来，按离刺猬的远近依次换，像季节波纹扫过）
        readonly Transform[,] bodies = new Transform[3, 4]; int shownSeason = -1; readonly float[] swapT = new float[3]; readonly int[] cur = { -1, -1, -1 };
        Transform flock; float flockA; Transform[] wings = new Transform[0];

        static Color C(string h) => SeasonDirector.Hex(h);

        public static ChapterDecor Build(LevelView lv, int chapter)
        {
            var root = new GameObject("ChapterDecor").transform; root.SetParent(lv.transform, false);
            var cd = root.gameObject.AddComponent<ChapterDecor>();
            var path = lv.Path; var lay = lv.Sim.Lay;
            float R = path.R + 0.42f, y0 = path.Y0;
            // 三座小岛均匀摆在主岛外围，避开小路起点和终点的方向（那边是玩家开场看的方向）
            float th0 = path.Theta((float)lay.L * 0.5f) + Mathf.PI;   // 主岛缺口那一侧的对面……
            // 小路上所有断口 / 崖口（吊桥、树桥、大雁谷、蒲公英崖、秋千、跳崖、冰瀑……）的位置：小浮岛离它们越远越好
            var gaps = new System.Collections.Generic.List<double>();
            foreach (var g in lay.Gates)
                if (IslandBuilder.IsGap(g.Type) || g.Type == Siji.Logic.GateType.Drop || g.Type == Siji.Logic.GateType.Icefall || g.Type == Siji.Logic.GateType.Vine || g.Type == Siji.Logic.GateType.Mush || g.Type == Siji.Logic.GateType.Flower)
                    gaps.Add((g.S0 + g.S1) / 2);
            var chosen = new System.Collections.Generic.List<double>();
            for (int i = 0; i < 3; i++)
            {
                double bestS = lay.L * (0.18 + 0.32 * i), bestScore = double.MinValue;
                for (int k = 0; k <= 60; k++)
                {
                    double s = lay.L * (0.08 + 0.84 * k / 60.0), score = 9;
                    foreach (var gs in gaps) score = System.Math.Min(score, System.Math.Abs(s - gs));
                    foreach (var cs in chosen) score = System.Math.Min(score, System.Math.Abs(s - cs) * 0.6);   // 三座岛也别挤在一起
                    if (score > bestScore) { bestScore = score; bestS = s; }
                }
                chosen.Add(bestS);
                float th = path.Theta(bestS);
                var c = new Vector3(Mathf.Sin(th) * R, y0 - 0.03f + 0.05f * Mathf.Sin(i * 2.1f), Mathf.Cos(th) * R);
                var t = new GameObject("Islet" + i).transform; t.SetParent(root, false); t.localPosition = c;
                t.localRotation = Quaternion.Euler(0, th * Mathf.Rad2Deg + i * 40, 0);
                for (int se = 0; se < 4; se++) { cd.bodies[i, se] = Islet(t, chapter, i, se); cd.bodies[i, se].gameObject.SetActive(false); }
                cd.islets[i] = t; cd.phase[i] = i * 2.3f;
            }
            if (chapter == 3)
            {
                cd.flock = Flock(root, y0);
                var ws = new System.Collections.Generic.List<Transform>();
                foreach (var w in cd.flock.GetComponentsInChildren<Transform>()) if (w.name.Contains("Wing")) ws.Add(w);
                cd.wings = ws.ToArray();   // 建好时记下翅膀（不在每帧找，免得分配）
            }
            return cd;
        }

        /// <summary>一座小浮岛：圆鼓鼓的草顶 + 下面一团团毛毡土 + 章节主题的小景。</summary>
        static readonly string[] GrassHex = { "#9fd36a", "#6faa48", "#c9a24a", "#f4f6f8" };   // 春 夏 秋 冬
        static Color Bloom(System.Random r, int se) => se == 0 ? C(r.NextDouble() < 0.55 ? "#f7a8c4" : "#ffffff") : se == 1 ? C(r.NextDouble() < 0.5 ? "#ffd45c" : "#ffffff") : se == 2 ? C(r.NextDouble() < 0.5 ? "#e8742c" : "#c9442a") : C("#ffffff");

        /// <summary>一座小浮岛的某个季节版本（se：0 春 1 夏 2 秋 3 冬）。</summary>
        static Transform Islet(Transform t, int ch, int i, int se)
        {
            var mc = new MeshCombiner(); var rnd = new System.Random(ch * 17 + i * 5);
            float r = 0.11f + 0.02f * (i % 2);
            bool winter = se == 3, autumn = se == 2;
            Color grass = C(ch == 4 && se == 0 ? "#cfe3c0" : GrassHex[se]), soil = C("#8a5a3a");
            mc.Ellipsoid(new Vector3(0, 0, 0), new Vector3(r, 0.022f, r * 0.9f), Quaternion.identity, grass, Vector3.zero, 24, 10);
            mc.Ellipsoid(new Vector3(0, -0.035f, 0), new Vector3(r * 0.92f, 0.05f, r * 0.82f), Quaternion.identity, soil, Vector3.zero, 20, 10);
            mc.Ellipsoid(new Vector3(0.01f, -0.085f, -0.01f), new Vector3(r * 0.55f, 0.05f, r * 0.5f), Quaternion.identity, C("#6e4630"), Vector3.zero, 16, 8);
            mc.Ellipsoid(new Vector3(-0.01f, -0.125f, 0.005f), new Vector3(r * 0.25f, 0.035f, r * 0.25f), Quaternion.identity, C("#5c3a28"), Vector3.zero, 12, 6);
            float top = 0.018f;
            float Rf(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            var deco = new System.Random(ch * 31 + i * 7 + se);
            for (int k = 0; k < 9; k++)
            {
                float a = (float)deco.NextDouble() * 6.28f, rr = (0.3f + 0.6f * (float)deco.NextDouble()) * r;
                var p0 = new Vector3(Mathf.Cos(a) * rr, top + 0.002f, Mathf.Sin(a) * rr * 0.9f);
                if (winter) mc.Ellipsoid(p0, new Vector3(0.012f, 0.006f, 0.011f), Quaternion.identity, C("#ffffff"), Vector3.zero, 8, 5);              // 雪团
                else if (autumn) mc.Ellipsoid(p0, new Vector3(0.007f, 0.0015f, 0.004f), Quaternion.Euler(0, (float)deco.NextDouble() * 180, 0), Bloom(deco, se), Vector3.zero, 6, 3);   // 落叶
                else mc.Ellipsoid(p0 + Vector3.up * 0.002f, Vector3.one * 0.0045f, Quaternion.identity, Bloom(deco, se), Vector3.zero, 6, 5);   // 小花
            }
            Color reed = C(autumn || winter ? "#a88a52" : "#6f9e45"), reedTop = C(winter ? "#ffffff" : "#6b3e22");
            switch (ch)
            {
                case 1:   // 小溪边：小水塘 + 蒲草 + 鹅卵石
                    mc.Ellipsoid(new Vector3(0.02f, top + 0.001f, 0), new Vector3(r * 0.5f, 0.004f, r * 0.38f), Quaternion.identity, C(winter ? "#d6ecf7" : "#6fb1e6"), Vector3.zero, 18, 6);
                    for (int k = 0; k < 7; k++) { float a = Rf(0, 6.28f); var p = new Vector3(Mathf.Cos(a) * r * 0.62f, top, Mathf.Sin(a) * r * 0.5f); mc.Tube(new[] { p, p + new Vector3(Rf(-0.006f, 0.006f), Rf(0.05f, 0.075f), 0) }, 0.0016f, 0.0011f, 5, reed, Vector3.zero); mc.Ellipsoid(p + Vector3.up * Rf(0.045f, 0.065f), new Vector3(0.0035f, 0.011f, 0.0035f), Quaternion.identity, reedTop, Vector3.zero, 6, 5); }
                    for (int k = 0; k < 6; k++) { float a = Rf(0, 6.28f); mc.Ellipsoid(new Vector3(Mathf.Cos(a) * r * 0.8f, top, Mathf.Sin(a) * r * 0.7f), new Vector3(Rf(0.008f, 0.013f), 0.006f, Rf(0.007f, 0.011f)), Quaternion.Euler(0, Rf(0, 180), 0), C(rnd.NextDouble() < 0.5 ? "#d9d2c5" : "#b9b0a2"), Vector3.zero, 8, 5); }
                    break;
                case 2:   // 山坡与风车：小山丘 + 小风车
                    mc.Ellipsoid(new Vector3(-0.04f, top, 0.02f), new Vector3(0.06f, 0.04f, 0.05f), Quaternion.identity, Color.Lerp(grass, Color.white, 0.12f), Vector3.zero, 16, 8);
                    mc.Ellipsoid(new Vector3(0.04f, top, -0.03f), new Vector3(0.045f, 0.028f, 0.04f), Quaternion.identity, Color.Lerp(grass, Color.black, 0.06f), Vector3.zero, 16, 8);
                    if (i == 1)
                    {
                        var wb = new Vector3(0.035f, top, 0.03f);
                        mc.Tube(new[] { wb, wb + Vector3.up * 0.09f }, 0.014f, 0.009f, 10, C("#efe2c8"), Vector3.zero);
                        mc.Ellipsoid(wb + Vector3.up * 0.095f, new Vector3(0.012f, 0.012f, 0.012f), Quaternion.identity, C("#c9573a"), Vector3.zero, 10, 6);
                        for (int k = 0; k < 4; k++) { var hub = wb + Vector3.up * 0.09f + Vector3.back * 0.012f; var dir = Quaternion.Euler(0, 0, 45 + k * 90) * Vector3.up; mc.Ellipsoid(hub + dir * 0.03f, new Vector3(0.006f, 0.026f, 0.002f), Quaternion.Euler(0, 0, 45 + k * 90), C("#fff7ea"), Vector3.zero, 8, 4); }
                    }
                    else for (int k = 0; k < 5; k++) { float a = Rf(0, 6.28f); mc.Ellipsoid(new Vector3(Mathf.Cos(a) * r * 0.7f, top + 0.004f, Mathf.Sin(a) * r * 0.6f), Vector3.one * 0.005f, Quaternion.identity, C(rnd.NextDouble() < 0.5 ? "#ffd45c" : "#ffffff"), Vector3.zero, 6, 5); }
                    break;
                case 3:   // 河谷与候鸟：芦苇 + 鸟窝
                    for (int k = 0; k < 12; k++) { float a = Rf(0, 6.28f), rr = Rf(0.2f, 0.75f) * r; var p = new Vector3(Mathf.Cos(a) * rr, top, Mathf.Sin(a) * rr); var tip = p + new Vector3(Rf(-0.012f, 0.012f), Rf(0.06f, 0.09f), Rf(-0.008f, 0.008f)); mc.Tube(new[] { p, tip }, 0.0014f, 0.0008f, 4, C(se == 1 ? "#8fae5a" : se == 0 ? "#a6c46e" : "#b9a46a"), Vector3.zero); mc.Ellipsoid(tip, new Vector3(0.004f, 0.012f, 0.004f), Quaternion.identity, C(winter ? "#ffffff" : "#e6dcc0"), Vector3.zero, 6, 4); }
                    if (i == 0) { var n = new Vector3(0.03f, top + 0.006f, -0.02f); for (int k = 0; k < 14; k++) { float a = k / 14f * 6.28f; mc.Ellipsoid(n + new Vector3(Mathf.Cos(a) * 0.018f, 0, Mathf.Sin(a) * 0.018f), new Vector3(0.008f, 0.004f, 0.003f), Quaternion.Euler(Rf(-20, 20), -a * Mathf.Rad2Deg, 0), C("#9a7448"), Vector3.zero, 6, 4); } for (int k = 0; k < 3; k++) mc.Ellipsoid(n + new Vector3((k - 1) * 0.007f, 0.004f, 0), new Vector3(0.0045f, 0.006f, 0.0045f), Quaternion.identity, C("#dfeef3"), Vector3.zero, 8, 6); }
                    break;
                default:  // 雪山：松树 + 雪峰
                    if (i == 2) { mc.Ellipsoid(new Vector3(0, top, 0), new Vector3(0.05f, 0.11f, 0.05f), Quaternion.identity, C("#8b98a8"), Vector3.zero, 14, 10); mc.Ellipsoid(new Vector3(0, top + 0.075f, 0), new Vector3(0.03f, 0.04f, 0.03f), Quaternion.identity, Color.white, Vector3.zero, 12, 8); }
                    int nt = i == 2 ? 3 : 5;
                    for (int k = 0; k < nt; k++)
                    {
                        float a = k / (float)nt * 6.28f + Rf(-0.3f, 0.3f), rr = (i == 2 ? 0.75f : Rf(0.15f, 0.65f)) * r;
                        var b = new Vector3(Mathf.Cos(a) * rr, top, Mathf.Sin(a) * rr); float h = Rf(0.05f, 0.085f);
                        mc.Tube(new[] { b, b + Vector3.up * h * 0.2f }, 0.004f, 0.004f, 6, C("#6b4630"), Vector3.zero);
                        for (int lyr = 0; lyr < 3; lyr++)
                        {
                            float y = h * (0.18f + lyr * 0.26f), w = h * (0.42f - lyr * 0.1f);
                            mc.Cone(b + Vector3.up * y, Vector3.up, w, h * 0.42f, 10, Vector3.zero, C("#3f7a4f"));
                            if (winter) mc.Cone(b + Vector3.up * (y - h * 0.01f), Vector3.up, w * 1.05f, h * 0.09f, 10, Vector3.zero, Color.white);   // 冬天：每层树冠下沿一圈积雪
                            if (winter || (se == 0 && lyr == 2)) mc.Cone(b + Vector3.up * (y + h * 0.27f), Vector3.up, w * 0.5f, h * 0.15f, 10, Vector3.zero, Color.white);   // 枝头积雪（冬天满枝，春天只剩树顶）
                        }
                    }
                    break;
            }
            var body = new GameObject("Body_" + se).transform; body.SetParent(t, false);
            body.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh("Islet");
            var mr = body.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = FeltLibrary.Get("FeltWhite");
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return body;
        }

        /// <summary>第 3 章：三只毛毡大雁在房间上空慢慢绕圈飞（拍翅膀）。</summary>
        static Transform Flock(Transform root, float y0)
        {
            var f = new GameObject("Flock").transform; f.SetParent(root, false); f.localPosition = new Vector3(0, y0 + 0.75f, 0);
            var prefab = Resources.Load<GameObject>("Props/Goose");
            for (int i = 0; i < 3; i++)
            {
                Transform g;
                if (prefab) { g = Instantiate(prefab, f, false).transform; foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c); }
                else { g = new GameObject("Goose").transform; g.SetParent(f, false); }
                g.name = "Goose" + i;
                g.localScale = Vector3.one * 0.7f;
                g.localPosition = new Vector3(-0.09f * i, -0.03f * i, -0.12f * i);   // 人字形跟在领头雁后面
            }
            return f;
        }

        void Update()
        {
            float t = Time.time;
            // 跟着浮岛的季节换装（离得越远越晚换，像季节波纹扫过去）
            var sd = SeasonDirector.Instance;
            int want = sd ? (int)sd.Current : 1;
            if (want != shownSeason)
            {
                for (int i = 0; i < 3; i++) swapT[i] = shownSeason < 0 ? 0 : -0.25f * i;
                shownSeason = want;
            }
            for (int i = 0; i < 3; i++)
            {
                if (!islets[i] || !bodies[i, 0]) continue;   // 浮岛重建时小岛可能先被销毁（域重载后 bodies 也会清空）
                if (cur[i] == shownSeason && swapT[i] >= 1) continue;
                swapT[i] += Time.deltaTime * 2.2f;
                float k = Mathf.Clamp01(swapT[i]);
                if (cur[i] != shownSeason && (k >= 0.5f || cur[i] < 0))
                {
                    if (cur[i] >= 0) bodies[i, cur[i]].gameObject.SetActive(false);
                    cur[i] = shownSeason; bodies[i, cur[i]].gameObject.SetActive(true);
                }
                // 压扁收起 → 换成新季节 → 长出来（带一点回弹）
                float sy = k < 0.5f ? 1 - k * 1.6f : 0.2f + 0.8f * Mathf.Sin((k - 0.5f) * 2 * Mathf.PI * 0.5f) + 0.08f * Mathf.Sin((k - 0.5f) * 2 * Mathf.PI);
                if (cur[i] >= 0) bodies[i, cur[i]].localScale = new Vector3(1, Mathf.Max(0.05f, swapT[i] >= 1 ? 1 : sy), 1);
            }
            for (int i = 0; i < islets.Length; i++) if (islets[i]) { var p = islets[i].localPosition; islets[i].localPosition = new Vector3(p.x, p.y + Mathf.Sin(t * 0.6f + phase[i]) * 0.00006f, p.z); }   // 轻轻浮动
            if (flock)
            {
                // 绕着玩家（岛心）慢慢飞一大圈，半径约 1.9 米；人字形朝着前进方向
                flockA += Time.deltaTime * 0.12f;
                float R = 1.9f;
                var c = new Vector3(Mathf.Sin(flockA) * R, flock.localPosition.y + Mathf.Sin(t * 0.4f) * 0.0004f, Mathf.Cos(flockA) * R);
                flock.localPosition = c;
                flock.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(flockA), 0, -Mathf.Sin(flockA)), Vector3.up);
                for (int i = 0; i < wings.Length; i++) if (wings[i]) wings[i].localRotation = Quaternion.Euler(0, 0, (wings[i].name.Contains("L") ? 1 : -1) * Mathf.Sin(t * 5 + i * 0.7f) * 28);
            }
        }
    }
}
