// 季节装饰：春花 / 夏花 / 落叶 / 雪团 / 冰凌 / 树上的果子 / 它们的接触阴影这类只在某几季出现的东西。
//   · 换季时跟着波纹一株株长出、缩回（着色器 SijiDecorGrow，错开先后、带回弹），不会一下子整片冒出来
//   · 看不见的季节直接不画（省掉被缩成 0 的顶点开销）
//   · 没有枢轴（UV2）的模型（比如布景树上的果子）：按波纹到达这里的进度整体缩放
using Siji.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Siji
{
    [ExecuteAlways]
    public class SeasonDecor : MonoBehaviour
    {
        public Vector4 mask = Vector4.one;     // 春夏秋冬：> 0 表示这一季会出现
        Renderer r; MaterialPropertyBlock mpb; bool viaShader; Vector3 baseScale; float shown = -1;
        static readonly System.Collections.Generic.HashSet<SeasonDecor> all = new System.Collections.Generic.HashSet<SeasonDecor>();
        static readonly int IdMask = Shader.PropertyToID("_SeasonMask"), IdScale = Shader.PropertyToID("_SeasonScale");

        void OnEnable()
        {
            r = GetComponent<Renderer>(); all.Add(this);
            if (r)
            {
                var mf = GetComponent<MeshFilter>();
                bool pivots = mf && mf.sharedMesh && mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1);
                var mat = r.sharedMaterial;
                bool shadow = mat && mat.shader && mat.shader.name == "Siji/ContactShadow";
                viaShader = mat && mat.HasProperty(IdScale) && (pivots || shadow);
                if (viaShader)
                {
                    mpb ??= new MaterialPropertyBlock();
                    r.GetPropertyBlock(mpb); mpb.SetVector(IdMask, mask); mpb.SetFloat(IdScale, 1); r.SetPropertyBlock(mpb);
                }
                else if (shown < 0) baseScale = transform.localScale;
            }
            Refresh();
        }
        void OnDisable() => all.Remove(this);

        /// <summary>季节导演每次推送参数时调用（换季、玻璃罩开关）。</summary>
        public static void RefreshAll() { foreach (var d in all) if (d) d.Refresh(); }

        void Refresh()
        {
            var d = SeasonDirector.Instance;
            if (!r || !d) return;
            if (viaShader)
            {
                bool on = false;
                for (int i = 0; i < 4; i++) if (mask[i] > 0.001f && d.SeasonInPlay((Season)i)) on = true;
                if (r.enabled != on) r.enabled = on;
                return;
            }
            // 整体缩放：按波纹扫到包围盒中心的进度
            float k = d.MaskWeight(r.bounds.center, mask);
            float e = k * k * (3 - 2 * k) + 0.12f * Mathf.Sin(k * Mathf.PI);
            if (Mathf.Abs(e - shown) < 1e-4f) return;
            shown = e;
            transform.localScale = baseScale * Mathf.Max(1e-3f, e);
            bool vis = k > 0.002f;
            if (r.enabled != vis) r.enabled = vis;
        }
    }
}
