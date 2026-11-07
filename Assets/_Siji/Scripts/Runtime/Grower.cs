// 东西“长出来 / 缩回去”的统一做法（换季时不许一下子冒出来或消失）：
//   · 带枢轴（UV2）的毛毡网格：交给着色器 _Grow，一小件一小件错开先后长出，长到头鼓一下
//   · 其他模型（P2 道具等）：整体缩放，带一点回弹
//   用法：每帧 Grower.Set(t, k)，k 由调用方阻尼到 0~1；k≈0 时隐藏。
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Siji
{
    public class Grower : MonoBehaviour
    {
        static readonly int IdGrow = Shader.PropertyToID("_Grow");
        readonly List<Renderer> shaderR = new List<Renderer>();
        Vector3 baseScale; bool byScale, ready; float k = -1;
        MaterialPropertyBlock mpb;

        void Setup()
        {
            ready = true; baseScale = transform.localScale; mpb = new MaterialPropertyBlock();
            byScale = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                bool pivots = mf && mf.sharedMesh && mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1);
                bool felt = r.sharedMaterial && r.sharedMaterial.HasProperty(IdGrow);
                if (pivots && felt) shaderR.Add(r); else byScale = true;
            }
        }

        public static void Set(Transform t, float k)
        {
            if (!t) return;
            var g = t.GetComponent<Grower>(); if (!g) g = t.gameObject.AddComponent<Grower>();   // Unity 的“假 null”不能用 ??
            g.Apply(k);
        }

        /// <summary>改了基准缩放（比如道具摆好后又缩放）时调用。</summary>
        public static void Rebase(Transform t) { var g = t ? t.GetComponent<Grower>() : null; if (g) g.baseScale = t.localScale; }

        public void Apply(float v)
        {
            if (!ready) Setup();
            v = Mathf.Clamp01(v);
            if (Mathf.Abs(v - k) < 1e-4f) return;
            k = v;
            bool on = v > 0.002f;
            if (gameObject.activeSelf != on) gameObject.SetActive(on);
            if (!on) return;
            foreach (var r in shaderR) { r.GetPropertyBlock(mpb); mpb.SetFloat(IdGrow, v); r.SetPropertyBlock(mpb); }
            if (byScale && shaderR.Count == 0)
            {
                float e = v * v * (3 - 2 * v) + 0.12f * Mathf.Sin(v * Mathf.PI);
                transform.localScale = baseScale * Mathf.Max(1e-3f, e);
            }
        }
    }
}
