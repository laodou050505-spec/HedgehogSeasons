// 声音总管：音效、背景音乐、四季环境声、场景里的空间循环声（溪流 / 瀑布 / 蜂群）、刺猬脚步。
//   · 音效：一池 AudioSource 轮流用；3D 的挂在世界坐标（谜题点 / 刺猬），2D 的是界面和换季这类“耳边”的声音
//   · 音乐：按章节放（换季不切歌），两个音源交叉淡入；过关时压低章节音乐、插一段过关小乐句
//   · 环境：四季各一条无缝底噪（春夏微风 / 夏虫 / 秋风 / 冬风）跟着季节交叉淡变，再随机点缀鸟鸣、落叶
//   · 空间循环：按谜题点状态开关——河结冰就安静、河狸坝筑好急流就停、夏天蜂群才嗡嗡
//   · 头显切到后台 / 系统菜单时整体暂停
//   素材在 Resources/Audio/{SFX,Amb,Music}，来源与署名见 Docs/音频署名.md
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiAudio : MonoBehaviour
    {
        public static SijiAudio I { get; private set; }
        public SijiPlay play;
        [Range(0, 1)] public float musicLevel = 0.5f, ambLevel = 0.32f, sfxLevel = 0.9f;

        class Cue
        {
            public string[] clips; public float vol = 1, p0 = 1, p1 = 1; public bool spatial; public float minGap = 0.04f; public float last = -9; public int lastIdx = -1;
        }
        readonly Dictionary<string, Cue> cues = new Dictionary<string, Cue>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        void Cue2D(string id, float vol, float p0, float p1, params string[] c) => cues[id] = new Cue { clips = c, vol = vol, p0 = p0, p1 = p1, spatial = false };
        void Cue3D(string id, float vol, float p0, float p1, params string[] c) => cues[id] = new Cue { clips = c, vol = vol, p0 = p0, p1 = p1, spatial = true };

        void BuildCues()
        {
            // 界面
            Cue2D("hover", 0.16f, 1.15f, 1.25f, "ui_hover");
            Cue2D("press", 0.55f, 0.95f, 1.05f, "ui_press");
            Cue2D("star", 0.55f, 1, 1, "ui_press_big");
            Cue2D("tick", 0.32f, 0.95f, 1.1f, "ui_tick");
            Cue2D("panel", 0.4f, 0.9f, 1.0f, "cloth");
            Cue2D("toast", 0.3f, 1.15f, 1.25f, "ui_tick");
            Cue2D("reward", 0.5f, 1, 1, "reward");
            Cue2D("hint", 0.45f, 1, 1, "reward_soft");
            Cue2D("complete", 0.55f, 1, 1, "complete");
            // 换季
            Cue2D("season", 0.42f, 0.95f, 1.05f, "season_magic");
            Cue2D("season_Spring", 0.35f, 1, 1.1f, "bird_1", "bird_2");
            Cue2D("season_Summer", 0.3f, 1.1f, 1.2f, "shimmer");
            Cue2D("season_Autumn", 0.4f, 0.95f, 1.05f, "rustle_dry_1");
            Cue2D("season_Winter", 0.4f, 1, 1, "ice_chime");
            Cue2D("thunder", 0.75f, 0.95f, 1.05f, "thunder");
            // 手
            Cue3D("grab", 0.28f, 1.2f, 1.35f, "cloth");
            Cue3D("nope", 0.42f, 1, 1, "nope");
            Cue3D("think", 0.35f, 1.3f, 1.4f, "ui_press");
            // 世界
            Cue3D("shimmer", 0.55f, 0.95f, 1.08f, "shimmer");
            Cue3D("rustle", 0.55f, 0.9f, 1.15f, "rustle_dry_1");
            Cue3D("rustle_soft", 0.6f, 0.9f, 1.1f, "rustle_grass");
            Cue3D("gust", 0.42f, 0.9f, 1.1f, "gust_1", "gust_2");
            Cue3D("wings", 0.42f, 0.95f, 1.05f, "wings_1", "wings_2");
            Cue3D("honk", 0.45f, 0.58f, 0.7f, "honk");
            Cue3D("splash", 0.5f, 0.9f, 1.1f, "splash");
            Cue3D("splash_big", 0.6f, 0.95f, 1.05f, "splash_big");
            Cue3D("water", 0.6f, 0.9f, 1.1f, "water_whoosh_1", "water_whoosh_2");
            Cue3D("plop", 0.42f, 0.8f, 1.1f, "plop");
            Cue3D("boing", 0.42f, 0.95f, 1.1f, "boing_1", "boing_2");
            Cue3D("boing_small", 0.32f, 1.2f, 1.4f, "boing_3");
            Cue3D("wood_soft", 0.5f, 0.9f, 1.1f, "wood_soft_1", "wood_soft_2");
            Cue3D("wood_hit", 0.55f, 0.9f, 1.05f, "wood_hit_1", "wood_hit_2");
            Cue3D("wood_snap", 0.6f, 0.95f, 1.05f, "wood_snap");
            Cue3D("glass", 0.38f, 0.95f, 1.1f, "glass_1", "glass_2");
            Cue3D("jar", 0.55f, 0.95f, 1.05f, "jar_plop");
            Cue3D("thud", 0.5f, 1.1f, 1.4f, "thud_1", "thud_2");
            Cue3D("snow_roll", 0.5f, 0.5f, 0.6f, "step_snow_1", "step_snow_2");
            // 刺猬（小动物：脚步音调抬高、音量很轻）
            Cue3D("step_grass", 0.15f, 1.55f, 1.85f, "step_grass_1", "step_grass_2");
            Cue3D("step_snow", 0.17f, 1.4f, 1.7f, "step_snow_1", "step_snow_2");
            Cue3D("squeak", 0.3f, 1.1f, 1.3f, "squeak_1", "squeak_2", "squeak_3", "squeak_4");
            Cue3D("squeak_happy", 0.34f, 1.0f, 1.2f, "squeak_toy");
            // 环境点缀
            Cue3D("bird", 0.2f, 0.95f, 1.12f, "bird_1", "bird_2", "bird_3", "bird_4");
            Cue3D("leaf", 0.22f, 0.9f, 1.2f, "rustle_grass", "rustle_dry_1");
            foreach (var c in cues.Values) c.minGap = 0.05f;
            cues["step_grass"].minGap = cues["step_snow"].minGap = 0.12f;
            cues["hover"].minGap = 0.08f;
        }

        AudioClip Clip(string folder, string name)
        {
            string key = folder + "/" + name;
            if (!clips.TryGetValue(key, out var c)) clips[key] = c = Resources.Load<AudioClip>("Audio/" + key);
            return c;
        }

        // ───────── 生命周期 ─────────
        AudioSource[] pool; int poolNext;
        AudioSource musicA, musicB, stinger; readonly AudioSource[] amb = new AudioSource[4];
        readonly float[] ambVol = new float[4];
        static readonly string[] AmbClip = { "amb_breeze", "amb_summer", "amb_autumn", "amb_winter" };

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            SijiSettings.Load();
            BuildCues();
            pool = new AudioSource[20];
            for (int i = 0; i < pool.Length; i++) pool[i] = NewSource("Sfx" + i, false);
            musicA = NewSource("MusicA", false); musicB = NewSource("MusicB", false); stinger = NewSource("Stinger", false);
            musicA.priority = musicB.priority = stinger.priority = 0;
            for (int i = 0; i < 4; i++)
            {
                amb[i] = NewSource("Amb_" + (Season)i, false);
                amb[i].clip = Clip("Amb", AmbClip[i]); amb[i].loop = true; amb[i].volume = 0; amb[i].priority = 10;
                if (amb[i].clip) amb[i].Play();
            }
        }

        void Start()
        {
            if (!play) play = FindAnyObjectByType<SijiPlay>();
            if (play && play.level) play.level.OnSimEvent += OnSimEvent;
            var cam = Camera.main;
            if (cam && !FindAnyObjectByType<AudioListener>()) cam.gameObject.AddComponent<AudioListener>();
        }

        void OnDestroy() { if (play && play.level) play.level.OnSimEvent -= OnSimEvent; if (I == this) I = null; }

        AudioSource NewSource(string name, bool spatial)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.dopplerLevel = 0; s.spatialBlend = spatial ? 1 : 0;
            s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 0.35f; s.maxDistance = 6f;
            return s;
        }

        // 头显摘下 / 按了系统键：整体暂停
        void OnApplicationPause(bool paused) => AudioListener.pause = paused;
        void OnApplicationFocus(bool focus) { if (!Application.isEditor) AudioListener.pause = !focus; }

        // ───────── 音效 ─────────
        struct Delayed { public float t; public string cue; public Vector3? pos; public float vol, pitch; }
        readonly List<Delayed> delayed = new List<Delayed>();
        public readonly List<string> Recent = new List<string>();   // 编辑器自检用：最近播过的音效

        public void Play(string id, Vector3? pos = null, float vol = 1, float pitch = 1, float delay = 0)
        {
            if (delay > 0) { delayed.Add(new Delayed { t = Time.unscaledTime + delay, cue = id, pos = pos, vol = vol, pitch = pitch }); return; }
            if (!cues.TryGetValue(id, out var c)) { Debug.LogWarning("[SijiAudio] 没有这个音效：" + id); return; }
            if (Time.unscaledTime - c.last < c.minGap) return;
            c.last = Time.unscaledTime;
            int k = c.clips.Length == 1 ? 0 : Random.Range(0, c.clips.Length);
            if (c.clips.Length > 2 && k == c.lastIdx) k = (k + 1) % c.clips.Length;   // 连续两次别用同一条
            c.lastIdx = k;
            var clip = Clip("SFX", c.clips[k]); if (!clip) return;
            if (Application.isEditor) { Recent.Add(id); if (Recent.Count > 200) Recent.RemoveAt(0); }
            var s = pool[poolNext]; poolNext = (poolNext + 1) % pool.Length;
            bool spatial = c.spatial && pos.HasValue;
            s.Stop();
            s.transform.position = spatial ? pos.Value : transform.position;
            s.spatialBlend = spatial ? 1 : 0;
            s.clip = clip; s.loop = false;
            s.pitch = Random.Range(c.p0, c.p1) * pitch;
            s.volume = c.vol * vol * sfxLevel * SijiSettings.Sfx;
            s.Play();
        }

        // ───────── 谜题事件 → 声音 ─────────
        Vector3 GatePos(int gi)
        {
            var lv = play ? play.level : null;
            if (lv && gi >= 0) foreach (var v in lv.Gates) if (v != null && v.G != null && v.G.Gi == gi) return v.Center();
            return HogPos;
        }
        Vector3 HogPos => play && play.level && play.level.Hog ? play.level.Hog.transform.position : transform.position;

        void OnSimEvent(SimEvent e)
        {
            var p = GatePos(e.Gi);
            switch (e.Type)
            {
                case "season":
                    Play("season");   // （以前还会请求不存在的 season_春夏秋冬：每次换季在头显上打一条带堆栈的警告，已去掉）
                    break;
                case "geese": Play("honk", p); Play("honk", p, 0.8f, 1.06f, 0.32f); Play("wings", p, 1, 1, 0.1f); break;
                case "geeseMissed": Play("honk", p, 0.5f); Play("honk", p, 0.4f, 0.95f, 0.5f); break;
                case "rot": Play("rustle_soft", p, 0.8f, 0.8f); break;
                case "washed": Play("water", p); Play("splash", p, 0.8f, 1, 0.2f); break;
                case "leaves": Play("rustle", p); break;
                case "melt": Play("plop", p); Play("plop", p, 0.7f, 1.25f, 0.28f); break;
                case "grow": Play("shimmer", p); Play("rustle_soft", p, 1, 1, 0.1f); break;
                case "strike": Play("thunder"); Play("wood_snap", p, 1, 1, 0.35f); Play("wood_hit", p, 1, 0.7f, 1.1f); break;
                case "dam": Play("wood_soft", p); Play("wood_soft", p, 0.8f, 1.1f, 0.22f); Play("wood_soft", p, 0.7f, 0.95f, 0.45f); break;
                case "damBreak": Play("splash_big", p); Play("water", p, 1, 0.9f, 0.1f); break;
                case "jarOn": Play("jar", p); Play("glass", p, 0.8f, 1, 0.08f); break;
                case "jarOff": Play("glass", p, 1, 1.15f); break;
                case "appleDrop": Play("rustle", p); break;
                case "appleLand": Play("thud", p); break;
                case "appleAway": Play("thud", p, 0.8f, 0.9f); break;
                case "treeBerry": Play("rustle", p); break;
                case "shake": Play("rustle", p, 0.6f); break;
                case "ballRoll": Play("snow_roll", p); Play("snow_roll", p, 0.9f, 1, 0.2f); Play("snow_roll", p, 0.8f, 1, 0.42f); break;
                case "ballIn": Play("thud", p, 1, 0.7f); Play("plop", p, 0.7f, 0.6f, 0.06f); break;
                case "logPush": Play("wood_soft", p); Play("water", p, 0.5f, 1, 0.1f); break;
                case "logPlaced": Play("wood_hit", p); break;
                case "fan": Play("gust", p); Play("wood_soft", p, 0.6f, 0.6f, 0.3f); break;
                case "fanEnd": Play("wood_soft", p, 0.5f, 0.55f); break;
                case "bloom": Play("shimmer", p); Play("rustle_soft", p); break;
                case "squish": Play("boing_small", p, 1, 0.7f); break;
                case "bounce": Play("boing", p); break;
                case "float": Play("gust", p); Play("shimmer", p, 0.6f); break;
                case "puff": Play("gust", p, 0.5f, 1.3f); break;
                case "ferry": Play("splash", p, 0.7f, 1.1f); Play("water", p, 0.6f, 1, 0.3f); break;
                case "turtleSwim": Play("splash", p, 0.5f, 1.2f); break;
                case "dig": Play("rustle", p, 0.8f, 0.7f); Play("thud", p, 0.5f, 0.8f, 0.4f); Play("rustle", p, 0.7f, 0.6f, 0.9f); break;
                case "tunnel": Play("plop", p, 0.8f, 0.7f); break;
                case "swing": Play("rustle", p, 0.8f, 1.1f); Play("gust", p, 0.6f, 1.2f, 0.9f); break;
                case "vineSway": Play("rustle_soft", p); break;
                case "nope": Play("nope", p); break;
                case "berry": Play("reward"); break;
                case "hop": Play("boing_small", HogPos, 0.5f); Play("squeak", HogPos, 0.6f, 1, 0.05f); break;
                case "passed": Play("squeak_happy", HogPos, 0.55f); break;
                case "win": Play("squeak_happy", HogPos, 1, 1.1f); break;
            }
        }

        // ───────── 音乐 ─────────
        static readonly string[][] ChapterMusic = { new[] { "m_curious", "m_rocking" }, new[] { "m_home" }, new[] { "m_memories" }, new[] { "m_reverie" } };
        static readonly Dictionary<string, float> Gain = new Dictionary<string, float>
        { ["m_menu"] = 1f, ["m_curious"] = 0.72f, ["m_rocking"] = 0.75f, ["m_reverie"] = 0.9f, ["m_memories"] = 0.62f, ["m_home"] = 0.95f, ["m_fanfare"] = 0.8f };
        static readonly Dictionary<string, float> StartAt = new Dictionary<string, float> { ["m_curious"] = 1.0f, ["m_reverie"] = 2.4f };

        string[] playlist; int plIdx; bool plLoopOne;
        AudioSource cur; float curGain, oldGain, xfade = 1, duck = 1, duckTarget = 1, nextTrackAt = -1, stingerEnd = -1;
        string curList;

        public void MenuMusic() => SetPlaylist("menu", new[] { "m_menu" }, true);
        public void LevelMusic(int chapter) => SetPlaylist("ch" + chapter, ChapterMusic[Mathf.Clamp(chapter - 1, 0, 3)], false);

        void SetPlaylist(string id, string[] list, bool loopOne)
        {
            if (curList == id) return;
            curList = id; playlist = list; plIdx = 0; plLoopOne = loopOne;
            StartTrack(list[0]);
        }

        void StartTrack(string name)
        {
            var clip = Clip("Music", name); if (!clip) return;
            var next = cur == musicA ? musicB : musicA;
            if (cur) { oldGain = curGain; }
            next.clip = clip; next.loop = plLoopOne;
            next.time = StartAt.TryGetValue(name, out var st) ? st : 0;
            next.volume = 0; next.Play();
            var prev = cur; cur = next; curGain = Gain.TryGetValue(name, out var g) ? g : 0.8f;
            xfade = prev && prev.isPlaying ? 0 : 1;
            nextTrackAt = -1;
        }

        /// <summary>过关：压低章节音乐，插一段过关小乐句，结束后慢慢回来。</summary>
        public void Win()
        {
            Play("complete");
            var clip = Clip("Music", "m_fanfare"); if (!clip) return;
            duckTarget = 0.12f;
            stinger.clip = clip; stinger.volume = Gain["m_fanfare"] * musicLevel * SijiSettings.Music; stinger.PlayDelayed(0.35f);
            stingerEnd = Time.unscaledTime + clip.length + 0.6f;
        }

        void UpdateMusic(float dt)
        {
            if (stingerEnd > 0 && Time.unscaledTime > stingerEnd) { stingerEnd = -1; duckTarget = 1; }
            duck = Mathf.MoveTowards(duck, duckTarget, dt * (duckTarget < duck ? 2.5f : 0.35f));
            xfade = Mathf.MoveTowards(xfade, 1, dt / 1.6f);
            float baseV = musicLevel * SijiSettings.Music * duck;
            if (cur) cur.volume = baseV * curGain * xfade;
            var other = cur == musicA ? musicB : musicA;
            if (other && other.isPlaying) { other.volume = baseV * oldGain * (1 - xfade); if (xfade >= 1) other.Stop(); }
            stinger.volume = musicLevel * SijiSettings.Music * Gain["m_fanfare"];
            // 播放列表：一首放完，停顿一下接下一首
            if (cur && !plLoopOne && playlist != null && !cur.isPlaying && !AudioListener.pause)
            {
                if (nextTrackAt < 0) nextTrackAt = Time.unscaledTime + 1.5f;
                else if (Time.unscaledTime > nextTrackAt) { plIdx = (plIdx + 1) % playlist.Length; StartTrack(playlist[plIdx]); }
            }
        }

        // ───────── 环境 ─────────
        float ambT = 4;
        void UpdateAmbience(float dt)
        {
            var sim = play ? play.Sim : null;
            int se = sim != null ? (int)sim.Season : 0;
            bool menu = SijiUI.Instance && SijiUI.Instance.Modal;
            for (int i = 0; i < 4; i++)
            {
                float target = i == se ? 1 : 0;
                ambVol[i] = Mathf.MoveTowards(ambVol[i], target, dt / 2.2f);
                amb[i].volume = ambVol[i] * ambLevel * SijiSettings.Sfx * (menu ? 0.6f : 1);
            }
            // 点缀：春夏鸟鸣、秋天叶子沙沙；冬天留白
            ambT -= dt;
            if (ambT <= 0 && sim != null)
            {
                var c = play.level.transform.position;
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(0.5f, 1.1f);
                var p = c + new Vector3(Mathf.Cos(a) * r, Random.Range(0.15f, 0.5f), Mathf.Sin(a) * r);
                switch ((Season)se)
                {
                    case Season.Spring: Play("bird", p); ambT = Random.Range(2.5f, 6f); if (Random.value < 0.4f) Play("bird", p, 0.8f, 1.1f, 0.3f); break;
                    case Season.Summer: Play("bird", p, 0.7f); ambT = Random.Range(6f, 12f); break;
                    case Season.Autumn: Play("leaf", p); ambT = Random.Range(3f, 7f); break;
                    default: ambT = 5; break;
                }
            }
        }

        // ───────── 空间循环声 ─────────
        class Loop { public AudioSource src; public int gi; public GateType type; public float vol; }
        readonly List<Loop> loops = new List<Loop>();
        Sim loopsFor;

        void RebuildLoops()
        {
            foreach (var l in loops) if (l.src) Destroy(l.src.gameObject);
            loops.Clear();
            var lv = play ? play.level : null; loopsFor = lv ? lv.Sim : null;
            if (loopsFor == null) return;
            foreach (var v in lv.Gates)
            {
                if (v == null || v.G == null) continue;
                string clip = v.G.Type switch { GateType.River => "loop_stream", GateType.Dam => "loop_stream", GateType.Icefall => "loop_fall", GateType.Bees => "loop_bees", _ => null };
                if (clip == null) continue;
                var s = NewSource("Loop_" + v.G.Type + v.G.Gi, true);
                s.transform.SetParent(v.Root ? v.Root : lv.transform, true); s.transform.position = v.Center();
                s.clip = Clip("Amb", clip); s.loop = true; s.volume = 0; s.minDistance = 0.25f; s.maxDistance = 4f;
                s.pitch = v.G.Type == GateType.Dam ? 0.9f : v.G.Type == GateType.Bees ? Random.Range(0.97f, 1.03f) : 1;
                if (!s.clip) { Destroy(s.gameObject); continue; }
                s.time = Random.Range(0, s.clip.length * 0.9f); s.Play();
                loops.Add(new Loop { src = s, gi = v.G.Gi, type = v.G.Type });
            }
        }

        void UpdateLoops(float dt)
        {
            var sim = play ? play.Sim : null;
            if (sim != loopsFor) RebuildLoops();
            if (sim == null) return;
            bool menu = SijiUI.Instance && SijiUI.Instance.Modal;
            foreach (var l in loops)
            {
                if (!l.src) continue;
                var se = sim.SeasonAt(l.gi); var st = sim.Gs[l.gi];
                float target = l.type switch
                {
                    GateType.River => se == Season.Winter ? 0 : se == Season.Spring ? 0.55f : 0.42f,
                    GateType.Dam => st.Dam ? 0.05f : 0.6f,
                    GateType.Icefall => se == Season.Winter ? 0 : 0.5f,
                    GateType.Bees => se == Season.Summer ? 0.4f : 0.06f,
                    _ => 0
                };
                l.vol = Mathf.MoveTowards(l.vol, target, dt / 1.2f);
                l.src.volume = l.vol * SijiSettings.Sfx * (menu ? 0.4f : 1);
            }
        }

        // ───────── 刺猬脚步 ─────────
        float stepT;
        void UpdateSteps(float dt)
        {
            var hog = play && play.level ? play.level.Hog : null; var sim = play ? play.Sim : null;
            if (!hog || sim == null || !hog.walking || !hog.gameObject.activeInHierarchy) { stepT = 0.05f; return; }
            stepT -= dt * Mathf.Max(0.3f, hog.walkSpeed);
            if (stepT <= 0) { Play(sim.Season == Season.Winter ? "step_snow" : "step_grass", hog.transform.position); stepT = 0.32f; }
        }

        void Update()
        {
            if (I != this || pool == null) return;   // 重复的那个已经在销毁了
            float dt = Time.unscaledDeltaTime;
            for (int i = delayed.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= delayed[i].t) { var d = delayed[i]; delayed.RemoveAt(i); Play(d.cue, d.pos, d.vol, d.pitch); }
            UpdateMusic(dt);
            UpdateAmbience(dt);
            UpdateLoops(dt);
            UpdateSteps(dt);
        }
    }
}
