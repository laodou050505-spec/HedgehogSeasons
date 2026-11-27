// 季节导演：把当前季节、换季波纹、玻璃罩写进全局着色器参数，所有毛毡材质据此变换四季。
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    [ExecuteAlways]
    public class SeasonDirector : MonoBehaviour
    {
        public static SeasonDirector Instance { get; private set; }

        [Header("四季色板（sRGB）")]
        public Color[] grass = { Hex("#97b862"), Hex("#77924a"), Hex("#c99a4e"), Hex("#c9d2c4") };
        public Color[] foliage = { Hex("#f2b0c4"), Hex("#5a8f3c"), Hex("#de7432"), Hex("#8a6a50") };
        public Color snow = Hex("#dfe6ee");

        [Header("换季波纹")]
        // 换季要有过程：波纹慢慢从刺猬脚下扩散开（扫过整座浮岛约 2.5 秒），前沿很宽，每处都有一段渐变；
        // 装饰在前沿里一株株错开长出 / 缩回（见 SijiSeason.hlsl 的 SijiDecorGrow）
        public float waveSpeed = 0.6f;      // 米/秒
        public float waveSoft = 0.7f;
        public float waveMax = 3f;

        public Season Current { get; private set; } = Season.Summer;
        /// <summary>此刻场景里可能出现的季节（换季波纹进行中 = 新旧两季，玻璃罩里的季节也算）。季节装饰据此开关渲染器。</summary>
        public bool SeasonInPlay(Season s) => s == Current || s == from || (jarOn && s == jarSeason);
        Season from = Season.Summer;
        float radius = 99;
        Vector3 origin;
        bool jarOn; Vector3 jarPos; float jarRadius; Season jarSeason;

        static readonly int IdFrom = Shader.PropertyToID("_SijiSeasonFrom"), IdTo = Shader.PropertyToID("_SijiSeasonTo"),
            IdWave = Shader.PropertyToID("_SijiWaveOrigin"), IdSoft = Shader.PropertyToID("_SijiWaveSoft"),
            IdJar = Shader.PropertyToID("_SijiJar"), IdJarSeason = Shader.PropertyToID("_SijiJarSeason"), IdJarOn = Shader.PropertyToID("_SijiJarOn"),
            IdGrass = Shader.PropertyToID("_SijiGrass"), IdFoliage = Shader.PropertyToID("_SijiFoliage"), IdSnow = Shader.PropertyToID("_SijiSnowColor");

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>波纹扫到某个世界位置的程度：0 还是旧季节，1 已经是新季节（和着色器 SijiSeasonWeights 一致）。</summary>
        public float WaveAt(Vector3 ws)
        {
            if (radius >= 98) return 1;
            return Mathf.Clamp01((radius - Vector3.Distance(ws, origin)) / Mathf.Max(waveSoft, 1e-3f));
        }

        /// <summary>某处此刻按 mask（春夏秋冬）应该出现的程度（考虑波纹和玻璃罩）。</summary>
        public float MaskWeight(Vector3 ws, Vector4 mask)
        {
            float k = WaveAt(ws);
            float w = Mathf.Lerp(mask[(int)from], mask[(int)Current], k);
            if (jarOn)
            {
                float jd = Vector3.Distance(ws, jarPos);
                float jar = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(jarRadius * 0.88f, jarRadius, jd));
                w = Mathf.Lerp(w, mask[(int)jarSeason], jar);
            }
            return Mathf.Clamp01(w);
        }

        /// <summary>换季进度：0 刚开始，1 波纹已经扫完。</summary>
        public float WaveProgress => Mathf.Clamp01(radius / waveMax);

        void OnEnable() { Instance = this; Push(); }
        void OnDisable() { if (Instance == this) Instance = null; }

        public void SetInstant(Season s)
        {
            Current = s; from = s; radius = 99;
            Push();
        }

        /// <summary>开始换季：从 origin（世界坐标，一般是刺猬脚下）扩散出去。</summary>
        public void Transition(Season to, Vector3 originWorld)
        {
            if (to == Current) return;
            // 上一次波纹还没走完：以当前季节为起点重新开始
            from = Current;
            Current = to;
            origin = originWorld;
            radius = 0;
            Push();
        }

        public void SetJar(bool on, Vector3 pos = default, float r = 0, Season s = Season.Winter)
        {
            jarOn = on; jarPos = pos; jarRadius = r; jarSeason = s;
            Push();
        }

        readonly Vector4[] _grassBuf = new Vector4[4], _foliageBuf = new Vector4[4];
        bool _dirty = true;

        void Update()
        {
            if (radius < waveMax + waveSoft)
            {
                radius += waveSpeed * (Application.isPlaying ? Time.deltaTime : 0.05f);
                if (radius >= waveMax + waveSoft) { from = Current; radius = 99; }
                _dirty = true;
            }
            if (_dirty || !Application.isPlaying) { _dirty = false; Push(); }
        }

        void Push()
        {
            Shader.SetGlobalFloat(IdFrom, (int)from);
            Shader.SetGlobalFloat(IdTo, (int)Current);
            Shader.SetGlobalVector(IdWave, new Vector4(origin.x, origin.y, origin.z, radius));
            Shader.SetGlobalFloat(IdSoft, waveSoft);
            Shader.SetGlobalVector(IdJar, new Vector4(jarPos.x, jarPos.y, jarPos.z, jarRadius));
            Shader.SetGlobalFloat(IdJarSeason, (int)jarSeason);
            Shader.SetGlobalFloat(IdJarOn, jarOn ? 1 : 0);
            Shader.SetGlobalVectorArray(IdGrass, Lin(grass, _grassBuf));
            Shader.SetGlobalVectorArray(IdFoliage, Lin(foliage, _foliageBuf));
            Shader.SetGlobalColor(IdSnow, snow.linear);
            SeasonDecor.RefreshAll();
        }

        static Vector4[] Lin(Color[] c, Vector4[] r)
        {
            for (int i = 0; i < 4; i++) { var l = c[Mathf.Min(i, c.Length - 1)].linear; r[i] = new Vector4(l.r, l.g, l.b, 1); }
            return r;
        }
    }
}
