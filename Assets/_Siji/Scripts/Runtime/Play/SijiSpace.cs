using System.Collections.Generic;
// 空间模式：大场景 / 小岛 / 自动跟随 + 浮岛投影
//   · 大场景（默认）：浮岛环绕在玩家身边，看得清细节。看着浮岛捏住、左右移动手就能转动浮岛（SijiPlay），不用转头。
//   · 自动跟随：浮岛慢慢转，让刺猬一直待在界面（仪表台）那个方向的正前方；玩家手动转岛后暂停一会儿。
//   · 小岛：整座浮岛缩成面前的小沙盘（MiniScale 倍），一眼看全；岛心有“拖动”把手，可以把小岛搬到真实桌面上（位置记住）。
//   · 投影：浮岛在地面（大场景）/ 岛底下（小岛，搬到桌上就是桌面）投一圈柔和的影子；换季时影子泛起那个季节的颜色光。
// 位置都记成“相对大场景岛心（home）”：每关浮岛摆到玩家脚下时 home 跟着更新。
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiSpace : MonoBehaviour
    {
        public SijiPlay play;
        public const float MiniScale = 0.5f;   // 小岛：0.5 倍（之前 0.38 看不清细节）
        const string KeyMini = "siji.space.mini.v1", KeyFollow = "siji.space.follow.v1", KeyMiniPos = "siji.space.minipos.v2";
        public bool Mini { get; private set; }
        public bool Follow { get; private set; }
        /// <summary>大场景岛心（界面位置的参照，切换小岛时不动）。</summary>
        public Transform Home { get { if (!home) { home = new GameObject("SpaceHome").transform; home.SetParent(transform, false); } return home; } }
        /// <summary>地面高度（大场景浮岛根节点的高度）。</summary>
        public float FloorY => bigY;

        Transform home; float bigY; bool hasBigY;
        Vector3 miniRel; bool hasMiniRel, dragging; Vector3 dragRel0;
        float manualT, scaleNow = 1;
        Transform shadow; MeshRenderer shadowR; MaterialPropertyBlock mpb; Color glow; float glowK;
        Transform gripAnchor; UIButton grip;

        LevelView Level => play ? play.level : null;

        void Awake()
        {
            Mini = false;   // 小岛模式已去掉（用户：就要一个大岛）
            Follow = PlayerPrefs.GetInt(KeyFollow, 0) == 1;
            var v = PlayerPrefs.GetString(KeyMiniPos, "").Split(',');
            var ci = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
            if (v.Length == 3 && float.TryParse(v[0], ns, ci, out var x) && float.TryParse(v[1], ns, ci, out var y) && float.TryParse(v[2], ns, ci, out var z)) { miniRel = new Vector3(x, y, z); hasMiniRel = true; }
            mpb = new MaterialPropertyBlock();
        }

        void EnsureBigY() { if (!hasBigY && Level) { bigY = Level.transform.position.y; hasBigY = true; } }

        /// <summary>SijiPlay.LoadLevel 之后调用：记下这一关的大场景岛心、建投影、按当前模式摆好（直接到位）。</summary>
        public void OnLevelLoaded()
        {
            EnsureBigY(); islandPts.Clear();   // 新关卡：浮岛下沿重新采样
            var lv = Level.transform;
            Home.position = new Vector3(lv.position.x, bigY, lv.position.z);
            BuildExtras();
            scaleNow = Mini ? MiniScale : 1;
            Place(true);
            if (Mini) play.FaceStart();
        }

        /// <summary>关卡被重建（退一步）后补建投影。</summary>
        public void RebuildShadow() { islandPts.Clear(); if (Level && Level.Path != null) BuildExtras(); }

        /// <summary>每关（重）建：投影、章节主题小浮岛；顺手把很小的装饰物的实时阴影关掉（它们有假的接触阴影，省头显性能）。</summary>
        void BuildExtras()
        {
            BuildShadow();
            ChapterDecor.Build(Level, Levels.All[Mathf.Clamp(Level.levelIndex, 0, Levels.All.Length - 1)].Chapter);
            // 很小的装饰物、和浮岛地形这类大网格都不投实时阴影（地形投影几乎看不出来，却要把上百万三角形再画一遍）；树、道具、刺猬照常投影
            foreach (var r in Level.GetComponentsInChildren<Renderer>())
            {
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                float sz = r.bounds.size.magnitude;
                if (sz < 0.05f || sz > 0.6f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public void SetMini(bool m)
        {
            m = false;   // 小岛模式已去掉
            if (Mini == m) return;
            Mini = m; PlayerPrefs.SetInt(KeyMini, m ? 1 : 0); PlayerPrefs.Save();
            SijiAudio.I?.Play("panel");
        }
        public void SetFollow(bool f) { Follow = f; PlayerPrefs.SetInt(KeyFollow, f ? 1 : 0); PlayerPrefs.Save(); }
        /// <summary>玩家手动转了浮岛：自动跟随先停 3 秒。</summary>
        public void NoteManualSpin() => manualT = 3f;

        // ───────── 小岛的位置 / 拖动 ─────────
        Vector3 MiniTarget()
        {
            var head = play.head;
            if (!hasMiniRel && head)
            {
                // 第一次：玩家正前方 0.55 米，岛面在眼睛下方约 0.42 米（低头看一个桌上的沙盘）
                var f = head.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
                float y = head.position.y - 0.4f - 0.86f * MiniScale;
                miniRel = head.position + f * 0.62f - Home.position; miniRel.y = y - Home.position.y; hasMiniRel = true;
            }
            return Home.position + miniRel;
        }
        public void BeginDrag() { MiniTarget(); dragging = true; dragRel0 = miniRel; }
        public void DragBy(Vector3 worldDelta)
        {
            var r = dragRel0 + worldDelta;
            var head = play.head;
            if (head)
            {
                var p = Home.position + r; var flat = p - head.position; float dy = flat.y; flat.y = 0;
                float d = flat.magnitude; if (d > 1e-3f) flat = flat / d * Mathf.Clamp(d, 0.3f, 1.6f);
                p = head.position + flat + Vector3.up * Mathf.Clamp(dy, -1.6f, 0.1f);
                r = p - Home.position;
            }
            miniRel = r; hasMiniRel = true;
        }
        public void EndDrag()
        {
            dragging = false;
            PlayerPrefs.SetString(KeyMiniPos, $"{miniRel.x:F3},{miniRel.y:F3},{miniRel.z:F3}"); PlayerPrefs.Save();
        }

        void Place(bool snap)
        {
            var lv = Level ? Level.transform : null; if (!lv) return;
            float target = Mini ? MiniScale : 1;
            scaleNow = snap ? target : Mathf.MoveTowards(scaleNow, target, Time.deltaTime * 1.6f);
            var pos = Mini ? MiniTarget() : Home.position;
            lv.localScale = Vector3.one * scaleNow;
            lv.position = snap || dragging ? pos : Vector3.Lerp(lv.position, pos, 1 - Mathf.Exp(-Time.deltaTime * 6));
        }

        void LateUpdate()
        {
            if (!play || !Level || Level.Path == null) return;
            EnsureBigY();
            Place(false);
            manualT -= Time.deltaTime;
            // 自动跟随（大场景）：刺猬所在那段转到界面方向的正前方（略偏左，前面的路往右展开）
            var sim = play.Sim;
            if (!Mini && Follow && manualT <= 0 && sim != null && !sim.Won && play.head)
            {
                var lv = Level.transform;
                Vector3 front = play.dial ? play.dial.transform.position - lv.position : play.head.forward; front.y = 0;
                if (front.sqrMagnitude > 1e-4f)
                {
                    var p = lv.TransformPoint(Level.Path.Pos(sim.Hog.S + 0.18)) - lv.position; p.y = 0;
                    float a = Vector3.SignedAngle(p.normalized, front.normalized, Vector3.up);
                    if (Mathf.Abs(a) > 8) lv.RotateAround(lv.position, Vector3.up, Mathf.Clamp(a * Time.deltaTime * 0.9f, -22 * Time.deltaTime, 22 * Time.deltaTime));
                }
            }
            UpdateShadow();
            UpdateGrip();
            UpdateArrows();
            if (play.dial) play.dial.extra = Vector3.Lerp(play.dial.extra, Mini ? Vector3.up * 0.16f : Vector3.zero, 1 - Mathf.Exp(-Time.deltaTime * 5));   // 小岛模式：界面往上抬，停在小岛远端上方
        }

        // ───────── 投影 ─────────
        void BuildShadow()
        {
            var lay = Level.Sim.Lay; var path = Level.Path;
            var go = new GameObject("IslandShadow"); shadow = go.transform; shadow.SetParent(Level.transform, false);
            var v = new System.Collections.Generic.List<Vector3>(); var col = new System.Collections.Generic.List<Color>(); var tri = new System.Collections.Generic.List<int>();
            int N = 220, M = 12; double L = lay.L;
            for (int i = 0; i <= N; i++)
            {
                double s = -0.07 + (L + 0.14) * i / N;
                float endFade = Mathf.Clamp01((float)System.Math.Min(s + 0.07, L + 0.07 - s) / 0.1f);
                float eL = IslandBuilder.EdgeU(lay, System.Math.Max(0, System.Math.Min(L, s)), -1), eR = IslandBuilder.EdgeU(lay, System.Math.Max(0, System.Math.Min(L, s)), 1);
                for (int j = 0; j <= M; j++)
                {
                    float t = j / (float)M, u = Mathf.Lerp(eL - 0.07f, eR + 0.07f, t);
                    var p = path.Pos(s, u); p.y = 0;
                    float dEdge = Mathf.Min(u - (eL - 0.07f), (eR + 0.07f) - u);
                    float a = Mathf.SmoothStep(0, 1, dEdge / 0.08f) * endFade * endFade;
                    v.Add(p); col.Add(new Color(1, 1, 1, a));
                }
            }
            for (int i = 0; i < N; i++) for (int j = 0; j < M; j++) { int k = i * (M + 1) + j; tri.AddRange(new[] { k, k + M + 1, k + 1, k + 1, k + M + 1, k + M + 2 }); }
            var m = new Mesh { name = "IslandShadow" }; m.SetVertices(v); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            shadowR = go.AddComponent<MeshRenderer>(); shadowR.sharedMaterial = FeltLibrary.FromBase("SoftShadow", "Siji/SoftShadow");
            shadowR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shadowR.receiveShadows = false;
            Level.OnSimEvent -= OnEvent; Level.OnSimEvent += OnEvent;
        }

        void OnEvent(SimEvent e)
        {
            if (e.Type != "season") return;
            glow = SeasonDirector.Hex(e.Season == Season.Spring ? "#ff9fc4" : e.Season == Season.Summer ? "#ffe066" : e.Season == Season.Autumn ? "#ff8a3c" : "#a8dcff");
            glowK = 1;
        }

        void UpdateShadow()
        {
            if (!shadow) return;
            var lv = Level.transform; float sc = Mathf.Max(1e-3f, lv.lossyScale.y);
            // 大场景投在地面；小岛投在岛底下一点（搬到桌上时正好落在桌面）
            float localY = Mini ? Level.Path.Y0 - 0.2f : (bigY - lv.position.y) / sc + 0.003f;
            shadow.localPosition = new Vector3(0, localY, 0);
            glowK = Mathf.MoveTowards(glowK, 0, Time.deltaTime * 0.45f);
            var c = Color.Lerp(new Color(0, 0, 0, 0.42f), new Color(glow.r, glow.g, glow.b, 0.5f), Mathf.Sin(Mathf.Clamp01(glowK) * Mathf.PI * 0.5f));
            shadowR.GetPropertyBlock(mpb); mpb.SetColor("_Color", c); shadowR.SetPropertyBlock(mpb);
        }

        // ───────── 转岛箭头：视野里浮岛下方左右各一个（大场景）；小岛模式在小岛两边 ─────────
        //   捏住不放 = 浮岛往那边持续转（30°/秒）；只捏一下 = 转 15°。“左箭头 → 岛往左转”：左边的景色转到面前。平时是小球，看着停一下才展开。
        Transform arrowRoot; UIButton arrowL, arrowR; Vector3 arrowFwd; bool arrowInit;
        public UIButton ArrowL => arrowL; public UIButton ArrowR => arrowR;
        /// <summary>用箭头累计转了多少度（新手引导等“转一下浮岛”用）。</summary>
        public float ManualSpinTotal;
        public float SpinHold;   // SijiPlay 捏住箭头时设置：-1 左 / +1 右 / 0 不转
        float tapLeft, tapDir;
        public void ArrowTap(int dir, float heldTime) { if (heldTime < 0.35f) { tapLeft = 8f - heldTime * 16f; tapDir = dir; } }   // 点一下转 8°

        void UpdateArrows()
        {
            var ui = SijiUI.Instance;
            if (!arrowRoot && ui)
            {
                arrowRoot = new GameObject("SpinArrows").transform; arrowRoot.SetParent(transform, false);
                arrowL = MakeArrow(ui, "spinL", -1); arrowR = MakeArrow(ui, "spinR", 1);
                UIKit.CamLight(arrowRoot); SijiUI.SetLayer(arrowRoot);
            }
            if (!arrowRoot || !play.head) return;
            bool show = Level.gameObject.activeInHierarchy && !(ui && ui.Modal) && play.Sim != null;
            if (arrowRoot.gameObject.activeSelf != show) arrowRoot.gameObject.SetActive(show);
            if (!show) return;
            var head = play.head; var lv = Level.transform; float sc = lv.lossyScale.x;
            var f = head.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            // 跟着玩家的朝向慢慢转（转头时箭头不会一下甩走，也不会一直粘在视野里）
            arrowFwd = arrowInit ? Vector3.Slerp(arrowFwd, f, 1 - Mathf.Exp(-Time.deltaTime * 1.5f)) : f; arrowInit = true;
            var right = Vector3.Cross(Vector3.up, arrowFwd);
            float y = lv.position.y + (Level.Path.Y0 + 0.07f) * sc;
            Vector3 pL, pR;
            if (Mini)
            {
                float rr = (Level.Path.R + 0.18f) * sc;
                pL = new Vector3(lv.position.x, y, lv.position.z) - right * rr; pR = new Vector3(lv.position.x, y, lv.position.z) + right * rr;
            }
            else
            {
                // 大场景（12-08 PICO 评审：箭头和平台重叠，建议放上方或下方 → 放下方）：
                // 量出这个方向上浮岛在视野里最低的俯角（岛底），箭头再往下约 5°，离头 0.62 米，左右各偏 9°——看起来在平台下方，不压岛面也不挡交互点。
                // 不再更靠外、更靠下（原来 +7°、左右 18°）：站着玩时身前准备捏的手大约在俯角 50~60°、左右 20° 一带，
                // 箭头放在那里会被真手（SijiHandOccluder 的真手遮挡）盖住，看不见小球；收到 +5° / 9° 后眼高 1.2~1.8 米都避开了手
                float dep = Mathf.Clamp(IslandLowDepression(head.position, arrowFwd) + 5f, 38f, 62f);
                float hd = 0.62f, dy = hd * Mathf.Tan(dep * Mathf.Deg2Rad);
                var hp = new Vector3(head.position.x, Mathf.Max(head.position.y - dy, FloorY + 0.25f), head.position.z);
                pL = hp + Quaternion.AngleAxis(-9, Vector3.up) * arrowFwd * hd;
                pR = hp + Quaternion.AngleAxis(9, Vector3.up) * arrowFwd * hd;
            }
            arrowL.transform.SetPositionAndRotation(pL, Quaternion.LookRotation(pL - head.position, Vector3.up));
            arrowR.transform.SetPositionAndRotation(pR, Quaternion.LookRotation(pR - head.position, Vector3.up));
            // 转动：捏住持续转（每秒 50°），点一下补足一小格
            // 点左箭头 = 浮岛往左转：左边的景色转到面前（像自己往左转身）——面前那段往右移，所以取反
            float spin = SpinHold * 16f * Time.deltaTime;   // 捏住每秒 16°（再慢一点，好对准）
            if (tapLeft > 0) { float st = Mathf.Min(tapLeft, 30f * Time.deltaTime); spin += st * tapDir; tapLeft -= st; }
            if (Mathf.Abs(spin) > 1e-4f) { lv.RotateAround(lv.position, Vector3.up, -spin * play.ArrowSpinSign()); NoteManualSpin(); ManualSpinTotal += Mathf.Abs(spin); }
        }

        // 浮岛下沿：建关后从岛的网格里抽一批点（浮岛本地坐标），每 0.3 秒按玩家头的位置和朝向算一次“浮岛在这个方向最低露到多少度”
        readonly List<Vector3> islandPts = new List<Vector3>(); Transform islandPtsOf; float lowDep = 42f, lowDepT;
        float IslandLowDepression(Vector3 headPos, Vector3 fwd)
        {
            var lv = Level.transform;
            if (islandPtsOf != lv || islandPts.Count == 0)
            {
                islandPts.Clear(); islandPtsOf = lv;
                var isl = lv.Find("Island");
                if (isl)
                    foreach (var mf in isl.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                        var vs = mf.sharedMesh.vertices; int step = Mathf.Max(1, vs.Length / 1500);
                        for (int i = 0; i < vs.Length; i += step) islandPts.Add(lv.InverseTransformPoint(mf.transform.TransformPoint(vs[i])));
                    }
                lowDepT = 0;
            }
            if ((lowDepT -= Time.unscaledDeltaTime) > 0) return lowDep;
            lowDepT = 0.3f;
            float best = -90; var m = lv.localToWorldMatrix;
            for (int i = 0; i < islandPts.Count; i++)
            {
                var w = m.MultiplyPoint3x4(islandPts[i]) - headPos; var h = new Vector3(w.x, 0, w.z); float hm = h.magnitude;
                if (hm < 0.1f || hm > 2.5f || Vector3.Dot(h, fwd) < hm * 0.82f) continue;   // 只看正前方 ±35° 内
                float d = Mathf.Atan2(-w.y, hm) * Mathf.Rad2Deg; if (d > best) best = d;
            }
            lowDep = best > -90 ? best : 42f;
            return lowDep;
        }

        /// <summary>转岛箭头按钮：整个按钮就是一支胖胖的毛毡箭头（暖黄色、鼓起来、沿边一圈缝线），指向浮岛转动的方向。</summary>
        public const string ArrowHex = "#18c3c9";
        UIButton MakeArrow(SijiUI ui, string id, int dir)
        {
            const float W = 0.15f, H = 0.105f;
            var b = ui.AddButton(arrowRoot, id, "", Vector3.zero, W, H, ArrowHex, null, 0);   // 醒目的青绿色：四季场景里都没有这个颜色（春粉、夏绿、秋橙、冬白蓝），一眼看出是“能按的东西”
            var pad = b.transform.Find("Pad");
            var st = pad ? pad.Find("Stitches") : null; if (st) Object.Destroy(st.gameObject);
            var outline = UIKit.ArrowOutline(W, H, dir); var c = new Vector2(0.06f, 0);
            float th = H * 0.2f;
            var m = UIShapes.Puff(outline, th, 0.55f, 10);
            var vs = m.vertices; var off = new Vector3(c.x * W * dir, 0, 0); for (int i = 0; i < vs.Length; i++) vs[i] += off; m.vertices = vs; m.RecalculateBounds();
            if (pad) pad.GetComponent<MeshFilter>().sharedMesh = m;
            // 缝线：轮廓往里缩到 80%
            var inner = new List<Vector2>(); foreach (var q in outline) inner.Add(q * 0.8f + new Vector2(off.x, 0));
            float zs = -th * Mathf.Pow(1 - 0.64f, 0.55f);
            var sc = Color.Lerp(b.color, new Color(0.3f, 0.17f, 0.09f), 0.42f);
            if (pad) UIKit.Stitches(pad, inner, _ => zs, 0.0055f, 0.0034f, 0.0011f, sc);
            GripMorph.Attach(b, 0.016f);   // 平时是一颗醒目的青绿色小球（比面板把手大一圈），看着它（停一下）才展开成箭头
            return b;
        }

        // ───────── 小岛的拖动把手（岛心上方，朝着玩家）─────────
        void UpdateGrip()
        {
            var ui = SijiUI.Instance;
            if (!gripAnchor && ui)
            {
                gripAnchor = new GameObject("IslandGrip").transform; gripAnchor.SetParent(transform, false);
                grip = ui.AddButton(gripAnchor, "islandgrip", Loc.T("拖动小岛"), Vector3.zero, 0.1f, 0.032f, "#c9ad86", null, 0.013f);
                GripMorph.Attach(grip); UIKit.CamLight(gripAnchor); SijiUI.SetLayer(gripAnchor);
            }
            if (!gripAnchor) return;
            bool show = Mini && scaleNow < MiniScale + 0.02f && !(ui && ui.Modal);
            if (gripAnchor.gameObject.activeSelf != show) gripAnchor.gameObject.SetActive(show);
            if (!show || !play.head) return;
            var lv = Level.transform;
            var p = lv.position + Vector3.up * (Level.Path.Y0 * lv.lossyScale.y + 0.05f);
            gripAnchor.SetPositionAndRotation(p, Quaternion.LookRotation(p - play.head.position, Vector3.up));
        }
    }
}
