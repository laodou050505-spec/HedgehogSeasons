// 季节溢出到房间：换季时，一阵季节飘落物从浮岛上涌出、在玩家身边的真实房间里飘落——
//   春：粉白花瓣  夏：萤火虫 + 蒲公英绒毛（往上飘）  秋：橙红黄落叶（翻着落）  冬：雪花
//   之后这个季节里一直保持少量、缓慢的飘落。落到地面躺一会儿再化掉。
//   全部用 GPU 实例化画（每种形状一次绘制），材质从 Resources/Shaders/FxFelt 母材质复制（真机上不能 Shader.Find）。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiSeasonFx : MonoBehaviour
    {
        public SijiPlay play;
        public int maxCount = 360;

        class P { public int kind; public Vector3 pos, vel, spinAxis; public Quaternion rot; public float spin, age, life, size, landT = -1, phase; public Color col; }
        readonly List<P> ps = new List<P>();
        Mesh[] meshes; Material mat; MaterialPropertyBlock mpb;
        readonly Matrix4x4[] mats = new Matrix4x4[1023]; readonly Vector4[] cols = new Vector4[1023];
        Season cur = Season.Summer; bool hooked; float trickle;
        System.Random rnd = new System.Random(7);

        const int Petal = 0, Leaf = 1, Flake = 2, Fly = 3, Fluff = 4;

        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

        void Start()
        {
            mat = FeltLibrary.FromBase("FxFelt", "Siji/FxFelt"); mat.enableInstancing = true;
            mpb = new MaterialPropertyBlock();
            meshes = new Mesh[5];
            var mc = new MeshCombiner(); mc.Ellipsoid(Vector3.zero, new Vector3(0.5f, 0.09f, 0.36f), Quaternion.identity, Color.white, Vector3.zero, 10, 5); meshes[Petal] = mc.ToMesh("FxPetal");
            mc = new MeshCombiner(); mc.Ellipsoid(Vector3.zero, new Vector3(0.28f, 0.05f, 0.5f), Quaternion.identity, Color.white, Vector3.zero, 10, 5); mc.Ellipsoid(new Vector3(0, 0, -0.5f), new Vector3(0.03f, 0.03f, 0.14f), Quaternion.identity, Color.white, Vector3.zero, 5, 3); meshes[Leaf] = mc.ToMesh("FxLeaf");
            mc = new MeshCombiner(); for (int i = 0; i < 3; i++) mc.Ellipsoid(Vector3.zero, new Vector3(0.5f, 0.06f, 0.1f), Quaternion.Euler(0, i * 60, 0), Color.white, Vector3.zero, 8, 4); meshes[Flake] = mc.ToMesh("FxFlake");
            mc = new MeshCombiner(); mc.Ellipsoid(Vector3.zero, Vector3.one * 0.5f, Quaternion.identity, Color.white, Vector3.zero, 8, 6); meshes[Fly] = mc.ToMesh("FxFly");
            mc = new MeshCombiner(); for (int i = 0; i < 6; i++) mc.Ellipsoid(Quaternion.Euler(0, i * 60, 0) * new Vector3(0.3f, 0.12f, 0), new Vector3(0.3f, 0.025f, 0.025f), Quaternion.Euler(0, i * 60, -18), Color.white, Vector3.zero, 5, 3); mc.Ellipsoid(Vector3.zero, Vector3.one * 0.07f, Quaternion.identity, Color.white, Vector3.zero, 5, 4); meshes[Fluff] = mc.ToMesh("FxFluff");
        }

        void Hook()
        {
            if (hooked || !play || !play.level) return;
            play.level.OnSimEvent += e =>
            {
                if (e.Type == "season") cur = e.Season;   // 换季不喷一大片：新季节按平常的密度开始飘，旧季节的慢慢落完
                if (e.Type == "win" && play.level.Hog) Confetti(play.level.Hog.transform.position);   // 到家：一阵彩色毛毡纸屑
                if (e.Type == "passed" && play.level.Hog) SijiAudio.I?.Play("squeak_happy", play.level.Hog.transform.position, 0.45f);   // 过了一关：开心地叫一声
            };
            hooked = true;
        }

        Sim prewarmed;
        /// <summary>进关卡时：在玩家身边各个高度铺一层正在飘落的（像本来就在下），之后靠平稳的生成维持。</summary>
        void Prewarm(Season se)
        {
            if (!play || !play.head) return;
            var h = play.head.position; float floor = Floor;
            int n = se == Season.Summer ? 22 : 34;
            for (int i = 0; i < n; i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(0.35f, 1.7f);
                var p = new Vector3(h.x + Mathf.Cos(a) * r, R(floor + 0.2f, h.y + 0.9f), h.z + Mathf.Sin(a) * r);
                int before = ps.Count; Spawn(se, p, Vector3.zero);
                if (ps.Count > before) ps[ps.Count - 1].age = R(0.3f, 3f);   // 已经飘了一会儿（不从零长大）
            }
        }

        SijiSpace _space;
        float Floor { get { if (!_space && play) _space = play.GetComponent<SijiSpace>(); return _space ? _space.FloorY : 0f; } }

        /// <summary>换季的那一阵：一半从浮岛上弹起、往外飘进房间，一半从玩家头顶上方的房间里落下。</summary>
        public void Burst(Season se)
        {
            if (!play || !play.head || !play.level) return;
            var head = play.head.position; var lv = play.level.transform;
            int n = se == Season.Summer ? 80 : 130;   // 换季那一阵要明显
            for (int i = 0; i < n; i++)
            {
                Vector3 p, v;
                if (i % 2 == 0 && play.level.Path != null)
                {
                    // 从浮岛上涌出：小路上随机一点，往上、往外弹
                    double s = R(0, (float)play.Sim.Lay.L);
                    var lp = play.level.Path.Pos(s, R(-0.05f, 0.05f)); lp.y = play.level.Path.Height(s) + 0.02f;
                    p = lv.TransformPoint(lp);
                    var outDir = p - lv.position; outDir.y = 0; outDir = outDir.sqrMagnitude > 1e-4f ? outDir.normalized : Vector3.forward;
                    v = outDir * R(0.25f, 0.6f) + Vector3.up * R(0.6f, 1.1f) + Random.insideUnitSphere * 0.15f;
                }
                else
                {
                    // 多落在玩家前方（视野里），也有一些在身边
                    var fw = play.head.forward; fw.y = 0; fw = fw.sqrMagnitude > 1e-4f ? fw.normalized : Vector3.forward;
                    float a = Mathf.Atan2(fw.z, fw.x) + R(-1.4f, 1.4f) * (rnd.NextDouble() < 0.75 ? 0.6f : 2.2f), r = R(0.35f, 1.7f);
                    p = new Vector3(head.x + Mathf.Cos(a) * r, se == Season.Summer ? R(Floor + 0.3f, head.y + 0.2f) : R(head.y + 0.25f, head.y + 1.1f), head.z + Mathf.Sin(a) * r);
                    v = Vector3.zero;
                }
                Spawn(se, p, v, i * 0.012f);
            }
        }

        /// <summary>到家庆祝：从刺猬身边往上喷一阵五颜六色的毛毡纸屑（花瓣 / 落叶 / 雪花形状混着），再慢慢飘落。</summary>
        public void Confetti(Vector3 at)
        {
            string[] hex = { "#f7a8c4", "#ffd45c", "#ee8336", "#86c9f2", "#9fd06a", "#fff3e0" };
            for (int i = 0; i < 60 && ps.Count < maxCount; i++)
            {
                var q = new P { pos = at + Vector3.up * 0.05f, vel = new Vector3(R(-0.5f, 0.5f), R(1.0f, 1.8f), R(-0.5f, 0.5f)), rot = Random.rotationUniform, spinAxis = Random.onUnitSphere, spin = R(200, 500), age = -i * 0.008f, phase = R(0, 10), life = 9 };
                q.kind = i % 3 == 0 ? Petal : i % 3 == 1 ? Leaf : Flake; q.size = R(0.014f, 0.022f); q.col = SeasonDirector.Hex(hex[rnd.Next(hex.Length)]);
                ps.Add(q);
            }
            SijiAudio.I?.Play("squeak_happy", at, 0.8f);
        }

        void Spawn(Season se, Vector3 p, Vector3 v, float delay = 0)
        {
            if (ps.Count >= maxCount) return;
            var q = new P { pos = p, vel = v, rot = Random.rotationUniform, spinAxis = Random.onUnitSphere, spin = R(90, 260), age = -delay, phase = R(0, 10) };
            switch (se)
            {
                case Season.Spring: q.kind = Petal; q.size = R(0.024f, 0.036f); q.col = rnd.NextDouble() < 0.6 ? SeasonDirector.Hex("#f7a8c4") : rnd.NextDouble() < 0.5 ? SeasonDirector.Hex("#fff3f6") : SeasonDirector.Hex("#ffd1e0"); q.life = 11; break;
                case Season.Summer:
                    if (rnd.NextDouble() < 0.6) { q.kind = Fly; q.size = R(0.012f, 0.018f); q.col = SeasonDirector.Hex("#ffe56b"); q.col.a = 1.6f; q.life = R(5, 8); }
                    else { q.kind = Fluff; q.size = R(0.034f, 0.05f); q.col = SeasonDirector.Hex("#fffbea"); q.life = R(7, 10); q.spin = R(20, 60); }
                    break;
                case Season.Autumn: q.kind = Leaf; q.size = R(0.034f, 0.05f); var lc = new[] { "#e8742c", "#c9442a", "#f0b13a", "#b85a2a" }; q.col = SeasonDirector.Hex(lc[rnd.Next(lc.Length)]); q.life = 11; break;
                default: q.kind = Flake; q.size = R(0.018f, 0.03f); q.col = rnd.NextDouble() < 0.7 ? Color.white : SeasonDirector.Hex("#dff1ff"); q.life = 13; q.spin = R(30, 90); break;
            }
            ps.Add(q);
        }

        void Update()
        {
            Hook();
            if (!play || !play.head || meshes == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f), floor = Floor;
            var sim = play.Sim; var ui = SijiUI.Instance;
            bool inLevel = sim != null && play.level && play.level.gameObject.activeInHierarchy && !(ui && ui.Modal);
            // 这个季节里一直平稳地飘着（真实房间里一直有，不是一阵一阵的）；刚进关卡时先铺好一层正在飘的，不会从空的突然冒出来
            if (inLevel && sim != prewarmed) { prewarmed = sim; Prewarm(sim.Season); }
            if (inLevel)
            {
                cur = sim.Season;
                trickle += dt * (cur == Season.Summer ? 3.2f : 4.5f);
                while (trickle > 1)
                {
                    trickle -= 1;
                    var h = play.head.position; var fw = play.head.forward; fw.y = 0; fw = fw.sqrMagnitude > 1e-4f ? fw.normalized : Vector3.forward;
                    float a = Mathf.Atan2(fw.z, fw.x) + R(-1.2f, 1.2f), r = R(0.35f, 1.6f);
                    Spawn(cur, new Vector3(h.x + Mathf.Cos(a) * r, cur == Season.Summer ? R(floor + 0.3f, h.y) : h.y + R(0.5f, 1.0f), h.z + Mathf.Sin(a) * r), Vector3.zero);
                }
            }
            for (int i = ps.Count - 1; i >= 0; i--)
            {
                var q = ps[i]; q.age += dt;
                if (q.age < 0) continue;
                if (q.landT >= 0)
                {
                    q.landT += dt;
                    if (q.landT > 1.6f) { ps.RemoveAt(i); continue; }
                    continue;
                }
                float t = q.age;
                switch (q.kind)
                {
                    case Fly:
                        // 萤火虫：慢慢乱飞、往上飘一点
                        q.vel = Vector3.Lerp(q.vel, new Vector3(Mathf.Sin(t * 1.3f + q.phase) * 0.12f, 0.04f + Mathf.Sin(t * 0.9f + q.phase) * 0.05f, Mathf.Cos(t * 1.1f + q.phase) * 0.12f), dt * 1.5f);
                        break;
                    case Fluff:
                        q.vel = Vector3.Lerp(q.vel, new Vector3(Mathf.Sin(t * 0.6f + q.phase) * 0.1f, 0.06f, Mathf.Cos(t * 0.5f + q.phase) * 0.1f), dt * 1.2f);
                        break;
                    default:
                        // 花瓣 / 落叶 / 雪花：一开始可能被浮岛弹起来，然后按各自的速度飘落、左右摆
                        float fall = q.kind == Leaf ? 0.32f : q.kind == Petal ? 0.22f : 0.16f;
                        float sway = q.kind == Leaf ? 0.22f : q.kind == Petal ? 0.15f : 0.08f;
                        var target = new Vector3(Mathf.Sin(t * 1.7f + q.phase) * sway, -fall, Mathf.Cos(t * 1.3f + q.phase) * sway * 0.7f);
                        q.vel = Vector3.Lerp(q.vel, target, dt * (q.vel.y > 0 ? 1.4f : 2.2f));
                        break;
                }
                q.pos += q.vel * dt;
                q.rot = Quaternion.AngleAxis(q.spin * dt, q.spinAxis) * q.rot;
                bool falls = q.kind != Fly && q.kind != Fluff;
                if (falls && q.pos.y <= floor + 0.004f) { q.pos.y = floor + 0.004f; q.rot = Quaternion.Euler(0, R(0, 360), 0); q.landT = 0; }   // 落地：平躺一会儿再化掉
                if (q.age > q.life) { if (falls) q.landT = 0.8f; else { ps.RemoveAt(i); continue; } }
            }
            Draw();
        }

        void Draw()
        {
            for (int k = 0; k < meshes.Length; k++)
            {
                int n = 0;
                foreach (var q in ps)
                {
                    if (q.kind != k || q.age < 0 || n >= mats.Length) continue;
                    float s = q.size * Mathf.Clamp01(q.age / 0.25f);
                    if (q.landT >= 0) s *= 1 - Mathf.Clamp01((q.landT - 0.9f) / 0.7f);
                    if (q.kind == Fly) s *= 0.75f + 0.35f * Mathf.Sin(q.age * 6 + q.phase);   // 一闪一闪
                    if (s <= 1e-4f) continue;
                    mats[n] = Matrix4x4.TRS(q.pos, q.rot, Vector3.one * s);
                    var c = q.col; if (q.kind == Fly) c.a = 1.2f + 0.8f * Mathf.Max(0, Mathf.Sin(q.age * 6 + q.phase));
                    cols[n] = c; n++;
                }
                if (n == 0) continue;
                mpb.SetVectorArray("_Color", cols);
                var rp = new RenderParams(mat) { matProps = mpb, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(play.head.position, Vector3.one * 8) };
                Graphics.RenderMeshInstanced(rp, meshes[k], 0, mats, n);
            }
        }
    }
}
