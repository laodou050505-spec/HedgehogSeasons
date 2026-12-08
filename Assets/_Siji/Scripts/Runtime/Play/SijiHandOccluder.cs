// 真手遮挡（12-08 PICO 评审：建议检查“上臂不透出”——玩家把手伸到浮岛前面时，真手臂被虚拟浮岛盖住了）。
// 做法：按手部追踪的 26 个关节，沿手指、手掌摆一串看不见的球和圆柱；手腕往后用两段骨头的反向解算（IK）估出肘和肩，再补前臂、上臂。
// 这些遮挡体只写深度不写颜色（Siji/DepthMask），在它们后面的虚拟内容画不上去，头显透视里的真手和手臂就露出来了。
// 只在头显上、手被追踪到时显示；编辑器里 debugShow 打开时用可见的颜色画出来，方便看位置。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public class SijiHandOccluder : MonoBehaviour
    {
        public SijiInput input;
        public bool debugShow;
        /// <summary>编辑器测试：不在头显上也生效（不改颜色，看遮挡效果）。</summary>
        public bool editorTest;
        /// <summary>上臂 / 前臂长度、肩宽（米）：取成年人偏小的值——估小了只是边缘露一点虚拟内容，估大了会在没有手臂的地方挖出洞。</summary>
        public float upperArm = 0.27f, foreArm = 0.25f, shoulderHalf = 0.17f, shoulderDrop = 0.21f;

        static readonly int[][] Bones =
        {
            new[] { 1, 2, 3, 4, 5 }, new[] { 1, 6, 7, 8, 9, 10 }, new[] { 1, 11, 12, 13, 14, 15 },
            new[] { 1, 16, 17, 18, 19, 20 }, new[] { 1, 21, 22, 23, 24, 25 },
            new[] { 7, 12, 17, 22 }, new[] { 6, 11, 16, 21 }, new[] { 3, 7 }, new[] { 0, 1 },
        };
        Mesh sphere, cyl; Material mat, dbg;
        readonly List<Transform> spheres = new List<Transform>(), cyls = new List<Transform>();
        readonly Dictionary<Transform, MeshRenderer> rends = new Dictionary<Transform, MeshRenderer>();
        int si, ci;

        void Awake()
        {
            sphere = Prim(PrimitiveType.Sphere); cyl = Prim(PrimitiveType.Cylinder);
            mat = FeltLibrary.FromBase("DepthMask", "Siji/DepthMask");
        }
        static Mesh Prim(PrimitiveType t) { var g = GameObject.CreatePrimitive(t); var m = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); return m; }

        Transform Get(List<Transform> pool, int i, Mesh m)
        {
            while (pool.Count <= i)
            {
                var g = new GameObject(m == sphere ? "OccBall" : "OccBone"); g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                pool.Add(g.transform); rends[g.transform] = r;
            }
            var t = pool[i];
            var mr = rends[t]; var want = debugShow ? Dbg() : mat;
            if (mr.sharedMaterial != want) mr.sharedMaterial = want;
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            return t;
        }
        Material Dbg() { if (!dbg) { dbg = FeltLibrary.FromBase("UnlitColor", "Universal Render Pipeline/Unlit"); dbg.SetColor("_BaseColor", new Color(1f, 0.2f, 0.6f, 1)); } return dbg; }

        void Ball(Vector3 p, float r) { var t = Get(spheres, si++, sphere); t.SetPositionAndRotation(p, Quaternion.identity); t.localScale = Vector3.one * (r * 2); }
        void Bone(Vector3 a, Vector3 b, float r)
        {
            var d = b - a; float len = d.magnitude; if (len < 1e-4f) return;
            var t = Get(cyls, ci++, cyl);
            t.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len));
            t.localScale = new Vector3(r * 2, len * 0.5f, r * 2);   // 内置圆柱：高 2、半径 0.5
        }

        float R(int hand, int j)
        {
            float r = input.JointRad[hand][j];
            if (r <= 0.001f) r = j == 0 ? 0.024f : j == 1 ? 0.022f : (j == 5 || j == 10 || j == 15 || j == 20 || j == 25) ? 0.008f : 0.011f;
            return Mathf.Clamp(r, 0.006f, 0.03f) + 0.002f;   // 多 2 毫米：追踪有一点延迟，边缘宁可多露一点真手
        }

        void LateUpdate()
        {
            si = ci = 0;
            if (input && (input.OnDevice || debugShow || editorTest))
            {
                var cam = Camera.main;
                for (int h = 0; h < 2; h++)
                {
                    if (!input.JointsOk[h]) continue;
                    var J = input.JointPos[h];
                    for (int j = 0; j < 26; j++) Ball(J[j], R(h, j));
                    foreach (var chain in Bones)
                        for (int k = 0; k + 1 < chain.Length; k++) Bone(J[chain[k]], J[chain[k + 1]], Mathf.Min(R(h, chain[k]), R(h, chain[k + 1])));
                    if (cam) Arm(h, J[1], cam.transform);
                }
            }
            for (int i = si; i < spheres.Count; i++) if (spheres[i].gameObject.activeSelf) spheres[i].gameObject.SetActive(false);
            for (int i = ci; i < cyls.Count; i++) if (cyls[i].gameObject.activeSelf) cyls[i].gameObject.SetActive(false);
        }

        /// <summary>前臂 + 上臂：肩按头的位置和水平朝向估（头下方、左右各半个肩宽），肘用两段骨头的反向解算（肘往下、往外弯）。</summary>
        void Arm(int hand, Vector3 wrist, Transform head)
        {
            var f = head.forward; f.y = 0; f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, f);
            float side = hand == 0 ? -1 : 1;   // 0 = 左手
            var sh = head.position + right * (side * shoulderHalf) - Vector3.up * shoulderDrop - f * 0.04f;
            var d = wrist - sh; float dist = d.magnitude; if (dist < 0.05f) return;
            var dir = d / dist; float a = upperArm, b = foreArm;
            Vector3 elbow;
            if (dist >= a + b - 0.002f) elbow = sh + dir * a;   // 伸直：肘在连线上
            else
            {
                float cosA = Mathf.Clamp((a * a + dist * dist - b * b) / (2 * a * dist), -1, 1), sinA = Mathf.Sqrt(1 - cosA * cosA);
                var pole = -Vector3.up + right * (side * 0.55f) - f * 0.15f;
                var perp = pole - dir * Vector3.Dot(pole, dir);
                perp = perp.sqrMagnitude > 1e-6f ? perp.normalized : -Vector3.up;
                elbow = sh + dir * (a * cosA) + perp * (a * sinA);
            }
            Bone(wrist, elbow, 0.032f); Ball(elbow, 0.036f);
            Bone(elbow, sh, 0.04f);
        }
    }
}
