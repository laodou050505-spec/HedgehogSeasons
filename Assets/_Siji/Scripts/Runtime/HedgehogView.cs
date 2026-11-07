// 小刺猬“栗子”的表现层：全部是程序化动作，没有骨骼。
//   · 缩成球：Hog_Main / Hog_Spines 的 blend shape "Curl"（刺滑到球面上、脸缩到前下方），腿收进肚子
//   · 眨眼：blend shape "Blink"，随机间隔
//   · 走路：四条小短腿绕髋部前后摆，身体一颠一颠、左右轻晃
//   · 呼吸：刺微微起伏
//   · 跳一下（被吓回去 / 到家庆祝）：Hop()
// 逻辑层（Sim）只给出位置、朝向和状态，这里负责“像活的”。
using UnityEngine;

namespace Siji
{
    [ExecuteAlways]
    public class HedgehogView : MonoBehaviour
    {
        [Header("部件（由预制体生成工具自动连上）")]
        public Transform body;                 // 身体根：颠、晃、缩球都作用在它上面
        public SkinnedMeshRenderer main, spines;     // 本体（绒毛壳是它们的子物体，自动跟着设权重）
        public Transform[] legs = new Transform[4];   // FL FR BL BR，原点在髋部

        [Header("状态（运行时由玩法驱动）")]
        [Range(0, 1)] public float curlTarget;
        public bool walking;
        [Range(0.2f, 3)] public float walkSpeed = 1;  // 腿的节奏倍率

        [Header("手感")]
        public float curlSpeed = 9;            // 卷起 / 展开的速度
        public float stepRate = 13;            // 步频（弧度 / 秒）
        public float legSwing = 0.55f;         // 腿摆幅（弧度）
        public float bob = 0.0022f;            // 走路颠的高度（米）
        [Tooltip("相机离刺猬多近时才画羊毛绒毛壳（米）。绒毛壳是毛毡质感的关键，玩家正常游玩距离内都要开")]
        public float fuzzDistance = 1.1f;   // 绒毛壳叠绘最费 GPU：只在离得近时开

        public float Curl { get; private set; }
        float phase, blink, blinkT = 2, hopT = -1, hopH, walkK;
        // 所有带形变的渲染器（本体 + 绒毛壳）：同一组权重一起设
        SkinnedMeshRenderer[] skins; int[] curlIdx, blinkIdx;
        Renderer[] fuzz;
        Vector3[] legRest;

        void OnEnable()
        {
            skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            curlIdx = new int[skins.Length]; blinkIdx = new int[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                var m = skins[i].sharedMesh;
                curlIdx[i] = m ? m.GetBlendShapeIndex("Curl") : -1;
                blinkIdx[i] = m ? m.GetBlendShapeIndex("Blink") : -1;
            }
            fuzz = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.name.EndsWith("_Fuzz"));
            legRest = new Vector3[legs.Length];
            for (int i = 0; i < legs.Length; i++) if (legs[i]) legRest[i] = legs[i].localPosition;
        }

        /// <summary>原地蹦一下：height 米（被吓得跳回 / 到家开心）</summary>
        public void Hop(float height = 0.03f) { hopT = 0; hopH = height; }

        /// <summary>立刻切到某个卷曲程度（换关、读档时用，不播动画）</summary>
        public void SnapCurl(float c) { curlTarget = Curl = c; Apply(0); }

        void Update()
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0.016f;
            // 卷曲：先快后慢，带一点点回弹
            Curl = Mathf.MoveTowards(Curl, curlTarget, dt * curlSpeed * (0.35f + Mathf.Abs(curlTarget - Curl)));
            walkK = Mathf.MoveTowards(walkK, walking && Curl < 0.05f ? 1 : 0, dt * 6);
            phase += dt * stepRate * walkSpeed * walkK;
            // 眨眼：2~5 秒一次，偶尔连眨两下
            if (Application.isPlaying) blinkT -= dt;   // 编辑器里不眨眼（截图时不会碰巧闭着眼）
            if (blinkT <= 0) { blink = 1; blinkT = Random.value < 0.2f ? 0.22f : Random.Range(2f, 5f); }
            blink = Mathf.MoveTowards(blink, 0, dt * 7);
            if (hopT >= 0) { hopT += dt / 0.42f; if (hopT >= 1) hopT = -1; }
            // 绒毛壳只在凑近看时画（玩家弯腰凑过来时，羊毛的毛糙感才看得出来）
            var cam = Camera.main;
            bool near = !Application.isPlaying || !cam || (cam.transform.position - transform.position).sqrMagnitude < fuzzDistance * fuzzDistance;
            if (fuzz != null) foreach (var f in fuzz) if (f && f.enabled != near) f.enabled = near;
            Apply(dt);
        }

        void Apply(float dt)
        {
            float c = Smooth(Curl);
            // 眨眼曲线（缩成球时眼睛由 Curl 形变缩成小黑点，不用闭眼）
            float b = Mathf.Sin(Mathf.Clamp01(blink) * Mathf.PI) * (1 - c);
            if (skins != null)
                for (int i = 0; i < skins.Length; i++)
                {
                    if (!skins[i]) continue;
                    if (curlIdx[i] >= 0) skins[i].SetBlendShapeWeight(curlIdx[i], c * 100);
                    if (blinkIdx[i] >= 0) skins[i].SetBlendShapeWeight(blinkIdx[i], b * 100);
                }

            // 腿：走路时对角线同步前后摆；卷起时收进肚子
            float legIn = Mathf.Clamp01(c * 1.6f);
            for (int i = 0; i < legs.Length; i++)
            {
                var l = legs[i]; if (!l) continue;
                bool diag = i == 0 || i == 3;
                float sw = Mathf.Sin(phase + (diag ? 0 : Mathf.PI)) * legSwing * walkK;
                l.localRotation = Quaternion.Euler(sw * Mathf.Rad2Deg, 0, 0);
                l.localScale = Vector3.one * Mathf.Max(1e-3f, 1 - legIn);
                if (legRest != null && i < legRest.Length) l.localPosition = legRest[i] + Vector3.up * (0.006f * legIn);
            }

            if (!body) return;
            // 身体：走路颠（每步一下）+ 左右轻晃；呼吸；蹦跳
            float y = Mathf.Abs(Mathf.Sin(phase)) * bob * walkK;
            if (hopT >= 0) y += Mathf.Sin(hopT * Mathf.PI) * hopH;
            float t = Application.isPlaying ? Time.time : 0;
            float breathe = 1 + Mathf.Sin(t * 2.4f) * 0.012f * (1 - walkK);
            body.localPosition = new Vector3(0, y, 0);
            body.localRotation = Quaternion.Euler(Mathf.Sin(phase * 2) * 2.5f * walkK, 0, Mathf.Sin(phase) * 4f * walkK);
            // 卷起瞬间整个身体压扁再弹回，读起来更“用力”
            float squash = Mathf.Sin(Mathf.Clamp01(Mathf.Abs(curlTarget - Curl)) * Mathf.PI) * 0.08f;
            body.localScale = new Vector3(1 + squash, (1 - squash) * breathe, 1 + squash);
        }

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
    }
}
