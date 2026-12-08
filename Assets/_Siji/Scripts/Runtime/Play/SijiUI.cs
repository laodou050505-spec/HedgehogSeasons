// 界面与流程：
//   · 开场：选关菜单（4 章 20 关，显示每关最高星级；通关上一关才解锁下一关）
//   · 游戏中：转盘上方的小木牌——关卡名、果袋、换季次数、当前能拿几星；下面是 重来 / 提示 / 罩子 / 选关
//   · 提示：花一颗浆果，告诉你刺猬卡住的这一处要什么季节、要不要动手；果袋空了只给一句模糊的引导
//   · 到家：过关面板（星级、换季次数、浆果），再玩一次 / 选关 / 下一关
//   · 设置：语言（中文 / English，切换后界面就地重建）、音乐音量、音效音量；从选关菜单右上角进入
//   操作：看着按钮捏一下（编辑器里鼠标指着点左键）。面板打开时浮在玩家正前方、不跟头走。
//   文字一律写中文原文，显示时过 Loc.T / Loc.F（英文表在 Logic/Loc.cs）。
using System.Collections.Generic;
using Siji.Logic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Siji
{
    public class SijiUI : MonoBehaviour
    {
        public static SijiUI Instance { get; private set; }
        public SijiPlay play;
        public bool unlockAll;

        static readonly string[] Chapter = { "小溪边", "山坡与风车", "河谷与候鸟", "高山" };

        Transform menu, win, hud, hint, toast, settings;
        readonly List<Transform> musicDots = new List<Transform>(), sfxDots = new List<Transform>();
        TextMeshPro hudTitle, hudPouch, hudTurns, hintTitle, hintText, toastText, winLine1, winLine2;
        readonly Transform[] hudStars = new Transform[3], winStars = new Transform[3];
        UIButton jarBtn, nextBtn;
        readonly List<UIButton> hudBtns = new List<UIButton>();
        Transform hintChips;
        readonly List<UIButton> buttons = new List<UIButton>();
        /// <summary>按 id 找按钮（新手引导点名用）。</summary>
        public UIButton Find(string id) => buttons.Find(b => b && b.id == id);
        /// <summary>果袋里还有几颗浆果（新手引导判断玩家有没有捏「提示」）。</summary>
        public int Pouch => save != null ? save.pouch : 0;
        UIButton hovered;
        float hintT, toastT, winDelay = -1;
        int hintsUsed, lastTurns = -1, lastPouch = -1;
        bool lastHolding;
        SijiSave save;

        public bool Modal => endingT >= 0 || (ending && ending.gameObject.activeSelf) || (howto && howto.gameObject.activeSelf) || (menu && menu.gameObject.activeSelf) || (win && win.gameObject.activeSelf) || (settings && settings.gameObject.activeSelf) || (cover && cover.gameObject.activeSelf) || (pause && pause.gameObject.activeSelf);
        Transform cover, pause;
        Transform howto; string howtoFrom = "cover";   // 玩法介绍面板（封面 / 暂停里都能打开）
        string settingsFrom = "cover";   // 设置从哪里打开（cover / menu / pause），关掉就回哪里

        /// <summary>第一个还没通关的关卡（都通关了就是最后一关）。</summary>
        int NextLevel()
        {
            for (int i = 0; i < Levels.All.Length; i++) if (save.Stars(Levels.All[i].Id) < 1) return i;
            return Levels.All.Length - 1;
        }

        // ───────── 封面：游戏一开始只有这一张 ─────────
        public void OpenCover()
        {
            ClearEnding();
            if (cover) { buttons.RemoveAll(b => b && b.transform.IsChildOf(cover)); Destroy(cover.gameObject); }
            if (menu) menu.gameObject.SetActive(false);
            if (win) win.gameObject.SetActive(false);
            if (settings) settings.gameObject.SetActive(false);
            if (pause) pause.gameObject.SetActive(false);
            if (howto) howto.gameObject.SetActive(false);
            if (play && play.level) play.level.runSim = true;
            hint.gameObject.SetActive(false);
            cover = new GameObject("Cover").transform; cover.SetParent(transform, false);
            PlaceInFront(cover, 0.95f, 0.02f);   // 先摆好位置再加内容：哪个部件出错也不会让封面留在原点
            var anim = cover.gameObject.AddComponent<CoverAnim>();
            var toys = cover.gameObject.AddComponent<CoverToys>(); toys.anim = anim; coverToys = toys;
            // 不是按钮的装饰：画完以后把新出现的布片收成一组（原点放在中心），登记成可以捏起来摆放的小玩具
            void Toy(string kind, System.Action make)
            {
                int n0 = cover.childCount; make();
                var kids = new List<Transform>(); for (int i = n0; i < cover.childCount; i++) kids.Add(cover.GetChild(i));
                if (kids.Count == 0) return;
                var rs = new List<Renderer>(); foreach (var k in kids) rs.AddRange(k.GetComponentsInChildren<Renderer>());
                var b = rs.Count > 0 ? rs[0].bounds : new Bounds(kids[0].position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds);
                var c = cover.InverseTransformPoint(b.center); c.z = 0;
                var g = new GameObject("Toy_" + kind).transform; g.SetParent(cover, false); g.localPosition = c;
                foreach (var k in kids) k.SetParent(g, true);
                toys.Add(g, kind);
            }
            ShowLevel(false);   // 封面区域里不出现游戏场景
            // ── 毛毡板：深棕底层 + 奶油色面层（正面 z = -0.005）+ 一圈缝线 ──
            float W = 0.8f, H = 0.5f;
            var board = CoverKit.Blob(W, H, 11, 0.04f, 160);
            var boardBack = CoverKit.Blob(W + 0.026f, H + 0.026f, 11, 0.04f, 160);
            CoverKit.Patch(cover, "BoardBack", boardBack, UIKit.Hex("#6b4129"), new Vector2(0.003f, -0.005f), 0.0005f, 0, null, 0, 0.004f);
            CoverKit.Patch(cover, "Board", board, UIKit.Hex("#f6ead2"), Vector2.zero, -0.005f, 0, UIKit.StitchBrown, 0.015f, 0.005f);
            // ── 出品署名：一块米白小布标从板子顶边正中探出来（下沿掖在板子后面），标志在前、署名在后；不能拖 ──
            {
                float topY = 0; foreach (var p in boardBack) if (Mathf.Abs(p.x) < 0.14f) topY = Mathf.Max(topY, p.y);
                CoverKit.MakerLabel(cover, Loc.T("Tripo XR 出品"), new Vector2(0, topY - 0.005f - 0.0015f + CoverKit.LabelH / 2), 0.0048f, 0.016f);
            }
            // ── 点缀：右上角一个小太阳，从“季”后面探出板外（全封面只有这一处和一两个字牌出血）──
            Toy("Sun", () => CoverKit.Patch(cover, "Sun", CoverKit.Blob(0.11f, 0.11f, 62, 0.02f, 128, 2f, 16, 0.07f), UIKit.Hex("#ffd45c"), Loc.En ? new Vector2(W / 2 - 0.05f, H / 2 - 0.01f) : new Vector2(0.356f, 0.191f), -0.0062f, 0, UIKit.Hex("#c98a1e"), 0.01f));
            // ── 标题字牌：四季配色 + 季节小饰片，沿缓弧排开 ──
            string spring = "#d8657f", summer = "#5f9c45", autumn = "#cf6a2c", winter = "#4f86b8", cream = "#7a4b2c", caramel = "#a8683a";   // 深一些的字片，字的奶油色描边才跳得出来
            int idx = 0;
            void Panel(int id, float x, float y, float h, float tilt, string col, int orn, bool round = false)
            {
                var t = Resources.Load<Texture2D>("UI/CoverTitle/" + (Loc.En ? "en_" : "zh_") + id); if (!t) return;
                // 标题字牌也能捏起来随便摆（封面上除了下面的山坡和按钮，都可以拖）
                Toy("Letter" + id, () => anim.AddPanel(CoverKit.LetterPanel(cover, t, new Vector2(x, y), -0.0085f - idx * 0.0008f, h, UIKit.Hex(col), tilt, 100 + idx * 13, orn, round)));
                idx++;
            }
            var rj = new System.Random(Loc.En ? 17 : 9);
            float J(float a) => ((float)rj.NextDouble() * 2 - 1) * a;
            if (Loc.En)
            {
                // Hedgehog：深青 / 深梅交替；Seasons：轮换四季色并缝季节饰片。
                // 两行都按字母宽度居中、留出板边；字母只轻轻歪一点、上下微微错落（手工感），大小统一，两行之间留空不互相压
                string[] hc = { "#3f7f86", "#8a4f7a" };   // 棕 / 橙色的字配深青、深梅，才分得清
                float[] adv = { 0.07f, 0.055f, 0.058f, 0.06f, 0.055f, 0.058f, 0.06f, 0.06f };
                float w1 = 0; for (int i = 0; i < 8; i++) w1 += adv[i];
                float x = -w1 / 2 + adv[0] / 2;
                for (int i = 0; i < 8; i++) { float hh = i == 0 ? 0.066f : 0.05f; Panel(i, x, 0.176f + (i % 2 == 0 ? 0.004f : -0.003f), hh, (i % 2 == 0 ? -4f : 4f) + J(2), hc[i % 2], -1); x += i + 1 < 8 ? (adv[i] + adv[i + 1]) / 2 : 0; }
                string[] sc = { spring, summer, autumn, winter, spring, summer, autumn }; int[] so = { 0, 1, 2, 3, -1, -1, -1 };
                float[] adv2 = { 0.074f, 0.064f, 0.065f, 0.064f, 0.065f, 0.065f, 0.07f };
                float w2 = 0; for (int i = 0; i < 7; i++) w2 += adv2[i];
                x = -w2 / 2 + adv2[0] / 2;
                for (int i = 0; i < 7; i++) { float hh = i == 0 ? 0.07f : 0.056f; Panel(8 + i, x, 0.096f + (i % 2 == 0 ? -0.003f : 0.004f), hh, (i % 2 == 0 ? 3f : -3f) + J(2), sc[i], so[i]); x += i + 1 < 7 ? (adv2[i] + adv2[i + 1]) / 2 : 0; }
            }
            else
            {
                // 位置 / 角度按用户在编辑器里的摆位
                Panel(0, -0.266f, 0.102f, 0.122f, -8.3f, spring, 0);  // 刺：春，大、往左歪
                Panel(1, -0.11f, 0.088f, 0.102f, 5.6f, summer, 1);    // 猬：夏
                Panel(3, 0.113f, 0.09f, 0.112f, -2.2f, autumn, 2);    // 四：秋
                Panel(4, 0.269f, 0.112f, 0.126f, 10.4f, winter, 3);   // 季：冬，最大
                Panel(2, 0.01f, 0.135f, 0.06f, -5.1f, cream, -1, true); // 的：深棕小圆片，跳到上面、压住两边一点
            }
            // ── 飘带副标题：压在标题下方 ──
            Toy("Ribbon", () => CoverKit.Ribbon(cover, Loc.En ? "刺猬的四季" : "HEDGEHOG  SEASONS", new Vector2(Loc.En ? 0f : -0.0066f, Loc.En ? 0.036f : 0.0071f), -0.017f, Loc.En ? 0.17f : 0.21f, 0.03f, UIKit.Hex("#c96b4a"), -3));   // 压在字牌前面，盖住“猬”的下沿
            // ── 点缀：收成左右两簇，放在标志组两侧的留白里 ──
            Toy("Cloud", () => CoverKit.Patch(cover, "SmallCloud", CoverKit.Blob(0.075f, 0.036f, 71, 0.04f, 96, 2.2f, 10, 0.07f), UIKit.Hex("#ffffff"), new Vector2(-0.118f, 0.185f), -0.0062f, -4, UIKit.Hex("#a7bfd4"), 0.006f));
            Toy("Button", () => CoverKit.SewButton(cover, new Vector2(-0.335f, 0.005f), -0.0062f, 0.04f, UIKit.Hex("#eea3b9")));
            Toy("Star", () => CoverKit.Star(cover, new Vector2(-0.245f, 0.012f), -0.0062f, 0.032f, UIKit.Hex("#ffd45c"), 12));
            Toy("Berries", () => CoverKit.Berries(cover, new Vector2(-0.3f, -0.058f), -0.0066f, 0.03f));
            Toy("Posy", () => CoverKit.Posy(cover, new Vector2(-0.158f, -0.062f), -0.0062f, 0.022f));
            Toy("Acorn", () => CoverKit.Acorn(cover, new Vector2(0.255f, -0.02f), -0.0062f, 0.044f, -14));
            Toy("Flake", () => CoverKit.Snowflake(cover, new Vector2(0.35f, 0.02f), -0.0062f, 0.028f, 12));
            Toy("Leaf", () => CoverKit.FeltLeaf(cover, new Vector2(0.33f, -0.062f), -0.0062f, 0.054f, UIKit.Hex("#6fae4a"), -40));
            Toy("Ladybug", () => CoverKit.Ladybug(cover, new Vector2(0.328f, -0.058f), -0.0086f, 0.015f, -40));
            Toy("Button", () => CoverKit.SewButton(cover, new Vector2(0.21f, -0.082f), -0.0062f, 0.03f, UIKit.Hex("#8fbfe3")));
            bool fresh = save.Stars(Levels.All[0].Id) < 1;
            int next = NextLevel();
            // ── 一行小字说明：封面上的布片都能捏起来摆（喂食彩蛋只给个暗示，留给玩家自己发现）──
            UIKit.Text(cover, Loc.T("看着封面上的小布片捏住，就能把它挪到别处——栗子好像有点饿"), Loc.En ? new Vector3(0, 0.004f, -0.0062f) : new Vector3(0, H / 2 - 0.028f, -0.0062f), 0.0112f, color: UIKit.Hex("#9a6a44"), fit: Loc.En ? 0.4f : 0.5f);   // 英文标题两行，顶上没地方：放到飘带和主按钮之间
            // ── 按钮：中间一列，主按钮大、两个次按钮小 ──
            float by = -0.059f;
            Btn(cover, "start", Loc.T(fresh ? "开始游戏" : "继续"), new Vector3(0, by, -0.0055f), 0.19f, 0.06f, "#e98a4f", () => { cover.gameObject.SetActive(false); StartLevel(next); }, 0.026f);
            if (!fresh) UIKit.Text(cover, Levels.All[next].Id + "  " + Loc.T(Levels.All[next].Name), new Vector3(0.182f, by, -0.0055f), 0.012f, TMPro.TextAlignmentOptions.Left, color: UIKit.Hex("#8a5a36"), fit: 0.14f);
            // 主按钮下面一排小按钮：等宽、等间距、整排居中（第一次玩没有选关）
            var row = new List<(string id, string label, string col, System.Action act)>();
            if (!fresh) row.Add(("levels", "选关", "#97b274", () => { cover.gameObject.SetActive(false); OpenMenu(); }));
            row.Add(("howto", "玩法", "#e6b85c", () => OpenHowTo("cover")));
            row.Add(("settings", "设置", "#b88d63", () => OpenSettings("cover")));
            row.Add(("quit", "退出", "#c98f7a", null));
            float rw = Loc.En ? 0.12f : 0.088f, rgap = 0.014f, rx0 = -(row.Count * rw + (row.Count - 1) * rgap) / 2 + rw / 2;
            for (int i = 0; i < row.Count; i++)
            {
                var it = row[i];
                var rb = Btn(cover, it.id, Loc.T(it.label), new Vector3(rx0 + i * (rw + rgap), by - 0.057f, -0.0055f), rw, 0.036f, it.col, it.act, 0.0155f);
                if (it.id == "quit") { quitBtn = rb; rb.onPress = QuitPressed; }
            }
            // ── 下沿：四季毛毡山丘，左右各留出按钮两边的空 ──
            System.Func<float, float> bottomAt = x => { float best = -H / 2, bd = 9; foreach (var p in board) if (p.y < 0 && Mathf.Abs(p.x - x) < bd) { bd = Mathf.Abs(p.x - x); best = p.y; } return best; };
            CoverKit.Landscape(cover, new Vector2(0, -0.208f), W * 0.92f, -0.0068f, bottomAt);   // 收在板内，顺着板子底边的弧度
            // ── 刺猬在牌子脚下的假想地面上绕着牌子散步 ──
            float minY = 0; foreach (var p in boardBack) minY = Mathf.Min(minY, p.y);
            float groundY = minY;   // 假想的地面：牌子底边那个高度（不画出来）
            var hp = Resources.Load<GameObject>("Props/Hedgehog");
            if (hp)
            {
                var hog = Instantiate(hp, cover, false); hog.name = "CoverHog";
                anim.SetStroll(hog.transform, 0.5f, 0.13f, groundY, 1.3f);
                toys.hog = hog.transform;
            }
            litUi = -1;   // 封面是整块重建的：物体总数常和上一次一样，按“数量变了才重套”的判断会漏掉 → 这里强制重新套一次固定光照（否则封面偏亮、转头会变色）
            cover.gameObject.SetActive(true);
            SijiAudio.I?.MenuMusic();
        }
        Transform Head => play && play.head ? play.head : Camera.main ? Camera.main.transform : null;
        LevelDef CurLevel => play && play.Sim != null ? play.Sim.Level : null;

        void Awake() { Instance = this; HookBerries(); }
        void OnDestroy() { SijiSettings.Changed -= OnSettingsChanged; if (Instance == this) Instance = null; }

        void Start()
        {
            if (!play) play = FindAnyObjectByType<SijiPlay>();
            SijiSettings.Load();
            SijiSettings.Changed += OnSettingsChanged;
            if (!SijiAudio.I) { var a = new GameObject("Audio").AddComponent<SijiAudio>(); a.play = play; }
            if (!FindAnyObjectByType<SijiTutorial>()) gameObject.AddComponent<SijiTutorial>().play = play;
            save = SijiSave.Get();
            // 关卡按顺序解锁：只能重玩通关过的和下一关（不能跳关）
            play.level.OnSimEvent += OnEvent;
            builtLang = Loc.Current;
            SetupUICamera();
            BuildHud();
            BuildHint();
            BuildToast();
            int first = 0;
            for (int i = 0; i < Levels.All.Length; i++) if (save.Stars(Levels.All[i].Id) >= 1) first = Mathf.Min(i + 1, Levels.All.Length - 1);
            if (play.Sim == null || play.level.levelIndex != first) play.LoadLevel(first);
            OpenCover();
        }

        // ───────── 输入：看着按钮捏一下 ─────────
        // 面板一重建（层级数变了）就给新的渲染器补上 _CamLight（不随玩家朝向变色），并放到 UI 层（由叠加相机画在场景前面）
        int litUi = -1, litDial = -1;
        void ApplyCamLight()
        {
            int a = transform.hierarchyCount, b = play && play.dial ? play.dial.transform.hierarchyCount : 0;
            if (a == litUi && b == litDial) return;
            litUi = a; litDial = b;
            UIKit.CamLight(transform); SetLayer(transform);
            if (play && play.dial) { UIKit.CamLight(play.dial.transform); SetLayer(play.dial.transform); }
        }

        // ───────── 界面永远在场景前面：叠加相机只画 UI 层（自己清深度），主相机不画 UI 层 ─────────
        public static int UILayer = -1;
        public static void SetLayer(Transform root) { if (UILayer < 0 || !root) return; foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = UILayer; }
        void SetupUICamera()
        {
            var main = play && play.head ? play.head.GetComponent<Camera>() : Camera.main;
            UILayer = LayerMask.NameToLayer("UI");
            if (!main || UILayer < 0) return;
            var baseData = main.GetUniversalAdditionalCameraData();
            if (baseData.renderType != UnityEngine.Rendering.Universal.CameraRenderType.Base) return;
            var go = new GameObject("UICamera");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(main);
            go.transform.SetParent(main.transform, false); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            cam.cullingMask = 1 << UILayer;
            var od = cam.GetUniversalAdditionalCameraData();
            od.renderType = UnityEngine.Rendering.Universal.CameraRenderType.Overlay; od.renderShadows = false; od.renderPostProcessing = false;
            baseData.cameraStack.Add(cam);
            main.cullingMask &= ~(1 << UILayer);
        }

        CoverToys coverToys;
        /// <summary>封面开着时的小玩具（装饰物 / 小刺猬）；封面关掉时为空。</summary>
        public CoverToys Toys => cover && cover.gameObject.activeInHierarchy ? coverToys : null;

        const float HoverDwell = 0.18f; float hoverT;
        /// <summary>视线正停在某个按钮上（这时转手腕不算换季）。</summary>
        public bool Hovering => hovered;
        /// <summary>视线停在 HUD 的拖动把手上：捏住就能拖动整组界面。</summary>
        public bool GripHovered => hovered && hovered.id == "grip";
        /// <summary>视线停着的按钮 id（没有时为空）。</summary>
        public string HoveredId => hovered ? hovered.id : null;

        /// <summary>射线打到的最近按钮（没打到返回 null）。</summary>
        public UIButton HitButton(Ray r, out float dist)
        {
            UIButton best = null; dist = float.MaxValue;
            foreach (var b in buttons) if (b && b.gameObject.activeInHierarchy && b.Hit(r, out float d) && d < dist) { dist = d; best = b; }
            return best;
        }
        // 游戏中由 SijiPlay 统一决定“当前目标”（按钮 / 季节软垫 / 交互点只亮一个），这里只负责显示
        int extFrame = -10; UIButton extBtn;
        public void SetHovered(UIButton b) { extFrame = Time.frameCount; extBtn = b; }
        /// <summary>按下当前悬停的按钮（SijiPlay 已确认目标稳定）。</summary>
        public void PressHovered() { if (hovered) hovered.Press(); }

        public bool TryPress(HandState h)
        {
            if (!hovered || hoverT < HoverDwell) return false;   // 视线刚扫过的按钮不算（要看住一小会儿），防误按
            hovered.Press();
            return true;
        }

        // ───────── 食指直接点按钮 ─────────
        //   按钮离手够近（面板拖到面前、封面 / 菜单就在身前）时，用食指尖像按真按钮一样戳：
        //   ① 只认实际看得见的按钮面（缩成小球的把手只认小球；拖动 / 长按类把手只能捏，不参与点按）
        //   ② 指尖要从垫子正面前方 1 厘米外“准备好”，再朝按钮里推（指尖相对按钮在往里走，速度够、不是按钮自己移过来）穿过垫子正面才按下
        //   ③ 贴着的那个按钮先亮起来（亮哪个按哪个）；两个按钮挨着时选指尖离中心更近的那个，已经选中的有一点滞回不乱跳
        //   ④ 正在捏 / 竖拇指 / 拿着东西 / 刚松手、面板正在被拖或正在滑动时都不算
        class TouchState { public UIButton b; public bool armed; public float lastZ, bornT, flash; public Vector3 lastBtn, lp; public Transform ring; }
        readonly Dictionary<string, TouchState> touches = new Dictionary<string, TouchState>();
        /// <summary>这只手的指尖正对着某个可以点的按钮、离垫子正面不到 1.5 厘米（SijiPlay 这一帧就不拿它去捏别的东西）。</summary>
        public bool Touching(string side) => touches.TryGetValue(side, out var ts) && ts.b != null && ts.lastZ > -0.015f;
        /// <summary>手指正贴着的按钮（显示高亮用）；没有返回 null。</summary>
        UIButton TouchedButton() { foreach (var ts in touches.Values) if (ts.b && ts.lastZ > -0.025f) return ts.b; return null; }
        static float FaceZ(UIButton b) => b.faceZ + 0.0012f;   // 垫子正面（鼓起最高处）相对按钮根节点的 z（文字就贴在它前面一点）
        void Touch(HandState h)
        {
            if (h == null) return;
            if (!touches.TryGetValue(h.side, out var ts)) touches[h.side] = ts = new TouchState();
            bool busy = !h.tracked || h.pinch || h.thumbsUp || (play && (play.Grabbing(h.side) || play.RecentlyReleased(h.side)))
                        || (Toys && Toys.Holding) || (play && play.dial && play.dial.Dragging);
            UIButton best = null; float bestScore = float.MaxValue, depth = 0;
            if (!busy)
                foreach (var b in buttons)
                {
                    if (!b || !b.isActiveAndEnabled || !b.interactable || b.onPress == null) continue;   // 拖动 / 长按类把手（拖动、转岛箭头）只能捏
                    var lp = b.transform.InverseTransformPoint(h.tip);
                    var sc = b.transform.lossyScale;
                    float hx = Mathf.Max(b.size.x * b.hitScale, Mathf.Min(b.size.x, 0.04f)) * 0.5f * sc.x, hy = Mathf.Max(b.size.y * b.hitScale, Mathf.Min(b.size.y, 0.04f)) * 0.5f * sc.y;
                    float m = b == ts.b ? 0.004f : 0;   // 已选中的按钮放宽一点（滞回）；别的按钮必须真对准垫子
                    float ax = Mathf.Abs(lp.x * sc.x), ay = Mathf.Abs(lp.y * sc.y);
                    if (ax > hx + m || ay > hy + m) continue;
                    float z = (lp.z - FaceZ(b)) * sc.z;   // 相对垫子正面：z<0 在正面前方
                    if (z < -0.03f || z > 0.02f) continue;
                    float score = (ax / Mathf.Max(1e-4f, hx) + ay / Mathf.Max(1e-4f, hy)) * 0.5f + Mathf.Abs(z) * 10f - (b == ts.b ? 0.15f : 0);
                    if (score < bestScore) { best = b; bestScore = score; depth = z; }
                }
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            if (best == null) { ts.b = null; ts.armed = false; ts.lastZ = -1; Ring(ts, null, 0, Vector3.zero); return; }
            ts.lp = best.transform.InverseTransformPoint(h.tip);
            Ring(ts, best, depth, ts.lp);
            var btnPos = best.transform.position;
            if (best != ts.b) { ts.b = best; ts.armed = depth < -0.01f; ts.lastZ = depth; ts.bornT = Time.unscaledTime; ts.lastBtn = btnPos; return; }
            // 指尖相对按钮往里推的速度：扣掉按钮自己的移动（面板在跟随 / 被拖 / hover 时鼓起来）
            float btnMoved = (btnPos - ts.lastBtn).magnitude; ts.lastBtn = btnPos;
            float vIn = (depth - ts.lastZ) / dt;
            ts.lastZ = depth;
            if (depth < -0.01f) ts.armed = true;
            else if (ts.armed && depth >= 0 && vIn > 0.04f && btnMoved < 0.004f && Time.unscaledTime - ts.bornT > 0.08f)
            {
                ts.armed = false; best.Press(); ts.flash = 1;
            }
        }

        /// <summary>指尖落点的小圈：贴在按钮面上、对着指尖的位置；离 3 厘米时是一个大淡圈，贴上时缩成小亮圈，按下时闪成实心。</summary>
        void Ring(TouchState ts, UIButton b, float depth, Vector3 lp)
        {
            if (!ts.ring)
            {
                ts.ring = new GameObject("FingerRing").transform; ts.ring.SetParent(transform, false);
                var mc = new MeshCombiner(); var loop = new List<Vector3>();
                for (int i = 0; i <= 32; i++) { float a = i / 32f * Mathf.PI * 2; loop.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.5f); }
                mc.Tube(loop, 0.07f, 0.07f, 6, Color.white, Vector3.zero);
                var r = new GameObject("Loop").transform; r.SetParent(ts.ring, false);
                r.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh("FingerRing");
                var mr = r.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = FeltLibrary.Get("UIFelt"); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var dot = new GameObject("Dot").transform; dot.SetParent(ts.ring, false);
                var dm = new MeshCombiner(); dm.Ellipsoid(Vector3.zero, new Vector3(0.32f, 0.32f, 0.08f), Quaternion.identity, Color.white, Vector3.zero, 12, 6);
                dot.gameObject.AddComponent<MeshFilter>().sharedMesh = dm.ToMesh("FingerDot");
                var dr = dot.gameObject.AddComponent<MeshRenderer>(); dr.sharedMaterial = FeltLibrary.Get("UIFelt"); dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SetLayer(ts.ring); UIKit.CamLight(ts.ring);
            }
            ts.flash = Mathf.MoveTowards(ts.flash, 0, Time.unscaledDeltaTime * 4);
            bool on = b != null || ts.flash > 0.01f;
            if (ts.ring.gameObject.activeSelf != on) ts.ring.gameObject.SetActive(on);
            if (!on) return;
            if (b != null)
            {
                var face = new Vector3(lp.x, lp.y, FaceZ(b) - 0.0015f / Mathf.Max(1e-4f, b.transform.lossyScale.z));
                ts.ring.SetPositionAndRotation(b.transform.TransformPoint(face), b.transform.rotation);
            }
            float near = Mathf.Clamp01(1 - (-depth) / 0.03f);                 // 0 = 3 厘米外，1 = 贴到按钮面
            float size = Mathf.Lerp(0.03f, 0.012f, near) * (1 + 0.4f * ts.flash);
            ts.ring.localScale = Vector3.one * size;
            var col = Color.Lerp(new Color(1f, 0.97f, 0.88f), new Color(1f, 0.78f, 0.3f), Mathf.Max(near * near, ts.flash));
            foreach (var r in ts.ring.GetComponentsInChildren<Renderer>())
            {
                var mp = new MaterialPropertyBlock(); r.GetPropertyBlock(mp);
                mp.SetColor("_Color", col); mp.SetFloat("_CamLight", 1); r.SetPropertyBlock(mp);
                if (r.name == "Dot") r.transform.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.Max(near > 0.85f ? 1 : 0, ts.flash));
            }
        }

        public float? DepthHint(Ray r)
        {
            float? best = null;
            foreach (var b in buttons) if (b && b.Hit(r, out float d) && (best == null || d < best)) best = d;
            return best;
        }

        void Update()
        {
            var input = play ? play.input : null;
            if (input && input.OnDevice) { Touch(input.Left); Touch(input.Right); }   // 头显上：近处的按钮可以直接用食指点
            UIButton hit = null; float bd = float.MaxValue;
            if (!Modal && Time.frameCount - extFrame <= 1) hit = extBtn;   // 游戏中：用 SijiPlay 统一算出的目标
            else if (input)
            {
                // 眼动视线优先，视线未命中按钮时再用手指指向兜底，防止无形肩膀射线盲抢焦点（且消除每帧 new[]）
                for (int bi = 0; bi < buttons.Count; bi++)
                {
                    var b = buttons[bi];
                    if (b && b.gameObject.activeInHierarchy && b.Hit(input.Gaze, out float d) && d < bd) { bd = d; hit = b; }
                }
                if (!hit)
                    for (int hi = 0; hi < 2; hi++)
                    {
                        var hs = hi == 0 ? input.Right : input.Left;
                        var hr = play.HandRay(hs); if (!hr.HasValue) continue;
                        for (int bi = 0; bi < buttons.Count; bi++)
                        {
                            var b = buttons[bi];
                            if (b && b.gameObject.activeInHierarchy && b.Hit(hr.Value, out float d) && d < bd) { bd = d; hit = b; }
                        }
                    }
            }
            var touched = TouchedButton(); if (touched) hit = touched;   // 食指正贴着的按钮优先亮（亮哪个按哪个）
            var ct = Toys; if (ct && ct.Holding) hit = null;   // 正拿着玩具：不选按钮
            if (hit != hovered) { if (hovered) hovered.hovered = false; hovered = hit; if (hovered) hovered.hovered = true; hoverT = 0; }
            hoverT += Time.unscaledDeltaTime;
            if (ct) ct.UpdateHover(hit == null && input ? input.Gaze : (Ray?)null);   // 视线在按钮上时按钮优先
            float dt = Time.deltaTime;
            TickEnding(Time.unscaledDeltaTime);
            if (quitArm > 0) { quitArm -= Time.unscaledDeltaTime; if (quitArm <= 0 && quitBtn && quitBtn.label) quitBtn.label.text = Loc.T("退出"); }
            UpdateFollow(dt);
            RefreshHud();
            ApplyCamLight();
            // 手柄模式切态温和提示（持续 >1.8s 且当前无 Toast 时提示放下手柄）
            if (input && input.OnDevice && input.IsControllerMode)
            {
                ctrlHintT += Time.unscaledDeltaTime;
                if (ctrlHintT >= 1.8f && toastT <= 0f)
                {
                    ctrlHintT = -4f;
                    Toast(Loc.En ? "Set down controllers and raise both hands" : "请放下手柄，抬起双手操作", null);
                }
            }
            else ctrlHintT = 0f;
            if (hintT > 0) { hintT -= dt; if (hintT <= 0) hint.gameObject.SetActive(false); }
            HintShowing = hint && hint.gameObject.activeInHierarchy;
            if (toastT > 0) { toastT -= dt; toast.localScale = Vector3.one * Mathf.Min(1, toastT * 3); if (toastT <= 0) toast.gameObject.SetActive(false); }
            if (winDelay > 0) { winDelay -= dt; if (winDelay <= 0) OpenWin(); }
            if (hud) hud.gameObject.SetActive(!Modal);
            if (play.dial) play.dial.gameObject.SetActive(endingT < 0 && !(ending && ending.gameObject.activeSelf) && !(howto && howto.gameObject.activeSelf) && !(menu && menu.gameObject.activeSelf) && !(settings && settings.gameObject.activeSelf) && !(cover && cover.gameObject.activeSelf) && !(pause && pause.gameObject.activeSelf));
#if UNITY_EDITOR
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame) { if (pause && pause.gameObject.activeSelf) ClosePause(); else if (!Modal) OpenPause(); }   // 编辑器：M 暂停 / 继续
            if (kb != null && kb.uKey.wasPressedThisFrame) { unlockAll = !unlockAll; if (menu && menu.gameObject.activeSelf) OpenMenu(); }   // 开发用：编辑器里按 U 临时全部解锁
            if (kb != null && kb.lKey.wasPressedThisFrame) SijiSettings.SetLang(Loc.En ? Lang.Zh : Lang.En);   // 开发用：切语言
#endif
        }
        float ctrlHintT;
        readonly List<Transform> followKeysTmp = new List<Transform>(8);
        string lastHudTitleKey;

        // ───────── 事件 ─────────
        void OnEvent(SimEvent e)
        {
            var lv = CurLevel; if (lv == null) return;
            if (e.Type == "berry" && save.Take(lv.Id, e.Id)) { save.Save(); Toast(Loc.T("拿到一颗浆果！"), play.level.Hog ? play.level.Hog.transform.position + Vector3.up * 0.1f : (Vector3?)null); }
            if (e.Type == "geeseMissed") Toast(Loc.T("大雁飞过去了，等栗子站上栖木再换秋天"), null);
            if (e.Type == "win") winDelay = 1.8f;
            // 点了但这个季节不行：在机关旁边说清楚为什么（只有一个小 ✕ 很容易以为“点了没反应”）
            if (e.Type == "nope")
            {
                var v = play.level.Gates.Find(x => x.G.Gi == e.Gi);
                Toast(Loc.T(NopeText(e.Why)), v != null ? v.Center() + Vector3.up * 0.08f * play.level.transform.lossyScale.y : (Vector3?)null);
            }
        }

        static string NopeText(string why) => why switch
        {
            "frozen" => "冬天地冻住了，鼹鼠挖不动",
            "riverIce" => "冬天河面结冰了，木头推不动，直接从冰上走",
            "flood" => "春天发大水，木头会被冲走，夏天或秋天再推",
            "notSpring" => "蒲公英要春天才有绒球",
            "budClosed" => "花苞要春天才拉得开",
            "noMush" => "这个季节没有大蘑菇",
            "noSnow" => "要冬天才有雪球",
            "asleep" => "乌龟缩着头在冬眠，春天、夏天才醒",
            "noVine" => "夏天才有长长的藤",
            _ => "这个季节不行，换个季节试试",
        };

        // ───────── 面板摆放：玩家正前方 ─────────
        // 面板摆放：头部追踪就绪后才摆（刚启动时头显位置还没上来，会摆到脚下、背对玩家）；
        // 之后“懒跟随”——面板偏出视线、高度或距离差得多时，平滑挪回玩家正前方，始终正面朝玩家。
        readonly Dictionary<Transform, (float dist, float down, bool placed, bool moving)> follow = new Dictionary<Transform, (float, float, bool, bool)>();

        bool HeadReady
        {
            get
            {
                var head = Head; if (!head) return false;
                float floor = play && play.input && play.input.trackingOrigin ? play.input.trackingOrigin.position.y : 0;
                return head.position.y - floor > 0.5f;   // 追踪没上来时头在原点（地面高度）
            }
        }

        (Vector3 pos, Quaternion rot) FrontPose(float dist, float down)
        {
            var head = Head;
            var f = head.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
            var pos = head.position + f * dist - Vector3.up * down;
            return (pos, Quaternion.LookRotation(pos - head.position, Vector3.up));
        }

        void PlaceInFront(Transform p, float dist, float down, bool lazyFollow = true)
        {
            if (!Head) return;
            bool ready = HeadReady;
            if (ready) { var (pos, rot) = FrontPose(dist, down); p.position = pos; p.rotation = rot; }
            else p.position = new Vector3(0, -50, 0);   // 追踪就绪前先藏到视野外，就绪后再出现在正前方
            if (lazyFollow) follow[p] = (dist, down, ready, false);
        }

        void UpdateFollow(float dt)
        {
            if (!Head || follow.Count == 0) return;
            bool ready = HeadReady;
            followKeysTmp.Clear();
            foreach (var k in follow.Keys) followKeysTmp.Add(k);
            for (int ki = 0; ki < followKeysTmp.Count; ki++)
            {
                var p = followKeysTmp[ki];
                if (!p) { follow.Remove(p); continue; }
                if (!p.gameObject.activeInHierarchy || !ready) continue;
                var (dist, down, placed, moving) = follow[p];
                var (pos, rot) = FrontPose(dist, down);
                if (!placed) { p.position = pos; p.rotation = rot; follow[p] = (dist, down, true, false); continue; }
                var head = Head.position;
                var toP = p.position - head; float flatDist = new Vector2(toP.x, toP.z).magnitude;
                var f = Head.forward; f.y = 0; toP.y = 0;
                float ang = f.sqrMagnitude > 1e-4f && toP.sqrMagnitude > 1e-4f ? Vector3.Angle(f, toP) : 0;
                if (!moving && (ang > 42 || Mathf.Abs(p.position.y - pos.y) > 0.25f || Mathf.Abs(flatDist - dist) > 0.35f)) moving = true;
                if (moving)
                {
                    float k = 1 - Mathf.Exp(-dt * 4);
                    p.position = Vector3.Lerp(p.position, pos, k); p.rotation = Quaternion.Slerp(p.rotation, rot, k);
                    if (Vector3.Distance(p.position, pos) < 0.01f && Quaternion.Angle(p.rotation, rot) < 2) moving = false;
                }
                follow[p] = (dist, down, true, moving);
            }
        }

        /// <summary>给别的界面组件（新手引导）建按钮：登记进按钮列表才能被视线 / 手点到。</summary>
        public UIButton AddButton(Transform parent, string id, string label, Vector3 pos, float w, float h, string color, System.Action act, float textH = 0) => Btn(parent, id, label, pos, w, h, color, act, textH);

        UIButton Btn(Transform parent, string id, string label, Vector3 pos, float w, float h, string color, System.Action act, float textH = 0, float puff = 0.18f, float stitchIn = 0.13f)
        {
            var b = UIKit.Button(parent, id, label, pos, w, h, color, act, textH, puff, stitchIn);
            buttons.Add(b);
            return b;
        }

        // ───────── 选关菜单 ─────────
        public void OpenMenu()
        {
            ClearEnding();
            if (howto) howto.gameObject.SetActive(false);
            ShowLevel(false);   // 选关界面里不出现游戏场景
            if (cover) cover.gameObject.SetActive(false);
            if (pause) pause.gameObject.SetActive(false);
            if (menu) { buttons.RemoveAll(b => b && b.transform.IsChildOf(menu)); Destroy(menu.gameObject); }
            if (win) win.gameObject.SetActive(false);
            hint.gameObject.SetActive(false);
            if (settings) settings.gameObject.SetActive(false);
            menu = new GameObject("Menu").transform; menu.SetParent(transform, false);
            float W = 0.82f, H = 0.54f;
            UIKit.Board(menu, "Board", Vector3.zero, W, H, 0.03f, 0.012f);
            UIKit.Text(menu, Loc.T("刺猬的四季"), new Vector3(0, H / 2 - 0.085f, -0.013f), 0.05f, fit: 0.44f);
            UIKit.Text(menu, Loc.T("竖起大拇指转手腕换季节，帮小刺猬栗子回家"), new Vector3(0, H / 2 - 0.128f, -0.013f), 0.019f, color: UIKit.Hex("#8a5a36"), fit: 0.56f);
            Btn(menu, "back", Loc.T("返回"), new Vector3(-W / 2 + 0.1f, H / 2 - 0.078f, -0.012f), 0.11f, 0.042f, "#97b274", () => { menu.gameObject.SetActive(false); OpenCover(); }, 0.016f);
            Btn(menu, "settings", Loc.T("设置"), new Vector3(W / 2 - 0.1f, H / 2 - 0.078f, -0.012f), 0.11f, 0.042f, "#b88d63", () => OpenSettings("menu"), 0.016f);
            for (int ch = 1; ch <= 4; ch++)
            {
                float y = H / 2 - 0.19f - (ch - 1) * 0.078f;
                UIKit.Text(menu, Loc.T(Chapter[ch - 1]), new Vector3(-0.3f, y, -0.013f), 0.017f, TextAlignmentOptions.Center, Loc.En ? 0.1f : 0);
                int col = 0;
                for (int i = 0; i < Levels.All.Length; i++)
                {
                    var lv = Levels.All[i]; if (lv.Chapter != ch) continue;
                    int li = i;
                    bool open = unlockAll || i == 0 || save.Stars(Levels.All[i - 1].Id) >= 1;
                    int st = save.Stars(lv.Id);
                    float x = -0.195f + col * 0.098f;
                    var b = Btn(menu, "lv" + i, "", new Vector3(x, y, -0.012f), 0.088f, 0.068f, st >= 1 ? "#f6e3b5" : "#f8eedc", () => StartLevel(li), 0, 0.08f, 0.07f);
                    b.interactable = open;
                    UIKit.Text(b.transform, lv.Id, new Vector3(0, 0.0195f, -0.009f), 0.0148f);
                    UIKit.Text(b.transform, Loc.T(lv.Name), new Vector3(0, 0.0012f, -0.009f), !Loc.En && lv.Name.Length > 4 ? 0.0125f : 0.0145f, fit: 0.08f);
                    if (open) for (int k = 0; k < 3; k++) UIKit.Star(b.transform, new Vector3((k - 1) * 0.017f, -0.0185f, -0.0075f), 0.0072f, st > k);
                    else UIKit.Lock(b.transform, new Vector3(0, -0.018f, -0.0085f), 0.014f);   // 锁住的关：一把缝上去的毛毡小锁，不显示星星
                    col++;
                }
            }
            menu.gameObject.SetActive(true);
            PlaceInFront(menu, 0.85f, 0.22f);
            SijiAudio.I?.MenuMusic();
            SijiAudio.I?.Play("panel");
        }

        /// <summary>封面打开时隐藏整个关卡场景，离开封面再显示。</summary>
        void ShowLevel(bool on) { if (play && play.level && play.level.gameObject.activeSelf != on) play.level.gameObject.SetActive(on); }

        public void StartLevel(int i)
        {
            ClearEnding();
            if (howto) howto.gameObject.SetActive(false);
            if (cover) cover.gameObject.SetActive(false);
            ShowLevel(true);
            if (settings) settings.gameObject.SetActive(false);
            if (menu) menu.gameObject.SetActive(false);
            if (win) win.gameObject.SetActive(false);
            if (pause) pause.gameObject.SetActive(false);
            play.LoadLevel(i);
            play.level.MarkTaken(save.TakenIn(Levels.All[i].Id));
            hintsUsed = 0; lastTurns = -1; winDelay = -1;
            var lv = Levels.All[i];
            SijiAudio.I?.LevelMusic(lv.Chapter);
            if (!(i == 0 && SijiTutorial.Pending)) ShowHint(Loc.T("小提示"), Loc.T(lv.Tip), null, 7);   // 第一关有新手引导时不弹小提示
        }

        // ───────── HUD：仪表台——转盘居中，左边信息木牌，右边 2×2 按钮（都在浮岛下面，低头一瞥就看到，不用侧头）─────────
        void BuildHud()
        {
            hud = new GameObject("HUD").transform;
            hud.SetParent(play.dial.transform, false);
            hud.localPosition = Vector3.zero;
            // 左：信息木牌（关卡名 / 换季次数 + 星级 / 果袋）
            float W = 0.17f, H = 0.1f, gap = 0.022f;
            var info = new GameObject("Info").transform; info.SetParent(hud, false);
            info.localPosition = new Vector3(-(SeasonDial.R + gap + W / 2), 0.004f, 0);
            UIKit.Board(info, "Board", Vector3.zero, W, H, 0.012f, 0.006f);
            float z = -0.0068f;
            // 字号按头显里至少约 1.5° 视角定（0.55 米外 ≥ 1.45 厘米）
            hudTitle = UIKit.Text(info, "", new Vector3(0, 0.029f, z), 0.0158f, fit: W - 0.03f);
            hudTurns = UIKit.Text(info, "", new Vector3(-0.03f, 0.0f, z), 0.0148f, fit: 0.08f);
            for (int k = 0; k < 3; k++) hudStars[k] = UIKit.Star(info, new Vector3(0.024f + k * 0.02f, 0.0005f, z + 0.001f), 0.0086f, false);
            UIKit.BerryIcon(info, new Vector3(-0.014f, -0.029f, z + 0.001f), 0.019f);
            hudPouch = UIKit.Text(info, "", new Vector3(0.01f, -0.029f, z), 0.0148f);
            // 右：2×2 毛毡小枕头按钮（看着按钮捏一下）
            float bw = 0.058f, bh = 0.038f, bz = -0.002f, bt = 0.0145f;
            // 重来：要捏两次（第一次变成“再捏重来”，2.5 秒内再捏才真的重来），免得视线扫过时误按丢了一整关
            hudBtns.Add(restartBtn = Btn(hud, "restart", Loc.T("重来"), new Vector3(0, 0, bz), bw, bh, "#e98a4f", () =>
            {
                if (CurLevel == null) return;
                if (restartArm > 0) { restartArm = 0; StartLevel(play.level.levelIndex); }
                else { restartArm = 2.5f; restartBtn.label.text = Loc.T("再捏重来"); }
            }, bt));
            hudBtns.Add(undoBtn = Btn(hud, "undo", Loc.T("退一步"), new Vector3(0, 0, bz), bw, bh, "#f0c9a0", () => play.Undo(), bt));   // 撤回上一次换季（不计换季次数）
            hudBtns.Add(Btn(hud, "hint", Loc.T("提示"), new Vector3(0, 0, bz), bw, bh, "#f6d873", Hint, bt));
            hudBtns.Add(jarBtn = Btn(hud, "jar", Loc.T("罩子"), new Vector3(0, 0, bz), bw, bh, "#93b8df", () => { play.holdingJar = !play.holdingJar; }, bt));
            hudBtns.Add(ffBtn = Btn(hud, "ff", Loc.T("快进"), new Vector3(0, 0, bz), bw, bh, "#a9d6c2", () => play.SetFast(!play.Fast), bt));   // 等刺猬走路时 2 倍速
            hudBtns.Add(Btn(hud, "pause", Loc.T("暂停"), new Vector3(0, 0, bz), bw, bh, "#97b274", OpenPause, bt));
            LayoutHudButtons();
            // 转盘正下方的拖动把手：看着它捏住、移动手，整组界面（转盘 + 木牌 + 按钮 + 提示卡）跟着走，松手记住位置
            GripMorph.Attach(Btn(hud, "grip", Loc.T("拖动"), new Vector3(0, -(SeasonDial.R + 0.026f), bz), 0.08f, 0.03f, "#c9ad86", null, 0.014f));   // 平时是小球，看着才展开

        }

        /// <summary>HUD 按钮在转盘右边每行 3 个（这关没有罩子时罩子按钮藏起来，最后一行靠左对齐）。</summary>
        void LayoutHudButtons()
        {
            var on = hudBtns.FindAll(b => b.gameObject.activeSelf);
            const int C = 3;
            float sx = 0.074f, sy = 0.056f, x0 = SeasonDial.R + 0.022f + 0.03f;   // 按钮之间横 16mm、竖 18mm 的空
            int rows = (on.Count + C - 1) / C;
            for (int i = 0; i < on.Count; i++)
            {
                int row = i / C, col = i % C;
                float x = x0 + col * sx, y = ((rows - 1) * 0.5f - row) * sy;
                on[i].transform.localPosition = new Vector3(x, y, on[i].transform.localPosition.z);
            }
        }

        void RefreshHud()
        {
            var sim = play.Sim; if (sim == null || !hud) return;
            var lv = sim.Level;
            // 仅在关卡或语言变化时更新标题文字，消除每帧字符串拼接 GC
            if (!ReferenceEquals(lastHudTitleKey, lv.Id))
            {
                lastHudTitleKey = lv.Id;
                hudTitle.text = lv.Id + "  " + Loc.T(lv.Name);
            }
            if (save.pouch != lastPouch) { hudPouch.text = "×" + save.pouch; lastPouch = save.pouch; }
            pouchBump = Mathf.MoveTowards(pouchBump, 0, Time.unscaledDeltaTime * 3);
            hudPouch.transform.localScale = Vector3.one * (1 + 0.5f * Mathf.Sin(pouchBump * Mathf.PI));
            if (sim.Turns != lastTurns)
            {
                lastTurns = sim.Turns;
                hudTurns.text = Loc.F("换季 {0}", sim.Turns);
                int slack = Sim.StarSlack(sim.Par);
                int can = sim.Turns <= sim.Par ? 3 : sim.Turns <= sim.Par + slack ? 2 : 1;   // 现在到家能拿几星
                for (int k = 0; k < 3; k++) UIKit.SetStar(hudStars[k], k < can);
            }
            if (jarBtn.gameObject.activeSelf != lv.Jars > 0) { jarBtn.gameObject.SetActive(lv.Jars > 0); LayoutHudButtons(); }
            if (restartArm > 0) { restartArm -= Time.unscaledDeltaTime; if (restartArm <= 0 && restartBtn) restartBtn.label.text = Loc.T("重来"); }
            if (undoBtn && undoBtn.interactable != play.CanUndo) undoBtn.interactable = play.CanUndo;
            if (ffBtn && ffBtn.label) { string t = Loc.T(play.Fast ? "正常" : "快进"); if (ffBtn.label.text != t) ffBtn.label.text = t; }
            if (islandBtn && play.space && islandBtn.label) { string t = Loc.T(play.space.Mini ? "大岛" : "小岛"); if (islandBtn.label.text != t) islandBtn.label.text = t; }
            if (play.holdingJar != lastHolding) { lastHolding = play.holdingJar; jarBtn.label.text = Loc.T(play.holdingJar ? "放下" : "罩子"); }
        }

        // ───────── 提示 ─────────
        const float HintW = 0.3f;
        Transform hintBoard;
        UIButton islandBtn, restartBtn, undoBtn, ffBtn, quitBtn; float restartArm, quitArm, pouchBump;
        const string KeyBerryTold = "siji.berry.told.v1";
        void HookBerries()
        {
            BerryView.FlyTo = () => hud && hud.gameObject.activeInHierarchy && hudPouch ? hudPouch.transform.position : (Vector3?)null;
            BerryView.Arrived = () =>
            {
                pouchBump = 1;
                if (PlayerPrefs.GetInt(KeyBerryTold, 0) == 0) { PlayerPrefs.SetInt(KeyBerryTold, 1); PlayerPrefs.Save(); Toast(Loc.T("捡到一颗浆果！攒在果袋里，卡住时捏「提示」用它换提示"), null); }
            };
        }
        /// <summary>退出游戏：要连捏两次（第一次变成“再捏退出”，2.5 秒内再捏才退出），免得视线扫过时误退。</summary>
        void QuitPressed()
        {
            if (quitArm > 0) { quitArm = 0; Application.Quit(); return; }
            quitArm = 2.5f; if (quitBtn && quitBtn.label) quitBtn.label.text = Loc.T("再捏退出");
        }
        /// <summary>提示卡正开着（新手引导卡这时先让开，两张卡都挂在同一处）。</summary>
        public bool HintShowing { get; private set; }

        void BuildHint()
        {
            hint = new GameObject("Hint").transform;
            hint.SetParent(play.dial.CardAnchor, false);   // 平视略低的正前方（浮岛上方）
            hintTitle = UIKit.Text(hint, "", Vector3.zero, 0.019f);
            hintChips = new GameObject("Chips").transform; hintChips.SetParent(hint, false);
            hintText = UIKit.Text(hint, "", Vector3.zero, 0.0158f, TextAlignmentOptions.Center, HintW - 0.045f);
            hint.gameObject.SetActive(false);
        }

        /// <summary>提示卡：高度跟着内容走（标题 + 季节/手势小徽章 + 几行字），挂在平视略低的正前方。</summary>
        void ShowHint(string title, string text, string[] chips, float seconds)
        {
            hint.gameObject.SetActive(true);
            hintTitle.text = title;
            hintText.text = text;
            hintText.ForceMeshUpdate();
            bool hasChips = chips != null && chips.Length > 0;
            float textH = Mathf.Max(0.014f, hintText.textBounds.size.y + 0.002f), chipH = hasChips ? 0.036f : 0;   // 按实际排出来的高度
            float H = 0.026f + 0.022f + chipH + textH + 0.022f;
            if (hintBoard) Destroy(hintBoard.gameObject);
            hintBoard = UIKit.Board(hint, "Board", Vector3.zero, HintW, H, 0.014f, 0.006f);
            hint.localPosition = Vector3.zero;
            float y = H / 2 - 0.03f, z = -0.0068f;
            hintTitle.transform.localPosition = new Vector3(0, y, z);
            y -= 0.011f + (hasChips ? chipH * 0.5f + 0.004f : 0);
            hintChips.localPosition = new Vector3(0, y, z);
            y -= hasChips ? chipH * 0.5f + 0.002f : 0;
            hintText.rectTransform.sizeDelta = new Vector2(HintW - 0.045f, textH + 0.004f);
            hintText.transform.localPosition = new Vector3(0, y - textH * 0.5f - 0.004f, z);
            for (int i = hintChips.childCount - 1; i >= 0; i--) Destroy(hintChips.GetChild(i).gameObject);
            if (hasChips)
            {
                float d = 0.026f, x0 = -(chips.Length - 1) * (d + 0.008f) * 0.5f;
                for (int i = 0; i < chips.Length; i++)
                {
                    var p = new Vector3(x0 + i * (d + 0.008f), 0, 0);
                    if (chips[i].StartsWith("s:"))
                    {
                        var se = chips[i].Substring(2) switch { "spring" => Season.Spring, "summer" => Season.Summer, "autumn" => Season.Autumn, _ => Season.Winter };
                        UIKit.SeasonChip(hintChips, p, se, d, play.dial.transform);
                    }
                    else UIKit.HandChip(hintChips, p, d);
                }
            }
            hintT = seconds;
        }

        public void Hint()
        {
            var sim = play.Sim; if (sim == null || sim.Won) return;
            int gi = sim.Block()?.Gi ?? sim.Hog.Next;
            var g = sim.GateAt(gi); if (g == null) return;
            var h = Levels.HintFor(g);
            if (save.pouch <= 0) { ShowHint(Loc.T("果袋空了"), Loc.T("路上捡浆果换提示"), null, 6); SijiAudio.I?.Play("nope"); return; }
            save.pouch--; save.Save(); hintsUsed++;
            ShowHint(Loc.T("提示"), h.Short, h.Chips, 10);   // 图标 + 一句短话（字少）
            SijiAudio.I?.Play("hint");
        }

        // ───────── 小提示条 ─────────
        void BuildToast()
        {
            toast = new GameObject("Toast").transform; toast.SetParent(transform, false);
            var pad = new GameObject("Pad").transform; pad.SetParent(toast, false);
            pad.gameObject.AddComponent<MeshFilter>().sharedMesh = UIShapes.Pillow(0.2f, 0.034f, 0.006f, 1);
            var r = pad.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = FeltLibrary.Get("UIFelt");
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", UIKit.Hex("#5a4232")); r.SetPropertyBlock(mpb);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float ex = UIShapes.CornerEx(1);
            UIKit.Stitches(pad, UIShapes.SuperEllipse(0.2f - 0.009f, 0.034f - 0.009f, ex, 96), p => UIShapes.PillowZ(p, 0.2f, 0.034f, 0.006f, ex), 0.0042f, 0.0026f, 0.0008f, UIKit.Hex("#e8d3b4"));
            toastText = UIKit.Text(toast, "", new Vector3(0, 0, -0.008f), 0.015f, color: UIKit.Cream);
            toast.gameObject.SetActive(false);
        }

        /// <summary>按文字实际排出来的大小重做提示条的毛毡底：一行放得下就一行（最宽 0.34 米），放不下就换行、条子变高。</summary>
        void FitToast(string text)
        {
            var tf = toastText.GetComponent<TextFit>(); if (tf) Destroy(tf);
            toastText.fontSize = 0.015f / UIKit.TextUnit;
            float one = toastText.GetPreferredValues(text).x;
            float tw = Mathf.Clamp(one + 0.004f, 0.06f, 0.34f);
            toastText.textWrappingMode = TMPro.TextWrappingModes.Normal;
            float th = toastText.GetPreferredValues(text, tw, 1).y;
            toastText.rectTransform.sizeDelta = new Vector2(tw, th + 0.002f);
            float W = tw + 0.03f, H = Mathf.Max(0.034f, th + 0.018f);
            var pad = toast.Find("Pad");
            if (pad)
            {
                pad.GetComponent<MeshFilter>().sharedMesh = UIShapes.Pillow(W, H, 0.006f, 1);
                var st = pad.Find("Stitches"); if (st) Destroy(st.gameObject);
                float ex = UIShapes.CornerEx(1);
                UIKit.Stitches(pad, UIShapes.SuperEllipse(W - 0.009f, H - 0.009f, ex, 96), p => UIShapes.PillowZ(p, W, H, 0.006f, ex), 0.0042f, 0.0026f, 0.0008f, UIKit.Hex("#e8d3b4"));
            }
        }

        public void Toast(string text, Vector3? at)
        {
            toastText.text = text;
            FitToast(text);
            toast.gameObject.SetActive(true);
            var head = Head;
            if (at.HasValue && head) { toast.position = at.Value; toast.rotation = Quaternion.LookRotation(toast.position - head.position, Vector3.up); }
            else PlaceInFront(toast, 0.6f, 0.05f, false);
            toastT = 2.4f;
            SijiAudio.I?.Play("toast");
        }

        // ───────── 暂停：逻辑停下；继续 / 设置 / 回到封面 ─────────
        public void OpenPause()
        {
            if (play.Sim == null || play.Sim.Won) return;
            if (howto) howto.gameObject.SetActive(false);
            if (play.Fast) play.SetFast(false);
            if (pause) { buttons.RemoveAll(b => b && b.transform.IsChildOf(pause)); Destroy(pause.gameObject); }
            hint.gameObject.SetActive(false);
            play.level.runSim = false;
            play.holdingJar = false;
            pause = new GameObject("Pause").transform; pause.SetParent(transform, false);
            float W = 0.42f, H = 0.42f, z = -0.013f;
            UIKit.Board(pause, "Board", new Vector3(0, -0.04f, 0), W, H, 0.026f, 0.012f);
            H = 0.34f;   // 上面几行的排版沿用原来的高度，板子往下加长放视野开关
            UIKit.Text(pause, Loc.T("暂停"), new Vector3(0, H / 2 - 0.06f, z), 0.034f, fit: W - 0.1f);
            if (CurLevel != null) UIKit.Text(pause, CurLevel.Id + "  " + Loc.T(CurLevel.Name), new Vector3(0, H / 2 - 0.1f, z), 0.0145f, color: UIKit.Hex("#8a5a36"), fit: W - 0.1f);
            Btn(pause, "resume", Loc.T("继续"), new Vector3(0, -0.005f, -0.012f), 0.17f, 0.052f, "#e98a4f", ClosePause, 0.02f);
            Btn(pause, "psettings", Loc.T("设置"), new Vector3(-0.118f, -0.08f, -0.012f), 0.11f, 0.044f, "#b88d63", () => OpenSettings("pause"), 0.016f);
            Btn(pause, "phowto", Loc.T("玩法"), new Vector3(0, -0.08f, -0.012f), 0.11f, 0.044f, "#e6b85c", () => OpenHowTo("pause"), 0.016f);
            Btn(pause, "pcover", Loc.T("回到封面"), new Vector3(0.118f, -0.08f, -0.012f), 0.11f, 0.044f, "#97b274", OpenCover, 0.016f);
            // 视野：小岛模式（整座浮岛缩成面前的小沙盘）/ 自动跟随（浮岛转着让刺猬一直在面前）
            var sp = play.space;
            if (sp)
            {
                Btn(pause, "pfollow", Loc.T(sp.Follow ? "自动跟随：开" : "自动跟随：关"), new Vector3(0, -0.155f, -0.012f), 0.16f, 0.044f, sp.Follow ? "#93b8df" : "#f8eedc", () => { sp.SetFollow(!sp.Follow); OpenPause(); }, 0.0145f);
            }
            pause.gameObject.SetActive(true);
            UIKit.CamLight(pause); SetLayer(pause); litUi = -1; litDial = -1; // 强制刷新层级与相机光照，防止切换按钮后重建面板失层穿模
            PlaceInFront(pause, 0.62f, 0.1f);
            SijiAudio.I?.Play("panel");
        }

        void ClosePause()
        {
            if (pause) pause.gameObject.SetActive(false);
            if (play && play.level) play.level.runSim = true;
        }

        // ───────── 设置：语言 / 音乐 / 音效 ─────────
        Lang builtLang;

        /// <summary>玩法介绍：一行一个操作（左边毛毡图标、右边一句话），和第一关新手引导教的一模一样。</summary>
        public void OpenHowTo(string from)
        {
            howtoFrom = from;
            if (menu) menu.gameObject.SetActive(false);
            if (pause) pause.gameObject.SetActive(false);
            if (cover) cover.gameObject.SetActive(false);
            if (howto) { buttons.RemoveAll(b => b && b.transform.IsChildOf(howto)); Destroy(howto.gameObject); }
            howto = new GameObject("HowTo").transform; howto.SetParent(transform, false);
            // 版式：标题 + 2 列 × 3 行的小卡片（每张卡：上面一枚手绘毛毡贴纸，下面一两行字），字只在自己的卡里排、超宽自动缩小，不会压到别的
            float W = Loc.En ? 0.74f : 0.66f, H = 0.64f, z = -0.013f;   // 英文字长：板子和卡片都放宽一点，字号就不用压得太小
            UIKit.Board(howto, "Board", Vector3.zero, W, H, 0.03f, 0.012f);
            UIKit.Text(howto, Loc.T("怎么玩"), new Vector3(0, H / 2 - 0.072f, z), 0.032f, fit: W - 0.1f);
            float cw = Loc.En ? 0.29f : 0.25f, ch = 0.122f, gx = 0.016f, gy = 0.012f, top = H / 2 - 0.112f;   // 卡片离缝线留足边
            var items = new (string icon, string text, System.Func<Vector3, Transform> fallback)[]
            {
                ("hog", "栗子会自己走回家\n你帮它把路变通", p => UIKit.HogBadge(howto, p, 0.06f)),
                ("turnR", "竖起大拇指\n手腕往右转：下一季", p => UIKit.TurnChip(howto, p, 0.06f, 1)),
                ("turnL", "竖起大拇指\n手腕往左转：上一季", p => UIKit.TurnChip(howto, p, 0.06f, -1)),
                ("pinch", "看着亮起的交互点\n捏一下手指", p => UIKit.HandChip(howto, p, 0.06f)),
                ("spin", "看着浮岛下方的小球\n捏住：浮岛往那边转", p => UIKit.ArrowChip(howto, p, 0.06f)),
                ("move", "捏住面板下的把手\n拖到舒服的位置", p => UIKit.MoveChip(howto, p, 0.06f)),
            };
            var line1 = new List<TMPro.TextMeshPro>(); var line2 = new List<TMPro.TextMeshPro>();
            for (int i = 0; i < items.Length; i++)
            {
                int col = i % 2, row = i / 2;
                var cc = new Vector3((col == 0 ? -1 : 1) * (cw / 2 + gx / 2), top - ch / 2 - row * (ch + gy), z + 0.002f);
                var card = new GameObject("Card" + i).transform; card.SetParent(howto, false); card.localPosition = cc;
                var cardPad = new GameObject("Pad").transform; cardPad.SetParent(card, false);
                cardPad.gameObject.AddComponent<MeshFilter>().sharedMesh = UIShapes.Pillow(cw, ch, 0.004f, 0.5f);
                var cr = cardPad.gameObject.AddComponent<MeshRenderer>(); cr.sharedMaterial = FeltLibrary.Get("UIFelt"); cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var cm = new MaterialPropertyBlock(); cm.SetColor("_Color", UIKit.Hex(i % 2 == 0 ? "#f7ecd6" : "#f3e5cb")); cr.SetPropertyBlock(cm);
                var ip = new Vector3(-cw / 2 + 0.052f, 0, -0.006f);
                if (!UIKit.Sticker(card, items[i].icon, ip, 0.08f)) items[i].fallback(cc + ip);
                var lines = Loc.T(items[i].text).Split('\n');
                float tx = -cw / 2 + 0.1f, tw = cw / 2 - tx - 0.012f;
                for (int k = 0; k < lines.Length; k++)
                {
                    float ly = lines.Length == 1 ? 0 : (k == 0 ? 0.017f : -0.017f);
                    var tmp = UIKit.Text(card, lines[k], new Vector3(tx + tw / 2, ly, -0.008f), k == 0 ? 0.0155f : 0.0142f, TMPro.TextAlignmentOptions.Left, color: k == 0 ? UIKit.Hex("#4a3426") : UIKit.Hex("#7a5236"), fit: tw);
                    (k == 0 ? line1 : line2).Add(tmp);
                }
            }
            // 统一字号：英文长短差很多，各自缩放会一行大一行小；同一层级都取最小的那个，第二行再比第一行小一点
            float f1 = float.MaxValue, f2 = float.MaxValue;
            foreach (var t in line1) f1 = Mathf.Min(f1, t.fontSize);
            foreach (var t in line2) f2 = Mathf.Min(f2, t.fontSize);
            f2 = Mathf.Min(f2, f1 * 0.92f);
            foreach (var t in line1) { var tf = t.GetComponent<TextFit>(); if (tf) Destroy(tf); t.fontSize = f1; }
            foreach (var t in line2) { var tf = t.GetComponent<TextFit>(); if (tf) Destroy(tf); t.fontSize = f2; }
            Btn(howto, "howtoPlay", Loc.T("边玩边学"), new Vector3(-0.08f, -H / 2 + 0.07f, -0.012f), 0.15f, 0.046f, "#e98a4f", () => { if (howto) howto.gameObject.SetActive(false); SijiTutorial.Replay = true; StartLevel(0); }, 0.018f);
            Btn(howto, "howtoClose", Loc.T("知道了"), new Vector3(0.09f, -H / 2 + 0.07f, -0.012f), 0.12f, 0.04f, "#97b274", CloseHowTo, 0.016f);
            UIKit.CamLight(howto); SetLayer(howto);
            PlaceInFront(howto, 0.7f, 0.12f);
            howto.gameObject.SetActive(true);
            SijiAudio.I?.Play("panel");
        }

        void CloseHowTo()
        {
            if (howto) howto.gameObject.SetActive(false);
            if (howtoFrom == "pause") OpenPause(); else OpenCover();
        }

        public void OpenSettings(string from)
        {
            if (howto) howto.gameObject.SetActive(false);
            settingsFrom = from;
            if (menu) menu.gameObject.SetActive(false);
            if (pause) pause.gameObject.SetActive(false);
            if (cover) cover.gameObject.SetActive(false);
            if (settings) { buttons.RemoveAll(b => b && b.transform.IsChildOf(settings)); Destroy(settings.gameObject); settings = null; }
            BuildSettings();
            PlaceInFront(settings, 0.7f, 0.16f);
            settings.gameObject.SetActive(true);
            SijiAudio.I?.Play("panel");
        }

        void CloseSettings()
        {
            if (settings) settings.gameObject.SetActive(false);
            if (settingsFrom == "menu") OpenMenu();
            else if (settingsFrom == "pause") OpenPause();
            else OpenCover();
        }

        void BuildSettings()
        {
            bool had = settings; Vector3 pos = had ? settings.position : Vector3.zero; Quaternion rot = had ? settings.rotation : Quaternion.identity;
            if (had) { buttons.RemoveAll(b => b && b.transform.IsChildOf(settings)); Destroy(settings.gameObject); }
            settings = new GameObject("Settings").transform; settings.SetParent(transform, false);
            if (had) { settings.position = pos; settings.rotation = rot; }
            float W = 0.44f, H = 0.38f, z = -0.013f, lx = -0.12f;
            UIKit.Board(settings, "Board", Vector3.zero, W, H, 0.026f, 0.012f);
            UIKit.Text(settings, Loc.T("设置"), new Vector3(0, H / 2 - 0.058f, z), 0.034f, fit: W - 0.1f);
            // 语言：两个都用各自的文字写（不管当前是哪种语言都认得出来），选中的那个是橙色
            float y = 0.065f; bool en = Loc.En;
            UIKit.Text(settings, Loc.T("语言"), new Vector3(lx, y, z), 0.018f, fit: 0.1f);
            Btn(settings, "zh", "中文", new Vector3(0.0f, y, -0.012f), 0.09f, 0.042f, en ? "#f8eedc" : "#e98a4f", () => SijiSettings.SetLang(Lang.Zh), 0.017f);
            Btn(settings, "en", "English", new Vector3(0.11f, y, -0.012f), 0.11f, 0.042f, en ? "#e98a4f" : "#f8eedc", () => SijiSettings.SetLang(Lang.En), 0.016f);
            VolumeRow(Loc.T("音乐"), 0.005f, musicDots, () => SijiSettings.Music, SijiSettings.SetMusic, lx, z);
            VolumeRow(Loc.T("音效"), -0.055f, sfxDots, () => SijiSettings.Sfx, SijiSettings.SetSfx, lx, z);
            Btn(settings, "close", Loc.T("关闭"), new Vector3(0, -0.12f, -0.012f), 0.13f, 0.044f, "#97b274", CloseSettings, 0.017f);
            UIKit.CamLight(settings); SetLayer(settings); litUi = -1; litDial = -1; // 防止切语言重建设置面板后因 hierarchyCount 未变而失层发白
            settings.gameObject.SetActive(had);
        }

        /// <summary>音量一行：标题  −  ●●●●●  +（每格 20%，可以调到静音）。</summary>
        void VolumeRow(string label, float y, List<Transform> dots, System.Func<float> get, System.Action<float> set, float lx, float z)
        {
            UIKit.Text(settings, label, new Vector3(lx, y, z), 0.018f, fit: 0.1f);
            dots.Clear();
            Btn(settings, "minus", "−", new Vector3(-0.03f, y, -0.012f), 0.036f, 0.034f, "#f8eedc", () => set(Mathf.Round((get() - 0.2f) * 5) / 5), 0.02f);
            for (int k = 0; k < 5; k++) dots.Add(UIKit.Dot(settings, new Vector3(0.008f + k * 0.024f, y, -0.0105f), 0.0085f, false));
            Btn(settings, "plus", "+", new Vector3(0.14f, y, -0.012f), 0.036f, 0.034f, "#f8eedc", () => set(Mathf.Round((get() + 0.2f) * 5) / 5), 0.02f);
            RefreshDots();
        }

        void RefreshDots()
        {
            for (int k = 0; k < musicDots.Count; k++) if (musicDots[k]) UIKit.SetStar(musicDots[k], SijiSettings.Music > k * 0.2f + 0.01f);
            for (int k = 0; k < sfxDots.Count; k++) if (sfxDots[k]) UIKit.SetStar(sfxDots[k], SijiSettings.Sfx > k * 0.2f + 0.01f);
        }

        void OnSettingsChanged()
        {
            RefreshDots();
            if (Loc.Current == builtLang) return;
            builtLang = Loc.Current;
            // 换语言：重建当前面板并重置层级/光照缓存与标题缓存
            if (hud) { buttons.RemoveAll(b => b && b.transform.IsChildOf(hud)); hudBtns.Clear(); Destroy(hud.gameObject); hud = null; }
            BuildHud(); lastTurns = -1; lastPouch = -1; lastHudTitleKey = null; lastHolding = !play.holdingJar;
            if (hint) hint.gameObject.SetActive(false);
            if (settings && settings.gameObject.activeSelf) BuildSettings();
            else if (menu && menu.gameObject.activeSelf) OpenMenu();
            else if (pause && pause.gameObject.activeSelf) OpenPause();
            else if (cover && cover.gameObject.activeSelf) OpenCover();
            litUi = -1; litDial = -1;
            ApplyCamLight();
        }

        // ───────── 过关 ─────────
        // ───────── 谢幕：最后一关到家之后 ─────────
        Transform ending; float endingT = -1; int endingSeason;
        void ClearEnding()
        {
            endingT = -1; Caption(-1);
            if (ending) { buttons.RemoveAll(b => b && b.transform.IsChildOf(ending)); Destroy(ending.gameObject); ending = null; }
            if (play && play.level) play.level.previewSeason = -1;
        }
        float endSpinFrom, endSpinTo;
        /// <summary>把东西摆在玩家视线正前方（跟着头的真实朝向，不是只看水平朝向）：up 是往上偏多少米。</summary>
        void PlaceAboveHome(Transform t, float dist, float up)
        {
            var head = Head; var home = play && play.level && play.level.Home != null ? play.level.Home.Root : null;
            if (!head || !t) { PlaceAtGaze(t, dist, up); return; }
            if (!home) { PlaceAtGaze(t, dist, up); return; }
            var target = home.position + Vector3.up * up * Mathf.Max(0.3f, play.level.transform.lossyScale.y);
            var pos = head.position + (target - head.position).normalized * dist;
            t.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - head.position, Vector3.up));
        }
        void PlaceAtGaze(Transform t, float dist, float up)
        {
            var head = Head; if (!head || !t) return;
            var f = head.forward; var pos = head.position + f * dist + Vector3.up * up;
            t.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - head.position, Vector3.up));
        }
        void StartEnding()
        {
            var lv = play.level ? play.level.transform : null; var head = Head;
            if (lv && head && play.level.Home != null)
            {
                // 家现在在浮岛中心的哪个方向 → 要转多少度才到玩家正前方
                var toHome = play.level.Home.Root.position - lv.position; toHome.y = 0;
                var fwd = head.forward; fwd.y = 0;
                endSpinFrom = lv.eulerAngles.y;
                endSpinTo = endSpinFrom + (toHome.sqrMagnitude > 1e-6f && fwd.sqrMagnitude > 1e-6f ? Vector3.SignedAngle(toHome, fwd, Vector3.up) : 0);
                if (play.space) play.space.NoteManualSpin();
            }
            endingT = 0; endingSeason = play.Sim != null ? (int)play.Sim.Season : 1;
            SijiAudio.I?.Win();
        }
        // 片尾：①栗子到家、家人出门迎接 → ②四季依次在浮岛上轮一遍，每季一句字幕讲这一家人的一年 → ③谢幕卡
        static readonly string[] EndLines = { "栗子到家啦！家人早就在门口等它", "春天，门前的花一朵朵开了", "夏天，房边的大树长满了绿叶", "秋天，果子熟了，装满了门口的篮子", "冬天，下雪了，烟囱冒起暖暖的炊烟" };
        Transform caption; int captionIdx = -1;
        void Caption(int i)
        {
            if (captionIdx == i) return;
            captionIdx = i;
            if (caption) { Destroy(caption.gameObject); caption = null; }
            if (i < 0) return;
            caption = new GameObject("EndCaption").transform; caption.SetParent(transform, false);
            string msg = Loc.T(EndLines[i]);
            var tx = UIKit.Text(caption, msg, new Vector3(0.02f, 0, -0.013f), 0.026f, color: UIKit.Hex("#4a3426"));
            float tw = Mathf.Clamp(tx.GetPreferredValues(msg).x + 0.01f, 0.12f, 0.5f);
            tx.rectTransform.sizeDelta = new Vector2(tw, 0.04f);
            float w = tw + 0.11f;
            UIKit.Board(caption, "Board", Vector3.zero, w, 0.08f, 0.02f, 0.01f);
            tx.transform.localPosition = new Vector3(0.03f, 0, -0.013f);
            if (i > 0) UIKit.SeasonChip(caption, new Vector3(-w / 2 + 0.045f, 0, -0.012f), (Season)(i - 1), 0.054f, play.dial ? play.dial.transform : null);
            else UIKit.Sticker(caption, "hog", new Vector3(-w / 2 + 0.045f, 0, -0.012f), 0.058f);
            UIKit.CamLight(caption); SetLayer(caption);
            PlaceAboveHome(caption, 0.75f, 0.2f);
            SijiAudio.I?.Play(i == 0 ? "reward" : "season");   // 音效表里叫 season（文件名才是 season_magic）
        }
        void TickEnding(float dt)
        {
            if (endingT < 0) return;
            endingT += dt;
            const float Intro = 3f, Per = 2.6f;
            // 头 1.6 秒：浮岛转过来，家正对玩家
            var lvT = play.level ? play.level.transform : null;
            if (lvT && endingT < 2f)
            {
                float k0 = Mathf.SmoothStep(0, 1, Mathf.Clamp01(endingT / 1.6f));
                var e = lvT.eulerAngles; e.y = Mathf.LerpAngle(endSpinFrom, endSpinTo, k0); lvT.eulerAngles = e;
                if (play.space) play.space.NoteManualSpin();
            }
            if (endingT < Intro) { Caption(0); return; }
            int k = Mathf.Min(4, (int)((endingT - Intro) / Per));
            if (k < 4)
            {
                Caption(k + 1);
                var se = (Season)k;
                if (SeasonDirector.Instance && SeasonDirector.Instance.Current != se)
                    SeasonDirector.Instance.Transition(se, play.level && play.level.Hog ? play.level.Hog.transform.position : play.level.transform.position);
                if (play.level) play.level.previewSeason = k;
            }
            else { Caption(-1); if (!ending) BuildEnding(); }
        }

        void BuildEnding()
        {
            ending = new GameObject("Ending").transform; ending.SetParent(transform, false);
            float W = 0.56f, H = 0.36f, z = -0.013f;
            UIKit.Board(ending, "Board", Vector3.zero, W, H, 0.03f, 0.012f);
            UIKit.Text(ending, Loc.T("栗子回到家了"), new Vector3(0, H / 2 - 0.06f, z), 0.038f, fit: W - 0.12f);
            UIKit.Text(ending, Loc.T("谢谢你陪它走过春夏秋冬"), new Vector3(0, H / 2 - 0.108f, z), 0.019f, color: UIKit.Hex("#8a5a36"), fit: W - 0.12f);
            // 四季小章一排
            for (int i = 0; i < 4; i++) UIKit.SeasonChip(ending, new Vector3((i - 1.5f) * 0.07f, -0.005f, z), (Season)i, 0.052f, play.dial ? play.dial.transform : null);
            int total = 0, max = Levels.All.Length * 3; foreach (var l in Levels.All) total += Mathf.Max(0, save.Stars(l.Id));
            UIKit.Star(ending, new Vector3(-0.04f, -0.07f, z), 0.016f, true);   // 星星 + 总星数，整组居中、互不压
            UIKit.Text(ending, total + " / " + max, new Vector3(0.03f, -0.07f, z), 0.02f, TMPro.TextAlignmentOptions.Left, fit: 0.1f);
            Btn(ending, "endCover", Loc.T("回到封面"), new Vector3(0, -H / 2 + 0.05f, -0.012f), 0.15f, 0.046f, "#97b274", OpenCover, 0.018f);
            UIKit.CamLight(ending); SetLayer(ending);
            PlaceAboveHome(ending, 0.65f, 0.34f);
            SijiAudio.I?.Play("panel");
        }

        public void OpenWin()
        {
            var sim = play.Sim; if (sim == null || !sim.Won) return;
            if (play.Fast) play.SetFast(false);
            var lv = sim.Level; var st = sim.GetStars();
            save.SetStars(lv.Id, st.Count); save.Save();
            if (win) { buttons.RemoveAll(b => b && b.transform.IsChildOf(win)); Destroy(win.gameObject); }
            hint.gameObject.SetActive(false);
            win = new GameObject("Win").transform; win.SetParent(transform, false);
            float W = 0.5f, H = 0.38f, z = -0.013f;
            UIKit.Board(win, "Board", Vector3.zero, W, H, 0.026f, 0.012f);
            UIKit.Text(win, Loc.T("栗子到家啦！"), new Vector3(0, H / 2 - 0.065f, z), 0.04f, fit: W - 0.13f);
            for (int k = 0; k < 3; k++) winStars[k] = UIKit.Star(win, new Vector3((k - 1) * 0.07f, H / 2 - 0.138f + (k == 1 ? 0.01f : 0), z), 0.028f, st.Count > k);
            int slack = Sim.StarSlack(sim.Par);
            winLine1 = UIKit.Text(win, Loc.F("换季 {0} 次　（三星：{1} 次以内，两星：{2} 次以内）", sim.Turns, sim.Par, sim.Par + slack), new Vector3(0, -0.022f, z), 0.0165f, fit: W - 0.08f);
            winLine2 = UIKit.Text(win, Loc.F("浆果 {0}/{1}　·　果袋里有 {2} 颗　·　{3}", st.Berries, st.BerriesTotal, save.pouch, hintsUsed > 0 ? Loc.F("用了 {0} 次提示", hintsUsed) : Loc.T("没有用提示")), new Vector3(0, -0.054f, z), 0.0152f, fit: W - 0.08f);
            int li = play.level.levelIndex; bool hasNext = li + 1 < Levels.All.Length;
            if (!hasNext) { win.gameObject.SetActive(false); Destroy(win.gameObject); win = null; StartEnding(); return; }   // 最后一关：不弹普通过关面板，演谢幕
            Btn(win, "replay", Loc.T("再玩一次"), new Vector3(-0.15f, -H / 2 + 0.077f, -0.012f), 0.12f, 0.052f, "#e98a4f", () => StartLevel(li), 0.018f);
            Btn(win, "wcover", Loc.T("回封面"), new Vector3(0, -H / 2 + 0.077f, -0.012f), 0.12f, 0.052f, "#b88d63", OpenCover, 0.018f);
            nextBtn = Btn(win, "next", Loc.T(hasNext ? "下一关" : "完成"), new Vector3(0.15f, -H / 2 + 0.077f, -0.012f), 0.12f, 0.052f, "#97b274", () => { if (hasNext) StartLevel(li + 1); else OpenCover(); }, 0.018f);   // 全部打完回到封面
            win.gameObject.SetActive(true);
            PlaceInFront(win, 0.62f, 0.1f);
            SijiAudio.I?.Win();
            for (int k = 0; k < st.Count && k < 3; k++) SijiAudio.I?.Play("star", null, 1, 1 + 0.12f * k, 0.55f + 0.28f * k);
        }
    }
}
