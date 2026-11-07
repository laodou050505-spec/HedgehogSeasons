// 四季转盘（木雕底盘 + 四块毛毡软垫，Blender 精修模型 Dial.fbx）：
//   · 正前方偏下（浮岛下沿之下，像汽车仪表台：低头一瞥就能看到，不用侧头），慢慢跟着头转，盘面始终朝着玩家
//   · 换季主要靠“捏住拧手腕”（SijiPlay）：顺时针 = 下一季，逆时针 = 上一季，指针跟着手腕转
//   · 也可以直接捏住拖动：指针跟着手转；每拨过一个扇区，那块软垫弹一下（手感反馈）；松手切到指针所在的季节
//   · 当前季节的软垫微微鼓起；看着 / 手靠近某个扇区时它亮一点
//   盘面在本地 XY 平面、正面朝 -Z；扇区中心角：春 135° 夏 45° 秋 -45° 冬 -135°（x 右为 0°，逆时针为正）
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SeasonDial : MonoBehaviour
    {
        public const float R = 0.068f;
        public static readonly float[] QuadDeg = { 135, 45, -45, -135 };

        public Transform pointer;
        public Transform[] pads = new Transform[4];
        public Transform head;
        // 空间界面：仪表台固定在空间里（不跟着视线走），始终转向玩家；玩家捏住 HUD 的“拖动”把手可以把它拖到身边任意方向（360°）。
        // 位置记成“相对浮岛中心”的偏移（浮岛每关都摆在玩家脚下），存 PlayerPrefs；第一次没有记录时，放在玩家正前方平视略低（约 20° 往下、半臂远）。
        public static readonly Vector3 DefaultDash = new Vector3(0f, -0.19f, 0.52f);   // 第一次摆放：相对头部 右 / 上 / 前
        const string KeyDash = "siji.ui.spatial.v2";   // v2：存“相对玩家朝向”的位置（右 / 上 / 前），每次进关卡按当时的朝向摆回视野里
        /// <summary>位置的参照（浮岛根节点）；空时用世界原点。</summary>
        public Transform origin;
        Vector3 rel; bool hasRel, dragging; Vector3 dragRel0;
        Vector3 local = DefaultDash; bool needPlace = true;
        /// <summary>额外偏移（小岛模式下整组界面往上抬，免得压住小岛远端），由 SijiSpace 平滑设置。</summary>
        public Vector3 extra;
        Vector3 Base => origin ? origin.position : Vector3.zero;
        /// <summary>现在相对浮岛中心的偏移（拖动开始时记下）。</summary>
        public Vector3 Rel => rel;
        public bool Dragging => dragging;
        public void BeginDrag() { dragging = true; dragRel0 = rel; }
        /// <summary>拖动中：从拖动开始时的位置挪 worldDelta（世界坐标）。离玩家太近 / 太远、太高 / 太低时夹住。</summary>
        public void DragBy(Vector3 worldDelta)
        {
            var p = Base + dragRel0 + worldDelta + extra;
            if (head)
            {
                var hp = head.position; var flat = p - hp; float y = flat.y; flat.y = 0;
                float dist = flat.magnitude;
                if (dist < 1e-3f) flat = YawForward * 0.3f; else flat = flat / dist * Mathf.Clamp(dist, 0.3f, 1.3f);
                y = Mathf.Clamp(y, -0.8f, 0.3f);
                p = hp + flat + Vector3.up * y;
            }
            rel = p - Base - extra; hasRel = true;
        }
        /// <summary>玩家拖动过几次（新手引导等“拖一下面板”用）。</summary>
        public int DragCount;
        public void EndDrag()
        {
            dragging = false; DragCount++;
            if (head) local = Quaternion.Inverse(Quaternion.LookRotation(YawForward)) * (Base + rel - head.position);
            PlayerPrefs.SetString(KeyDash, $"{local.x:F3},{local.y:F3},{local.z:F3}"); PlayerPrefs.Save();
        }
        /// <summary>头的水平朝向。</summary>
        public Vector3 YawForward { get { if (!head) return Vector3.forward; var f = head.forward; f.y = 0; return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward; } }
        void LoadDash()
        {
            var v = PlayerPrefs.GetString(KeyDash, "").Split(',');
            var ci = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
            local = v.Length == 3 && float.TryParse(v[0], ns, ci, out var x) && float.TryParse(v[1], ns, ci, out var y) && float.TryParse(v[2], ns, ci, out var z) && new Vector3(x, y, z) != Vector3.zero ? new Vector3(x, y, z) : DefaultDash;
            needPlace = true;
        }
        /// <summary>恢复默认位置（玩家正前方平视略低）。</summary>
        public void ResetPlace() { local = DefaultDash; needPlace = true; PlayerPrefs.DeleteKey(KeyDash); }
        /// <summary>按玩家现在的朝向把仪表台摆回视野里（进关卡 / 离开封面时调用；关卡进行中仍固定在空间里）。</summary>
        public void Replace() { needPlace = true; }
        bool HeadReady => head && head.position.y - Base.y > 0.5f;
        /// <summary>提示卡挂点：仪表台正上方（跟着仪表台一起被拖动）。</summary>
        public Transform CardAnchor { get { if (!cardAnchor) { cardAnchor = new GameObject("CardAnchor").transform; cardAnchor.SetParent(transform, false); } return cardAnchor; } }
        Transform cardAnchor;
        /// <summary>提示卡跟随的目标（刺猬）和挂的高度。</summary>
        public Transform cardTarget; public float cardLift = 0.2f;
        Vector3 cardPos; bool cardInit;
        public float follow = 2.5f;

        public Season season = Season.Summer;
        public float? dragAngle;          // 拖动中：指针跟手（度）
        public int hoverSeason = -1;      // 视线 / 手悬停的扇区
        public int pulseMask;             // 新手引导：这些扇区（按位，1<<季节）一闪一闪地发光

        float ptrDeg = 45, ptrVel;
        readonly float[] padPop = new float[4], padLift = new float[4];
        Vector3[] padBase;
        int lastDragQuad = -1;
        MaterialPropertyBlock mpb;
        Renderer[] padR;
        bool placed;

        void Awake()
        {
            if (!pointer) pointer = transform.Find("Dial_Pointer");
            for (int i = 0; i < 4; i++) if (!pads[i]) pads[i] = transform.Find("Dial_Pad_" + i);
            padBase = new Vector3[4]; padR = new Renderer[4];
            for (int i = 0; i < 4; i++) if (pads[i]) { padBase[i] = pads[i].localPosition; padR[i] = pads[i].GetComponent<Renderer>(); }
            mpb = new MaterialPropertyBlock();
            ptrDeg = QuadDeg[(int)season];
            LoadDash();
        }

        public static int QuadAt(float deg)
        {
            int best = 0; float bd = 999;
            for (int i = 0; i < 4; i++) { float d = Mathf.Abs(Mathf.DeltaAngle(deg, QuadDeg[i])); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        /// <summary>世界坐标点 → 盘面上的角度（度）、半径、离盘面的距离（正 = 盘面前方）。</summary>
        public (float deg, float r, float z) Local(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return (Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, new Vector2(p.x, p.y).magnitude, -p.z);
        }

        /// <summary>射线打到盘面（返回距离和交点角度 / 半径）。</summary>
        public bool Raycast(Ray ray, out float dist, out float deg, out float r)
        {
            dist = 0; deg = 0; r = 0;
            var pl = new Plane(-transform.forward, transform.position);
            if (!pl.Raycast(ray, out dist)) return false;
            var l = Local(ray.GetPoint(dist)); deg = l.deg; r = l.r;
            return r < R * 1.15f;
        }

        /// <summary>转手腕预选了某个季节（还没真正换）：那块软垫弹一下。</summary>
        public void SetSeasonPreview(int se) { if (se >= 0 && se < 4) padPop[se] = 0.8f; }

        public void SetSeason(Season se)
        {
            season = se;
            padPop[(int)se] = 1;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (head)
            {
                // 固定在空间里：第一次（头部追踪就绪后）摆在玩家正前方平视略低，之后只在玩家拖动时移动
                if ((needPlace || !hasRel) && HeadReady && !dragging)
                {
                    rel = head.position + Quaternion.LookRotation(YawForward) * local - Base; hasRel = true; needPlace = false; placed = false;
                }
                var target = (hasRel ? Base + rel : head.position + YawForward * DefaultDash.z + Vector3.up * DefaultDash.y) + extra;
                if (!placed || dragging || (transform.position - target).sqrMagnitude > 1) { transform.position = target; placed = true; }
                else transform.position = Vector3.Lerp(transform.position, target, Mathf.Min(1, dt * 12));   // 换关时浮岛重新摆到玩家脚下：顺滑地跟过去
                var look = transform.position - head.position;
                if (look.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look, Vector3.up), placed ? Mathf.Min(1, dt * 6) : 1);
                if (cardAnchor)
                {
                    // 提示卡 / 引导卡跟着刺猬：挂在刺猬上方、往玩家这边靠一点（刺猬跑到身后也看得到），平滑跟随；没有刺猬时在仪表台正上方
                    Vector3 cp;
                    if (cardTarget)
                    {
                        var hp = cardTarget.position; var toHead = head.position - hp; toHead.y = 0;
                        cp = hp + Vector3.up * cardLift + (toHead.sqrMagnitude > 1e-4f ? toHead.normalized * 0.09f : Vector3.zero);
                        cardPos = cardInit ? Vector3.Lerp(cardPos, cp, 1 - Mathf.Exp(-dt * 3f)) : cp; cardInit = true; cp = cardPos;
                    }
                    else { cp = transform.position + transform.up * 0.165f; cardInit = false; }
                    cardAnchor.SetPositionAndRotation(cp, Quaternion.LookRotation(cp - head.position, Vector3.up));
                }

            }
            // 指针：拖动时直接跟手；否则弹簧回到当前季节（带一点过冲，像拨了一下）
            float targetDeg = dragAngle ?? QuadDeg[(int)season];
            if (dragAngle.HasValue) { ptrDeg = Mathf.LerpAngle(ptrDeg, targetDeg, Mathf.Min(1, dt * 25)); ptrVel = 0; }
            else
            {
                float d = Mathf.DeltaAngle(ptrDeg, targetDeg);
                ptrVel += (d * 160 - ptrVel * 14) * dt;
                ptrDeg += ptrVel * dt;
            }
            if (pointer) pointer.localRotation = Quaternion.Euler(0, 0, ptrDeg);
            // 拖动经过扇区：那一块弹一下
            if (dragAngle.HasValue)
            {
                int q = QuadAt(dragAngle.Value);
                if (q != lastDragQuad) { if (lastDragQuad >= 0) { padPop[q] = 0.7f; SijiAudio.I?.Play("tick"); } lastDragQuad = q; }
            }
            else lastDragQuad = -1;
            // 软垫：当前季节鼓起一点；弹一下；悬停变亮
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int i = 0; i < 4; i++)
            {
                if (!pads[i]) continue;
                padPop[i] = Mathf.Max(0, padPop[i] - dt * 3.2f);
                float lift = (i == (int)season ? 0.0018f : 0) + Mathf.Sin(padPop[i] * Mathf.PI) * 0.0025f + (i == hoverSeason ? 0.003f : 0);   // 被指着：鼓起来
                padLift[i] = Mathf.Lerp(padLift[i], lift, Mathf.Min(1, dt * 12));
                pads[i].localPosition = padBase[i] - Vector3.forward * padLift[i];
                bool hot = i == hoverSeason || (dragAngle.HasValue && i == QuadAt(dragAngle.Value));
                float glow = (hot ? 0.32f + 0.06f * Mathf.Sin(Time.time * 6) : 0) + (i == (int)season ? 0.05f : 0) + padPop[i] * 0.12f;   // 被指着：明显发亮（捏一下就换到这一季）
                if ((pulseMask & (1 << i)) != 0) { float pk = 0.5f + 0.5f * Mathf.Sin(Time.time * 6); glow += 0.22f * pk; padLift[i] = Mathf.Max(padLift[i], 0.002f * pk); }
                padR[i].GetPropertyBlock(mpb);
                mpb.SetColor("_Emission", new Color(glow, glow * 0.92f, glow * 0.8f, 0));
                padR[i].SetPropertyBlock(mpb);
            }
        }
    }
}
