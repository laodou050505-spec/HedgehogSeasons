// 一关的表现：浮岛 + 各谜题点 + 家 + 浆果 + 玻璃罩 + 刺猬，全部由同一个 Sim 驱动。
//   运行时：玩法层调用 Sim 的操作，这里每帧推进 Sim、把事件转给各谜题点、刷新表现。
//   编辑器：Build 后用 Preview(季节, 秒数) 把状态推到某个季节并让动画落定，用于截图验收。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class LevelView : MonoBehaviour
    {
        public int levelIndex;
        public bool runSim = true;          // 运行时是否由这里推进 Sim（玩法层接管后可关掉）

        public Sim Sim { get; private set; }
        /// <summary>预览季节（转手腕预选、还没真正换季时，画面先变成那个季节）；-1 = 不预览。</summary>
        public int previewSeason = -1;
        public PathMap Path { get; private set; }
        public LevelLayout Lay => Sim?.Lay;
        public readonly List<GateView> Gates = new List<GateView>();
        public HedgehogView Hog { get; private set; }
        /// <summary>每个逻辑事件（换季、手部操作结果、卡住、过关……）转给玩法层 / 界面。</summary>
        public event System.Action<SimEvent> OnSimEvent;
        readonly List<BerryView> berries = new List<BerryView>();
        JarView jar; HomeView home; Season lastSeason;
        public HomeView Home => home;

        public static GateView Create(GateType t) => t switch
        {
            GateType.River => new RiverView(),
            GateType.Vine => new VineView(),
            GateType.Apples => new AppleView(),
            GateType.Bees => new BeesView(),
            GateType.Bridge => new BridgeView(),
            GateType.Flower => new FlowerView(),
            GateType.Drop => new DropView(),
            GateType.Pit => new PitView(),
            GateType.Tree => new TreeView(),
            GateType.Dam => new DamView(),
            GateType.Pond => new PondView(),
            GateType.Geese => new GeeseView(),
            GateType.Icefall => new IcefallView(),
            GateType.Mush => new MushView(),
            GateType.Dande => new DandeView(),
            GateType.Turtle => new TurtleView(),
            GateType.Mole => new MoleView(),
            GateType.Lily => new LilyView(),
            GateType.Swing => new SwingView(),
            _ => null,
        };

        // 站在地上的大道具（蜂巢、家、河狸窝、风车、树、栖木……）脚下补一块接触阴影
        static readonly string[] Grounded = { "Beehive", "Home_Burrow", "Beaver_Lodge", "Windmill_Body", "Tree_Dead", "TreeLeaf", "TreeFruit", "Perch", "FlowerPlatform", "Sapling", "Log" };
        void PropShadows()
        {
            var sh = new MeshCombiner();
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                if (System.Array.IndexOf(Grounded, t.name) < 0) continue;
                var rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var r in rs) if (!r.name.StartsWith("LOD") || r.name.StartsWith("LOD0")) b.Encapsulate(r.bounds);
                var c = transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                bool tree = t.name.StartsWith("Tree") || t.name == "Sapling";
                float rx = tree ? 0.032f : b.extents.x * 0.85f + 0.006f, rz = tree ? 0.032f : b.extents.z * 0.85f + 0.006f;
                sh.ShadowBlob(c + Vector3.up * 0.0006f, rx, rz, tree ? 0.5f : 0.55f, transform.InverseTransformDirection(Vector3.right));
            }
            if (sh.VertexCount > 0) { var go = sh.Build("PropShadows", transform, Resources.Load<Material>("Felt/ContactShadow"), false); go.GetComponent<MeshRenderer>().receiveShadows = false; }
        }

        /// <summary>退一步：按一份旧的局面重建这一关（画面从这份局面开始，果堆直接摆到那时的堆数）。</summary>
        public void Restore(Sim s)
        {
            Build(levelIndex);
            Sim = s; shown = null; previewSeason = -1;
            foreach (var v in Gates) if (v is AppleView av && v.G != null) av.SnapPiles(s.Gs[v.G.Gi].Apples);
        }

        /// <summary>岛上装饰（风景树、缺口石、坑底）和机关道具穿插的，直接藏掉：装饰按小路位置随机摆，
        /// 树冠 / 石头有时会伸进风车、水坝、蜂巢这些大道具里（看着像长在一起）。只比较道具实体（不算水面、阴影、支撑面）。</summary>
        void ClearDecorAroundGates()
        {
            string[] skip = { "Strip", "Water", "Pool", "Shadow", "Outline", "Mud", "Rapids", "Curtain", "Support" };
            bool Solid(Renderer r)
            {
                if (!r || !r.enabled) return false;
                var n = r.name + "/" + (r.transform.parent ? r.transform.parent.name : "");
                foreach (var k in skip) if (n.Contains(k)) return false;
                return r.bounds.size.magnitude < 0.6f;
            }
            var gateBounds = new List<Bounds>();
            foreach (var gv in Gates) foreach (var r in gv.Root.GetComponentsInChildren<Renderer>(true)) if (Solid(r)) { var b = r.bounds; b.Expand(0.006f); gateBounds.Add(b); }
            int hidden = 0;
            foreach (var rootName in new[] { "Island/SceneryTrees", "ChapterDecor" })
            {
                var root = transform.Find(rootName); if (!root) continue;
                foreach (Transform c in root)
                {
                    bool hit = false;
                    foreach (var r in c.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r.enabled) continue;
                        var b = r.bounds;
                        foreach (var g in gateBounds)
                        {
                            float ox = Mathf.Min(b.max.x, g.max.x) - Mathf.Max(b.min.x, g.min.x), oy = Mathf.Min(b.max.y, g.max.y) - Mathf.Max(b.min.y, g.min.y), oz = Mathf.Min(b.max.z, g.max.z) - Mathf.Max(b.min.z, g.min.z);
                            if (Mathf.Min(ox, Mathf.Min(oy, oz)) > 0.012f) { hit = true; break; }
                        }
                        if (hit) break;
                    }
                    if (hit) { c.gameObject.SetActive(false); hidden++; }
                }
            }
            if (hidden > 0) Debug.Log($"[LevelView] {Sim.Level.Id} 藏掉 {hidden} 个和机关穿插的装饰");
        }

        public void Build(int index)
        {
            levelIndex = index;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var c = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
            Gates.Clear(); berries.Clear();
            shown = null; motion = null;
            var level = Levels.All[Mathf.Clamp(index, 0, Levels.All.Length - 1)];
            Sim = new Sim(level);
            Path = new PathMap(Sim.Lay);
            IslandBuilder.Build(Sim.Lay, Path, transform);
            var gatesRoot = VK.Node("Gates", transform);
            foreach (var g in Sim.Lay.Gates)
            {
                var v = Create(g.Type);
                if (v == null) continue;
                v.Init(g, Sim.Lay, Path, gatesRoot);
                Gates.Add(v);
            }
            home = new HomeView(Sim.Lay, Path, transform, levelIndex == Levels.All.Length - 1);   // 最后一关的家更豪华
            ClearDecorAroundGates();
            var br = VK.Node("Berries", transform);
            foreach (var b in Sim.Lay.Berries)
            {
                Vector3 p;
                var gv = b.Gate >= 0 ? Gates.Find(x => x.G.Gi == b.Gate) : null;
                var bp = gv?.BerryPos();
                if (bp.HasValue) p = transform.InverseTransformPoint(bp.Value);
                else { p = Path.Pos(b.S); }
                var bv = new BerryView(b.Id, br, p);
                if (gv != null && bp.HasValue) bv.Anchor = () => gv.BerryPos();   // 跟着踏脚石 / 藤尖 / 果树 / 桥走；那个东西不在时缩没
                berries.Add(bv);
            }
            jar = new JarView(Sim.Lay, Path, transform);
            PropShadows();
            var hp = Resources.Load<GameObject>("Props/Hedgehog");
            if (hp)
            {
                var h = Instantiate(hp, transform, false);
                h.name = "Hedgehog";
                Hog = h.GetComponent<HedgehogView>();
            }
            lastSeason = Sim.Season;
            if (SeasonDirector.Instance) SeasonDirector.Instance.SetInstant(Sim.Season);
            PlaceHog(0);
            Tick(0.001f, false);
        }

        /// <summary>存档里已经拿过的浆果：记为已拿、不再出现（重玩时浆果不会再给一次）。</summary>
        public void MarkTaken(ICollection<string> taken)
        {
            if (Sim == null || taken == null) return;
            foreach (var b in berries) if (taken.Contains(b.Id)) { Sim.Got.Add(b.Id); b.SetGone(); }
        }

        HogMotion motion;
        Season[] shown;     // 每个谜题点画面上正在演的季节：换季波纹扫到它那里才开始变

        void PlaceHog(float dt)
        {
            if (!Hog || Sim == null) return;
            motion ??= new HogMotion(this);
            motion.Place(Hog, Sim, dt);
        }

        void Update()
        {
            if (!Application.isPlaying || Sim == null) return;
            if (runSim) Sim.Update(Time.deltaTime);
            Tick(Time.deltaTime, true);
        }

        /// <summary>刷新所有表现；events = 把 Sim 积攒的事件转发给各谜题点。</summary>
        public void Tick(float dt, bool events)
        {
            if (Sim == null) return;
            if (events)
            {
                foreach (var e in Sim.Events)
                {
                    foreach (var v in Gates) if (e.Gi == v.G.Gi || e.Gi < 0) v.OnEvent(e);
                    OnSimEvent?.Invoke(e);
                }
                Sim.Events.Clear();
            }
            if (Sim.Season != lastSeason)
            {
                foreach (var v in Gates) if (v is GeeseView gv) gv.SeasonChanged(Sim.SeasonAt(gv.G.Gi));   // 玻璃罩扣住这道深谷时按罩里的季节：罩里没到秋天，雁群不飞过（和规则一致）
                lastSeason = Sim.Season;
            }
            if (shown == null || shown.Length != Gates.Count) { shown = new Season[Gates.Count]; for (int i = 0; i < Gates.Count; i++) shown[i] = Sim.SeasonAt(Gates[i].G.Gi); }
            var sd = SeasonDirector.Instance;
            GateView.HogActive = Hog; if (Hog) GateView.HogLocal = Hog.transform.localPosition + Hog.transform.localRotation * new Vector3(0, 0.032f, 0);
            for (int i = 0; i < Gates.Count; i++)
            {
                var v = Gates[i]; var se = Sim.SeasonAt(v.G.Gi);
                // 转手腕预选的季节：画面先变过去给玩家看（罩子里的、刺猬正在通过的不变——不然冰化了刺猬还在冰上走，像踩空）
                var hm = Sim.Hog.Mode;
                bool onIt = Sim.Hog.Next == v.G.Gi && hm != HogMode.Walk && hm != HogMode.Wait && hm != HogMode.Home;
                if (previewSeason >= 0 && !onIt && !(Sim.Jar.HasValue && Sim.Jar.Value.Gi == v.G.Gi)) se = (Season)previewSeason;
                if (shown[i] != se && (!sd || sd.WaveAt(v.Center()) > 0.15f)) shown[i] = se;
                v.Tick(dt, shown[i], Sim.Gs[v.G.Gi], Sim);
            }
            var missed = new HashSet<string>();
            foreach (var b in berries) b.Tick(dt, Sim.Got.Contains(b.Id), false);
            jar.Tick(dt, Sim);
            PlaceHog(dt);
            home.Tick(dt, previewSeason >= 0 ? (Season)previewSeason : Sim.Season, Sim, Hog ? Hog.transform : null);
        }

        /// <summary>编辑器预览：切到某个季节（走正常的换季规则），再把动画推进几秒让它落定。</summary>
        public void Preview(Season se, float settleSeconds = 4)
        {
            if (Sim == null) return;
            if (Sim.Season != se) Sim.SetSeason(se);
            if (SeasonDirector.Instance) SeasonDirector.Instance.SetInstant(se);
            shown = null;
            for (float t = 0; t < settleSeconds; t += 0.05f) Tick(0.05f, true);
            foreach (var v in Gates) if (v is AppleView av) av.SnapPiles(Sim.Gs[v.G.Gi].Apples);
        }
    }
}
