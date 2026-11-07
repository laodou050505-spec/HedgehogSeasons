// 谜题点表现层的公共工具：沿小路摆放、阻尼、道具加载、毛毡材质、沿小路的条带网格（水面 / 冰面 / 河床）。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public static class VK
    {
        public static float Damp(float a, float b, float k, float dt) => a + (b - a) * Mathf.Min(1, k * dt);
        public static Vector3 Damp(Vector3 a, Vector3 b, float k, float dt) => Vector3.Lerp(a, b, Mathf.Min(1, k * dt));

        /// <summary>摆到小路 s 处、横向 u（向外为正）、抬高 yOff；本地 +Z 沿前进方向，再绕 Y 转 yaw 度。</summary>
        public static Transform Place(Transform t, PathMap path, double s, float u = 0, float yOff = 0, float yaw = 0)
        {
            t.localPosition = path.Pos(s, u) + Vector3.up * yOff;
            t.localRotation = path.Rot(s) * Quaternion.Euler(0, yaw, 0);
            return t;
        }

        public static Transform Node(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>加载 Resources/Props 下的道具预制体（P2 模型或 Blender 道具）；没有就返回 null，由调用方用程序化替身。</summary>
        public static Transform Prop(string name, Transform parent)
        {
            var pf = Resources.Load<GameObject>("Props/" + name);
            if (!pf) return null;
            var go = Object.Instantiate(pf, parent, false);
            go.name = name;
            return go.transform;
        }

        public static Material Felt(string name) => FeltLibrary.Get(name);

        /// <summary>程序化毛毡小件：用 MeshCombiner 拼一个网格并挂上材质。</summary>
        public static Transform MeshObj(string name, Transform parent, MeshCombiner mc, string mat, bool shadows = true)
        {
            var t = Node(name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh(name);
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Felt(mat);
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        public static Transform Ball(string name, Transform parent, Vector3 pos, Vector3 radii, string mat, Color? c = null, int seg = 16, int rings = 10)
        {
            var mc = new MeshCombiner();
            mc.Ellipsoid(Vector3.zero, radii, Quaternion.identity, c ?? Color.white, Vector3.zero, seg, rings);
            var t = MeshObj(name, parent, mc, mat);
            t.localPosition = pos;
            return t;
        }

        /// <summary>沿小路 [a, b] 的弯曲条带（宽 = 岛宽 × wk）。小河是横穿小路的沟：UV.x 沿小路 0~1（两岸在 0 和 1），UV.y 横穿岛面（水流方向，每 10 厘米 1）。</summary>
        public static Mesh Strip(LevelLayout lay, PathMap path, double a, double b, float wk = 0.47f, int N = 14, int M = 8, System.Func<double, float, float> shift = null, float pad = 0, System.Func<double, int, float> edge = null)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                double s = a + (b - a) * i / N;
                float hw = IslandBuilder.WidthAt(lay, s) * wk + pad;
                for (int j = 0; j <= M; j++)
                {
                    float uj = edge == null ? Mathf.Lerp(-hw, hw, j / (float)M) : Mathf.Lerp(edge(s, -1) - pad, edge(s, 1) + pad, j / (float)M);
                    double sp = shift == null ? s : s + shift(s, uj);
                    if (edge != null && shift != null)
                    {
                        // 河道是弯的：岸沿宽度要按弯过去以后的位置取，不然水面会从木框外面探出来一截
                        for (int it = 0; it < 2; it++) { uj = Mathf.Lerp(edge(sp, -1) - pad, edge(sp, 1) + pad, j / (float)M); sp = s + shift(s, uj); }
                    }
                    var p = path.Pos(sp, uj);
                    v.Add(new Vector3(p.x, 0, p.z)); uv.Add(new Vector2((float)((s - a) / (b - a)), Mathf.Lerp(-hw, hw, j / (float)M) / 0.1f));
                }
            }
            for (int i = 0; i < N; i++)
                for (int j = 0; j < M; j++)
                {
                    int k = i * (M + 1) + j;
                    tri.AddRange(new[] { k, k + 1, k + M + 1, k + 1, k + M + 2, k + M + 1 });
                }
            var m = new Mesh { name = "Strip" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            // 绕序保证朝上
            if (m.normals.Length > 0 && m.normals[0].y < 0) { tri.Reverse(); m.SetTriangles(tri, 0); m.RecalculateNormals(); }
            m.RecalculateBounds();
            return m;
        }

        static Material waterBase;
        /// <summary>每个水面一份毛毡水材质（水 / 冰切换、流速各自独立）。</summary>
        public static Material NewWater(Color shallow, Color deep, float flow = 0.35f)
        {
            if (!waterBase) waterBase = Resources.Load<Material>("Felt/Water");
            var m = waterBase ? new Material(waterBase) : new Material(Shader.Find("Siji/FeltWater"));
            // 毛毡水不要卡通亮蓝：统一往灰蓝收（概念图里是低饱和的羊毛蓝）
            var grey = SeasonDirector.Hex("#9fb6c8");
            shallow = Color.Lerp(shallow, grey, 0.42f); deep = Color.Lerp(deep, SeasonDirector.Hex("#6d8aa6"), 0.42f);
            m.SetColor("_Color", shallow); m.SetColor("_Deep", deep); m.SetFloat("_Flow", flow);
            m.SetColor("_IceColor", SeasonDirector.Hex("#9fcbe8"));   // 冰要明显偏蓝，和雪地分得开
            return m;
        }

        public static Transform MeshWith(string name, Transform parent, Mesh mesh, Material mat, bool shadows = false)
        {
            var t = Node(name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        public static void SetVisible(Transform t, bool on) { if (t && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        public static Color Hex(string h) => SeasonDirector.Hex(h);
    }

    /// <summary>谜题点表现的基类：Build 时摆好道具；Tick 每帧按 Sim 状态做动画；OnEvent 响应一次性事件。</summary>
    public abstract class GateView
    {
        public Gate G;
        public LevelLayout Lay;
        public PathMap Path;
        public Transform Root;
        public float T;

        public void Init(Gate g, LevelLayout lay, PathMap path, Transform parent)
        {
            G = g; Lay = lay; Path = path;
            Root = VK.Node($"{g.Gi:00} {g.Type}", parent);
            Build();
        }

        protected float BaseY(double s) => Path.Height(s);
        protected float Width(double s) => IslandBuilder.WidthAt(Lay, s);
        /// <summary>坎：脚下、坎顶的高度。</summary>
        protected (double at, float foot, float top) Ledge() => (G.At, BaseY(G.At - 0.002), BaseY(G.At + 0.002));

        /// <summary>某个物体（含子物体渲染器）的最高点，浮岛本地坐标（刺猬踩上去的高度用）。</summary>
        protected float TopOf(Transform t)
        {
            float y = float.MinValue;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) y = Mathf.Max(y, r.bounds.max.y);
            if (y == float.MinValue) return BaseY(G.At);
            return Root.InverseTransformPoint(new Vector3(Root.position.x, y, Root.position.z)).y;
        }

        protected abstract void Build();
        /// <summary>se：这个谜题点当前的季节（玻璃罩罩住时是罩子的季节）；st：这个谜题点的状态；sim 可能为空（编辑器预览）。</summary>
        public abstract void Tick(float dt, Season se, GateState st, Sim sim);
        public virtual void OnEvent(SimEvent e) { }
        public virtual Vector3? BerryPos() => null;

        /// <summary>
        /// 此刻刺猬能踩的道具（木头、踏脚石、填坑的雪、倒下的树干、放下的吊桥、软垫……）。
        /// HogMotion 直接从这些道具的模型上量支撑面，刺猬一定走在它们表面上，不会穿过去。
        /// </summary>
        public virtual IEnumerable<Transform> Supports() { yield break; }
        /// <summary>刺猬身体绝不能进入的道具（巡检用）；默认就是能踩的那些。</summary>
        public virtual IEnumerable<Transform> Obstacles() => Supports();
        /// <summary>刺猬此刻的位置（浮岛本地坐标，上一帧），让道具对刺猬做反应（藤叶被压平、玻璃罩抬起来）。</summary>
        public static Vector3 HogLocal; public static bool HogActive;

        /// <summary>手能抓 / 能扇风的地方（世界坐标）。kind：shake 摇 / push 推木头 / roll 推雪球 / pull 拉 / press 按（捏住）；fan / wave 扇风（张开手挥）。</summary>
        public struct Handle { public string kind; public Vector3 pos; public float radius; public Transform target; }
        public virtual IEnumerable<Handle> Handles() { yield break; }
        // 交互点半径按浮岛缩放（小岛模式下交互点也跟着变小，不会互相重叠）
        protected Handle H(string kind, Transform t, Vector3 localOffset, float radius) => new Handle { kind = kind, pos = t.TransformPoint(localOffset), radius = radius * Root.lossyScale.x, target = t };
        protected Handle H(string kind, Vector3 worldPos, float radius, Transform t = null) => new Handle { kind = kind, pos = worldPos, radius = radius * Root.lossyScale.x, target = t };
        /// <summary>谜题点中心（世界坐标，扣玻璃罩时眼动瞄准用）。</summary>
        public Vector3 Center() { var p = Path.Pos((G.S0 + G.S1) / 2); p.y = Path.Height(G.At) + 0.03f; return Root.parent ? Root.parent.TransformPoint(p) : p; }
    }
}
