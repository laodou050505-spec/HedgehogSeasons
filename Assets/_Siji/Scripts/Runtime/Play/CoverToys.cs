// 封面上的小玩具：不是按钮的毛毡装饰（太阳、云、扣子、星星、蓝莓、橡果、雪花、叶子、瓢虫、小花）和绕牌散步的小刺猬。
//   · 看着它：微微放大（告诉玩家“这个能玩”）
//   · 看着它捏住、移动手：拖到封面上任意位置，松手时“啪”地贴上去弹一下；位置记在 PlayerPrefs，下次打开封面还在
//   · 只捏一下不拖：各自有个小反应——太阳 / 星星 / 雪花转一圈，瓢虫蹦一下，云鼓一下，其他的弹一弹
//   · 小刺猬：捏一下“吱”地缩成刺球、滚一小下，过几秒展开、回头看你一眼，再接着散步
// 按钮优先：视线在按钮上时不选玩具。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public class CoverToys : MonoBehaviour
    {
        class Toy
        {
            public Transform t; public string kind, key; public Vector3 home, scale0; public float r;
            public float hoverK, lift, bounce, spin, spinV, nudge, eaten;
        }

        readonly List<Toy> toys = new List<Toy>();
        Toy hovered, held; bool hogHovered;
        Vector3 grabHand, grabPos; float moved;
        public CoverAnim anim; public Transform hog;
        public float boardW = 0.8f, boardH = 0.5f;
        static string KeyPrefix => "siji.cover.toy.v2." + (Siji.Logic.Loc.En ? "en." : "zh.");
        const string KeyTouched = "siji.cover.toyTouched";
        // 轻提醒：玩家还没碰过任何摆件时，每隔 2.6 秒轮到一个摆件轻轻晃一下、鼓一下（像在招手“我能动”）；碰过一次就不再提醒
        float nudgeT = 1.5f; int nudgeIdx; bool touched;
        void Awake() { touched = PlayerPrefs.GetInt(KeyTouched, 0) == 1; }
        void MarkTouched() { if (touched) return; touched = true; PlayerPrefs.SetInt(KeyTouched, 1); PlayerPrefs.Save(); }

        public bool Hovering => hovered != null || hogHovered;
        static bool IsFood(string kind) => kind == "Berries" || kind == "Acorn" || kind == "Apple";
        public bool Holding => held != null;

        /// <summary>登记一个玩具（t 的原点就是它的中心）。读回上次摆放的位置。</summary>
        public void Add(Transform t, string kind)
        {
            var toy = new Toy { t = t, kind = kind, key = KeyPrefix + kind + "." + toys.Count, home = t.localPosition, scale0 = t.localScale };
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); toy.r = Mathf.Max(0.012f, Mathf.Max(b.extents.x, b.extents.y) / Mathf.Max(1e-4f, transform.lossyScale.x)); }
            else toy.r = 0.02f;
            var v = PlayerPrefs.GetString(toy.key, "").Split(',');
            if (v.Length == 2 && float.TryParse(v[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x)
                && float.TryParse(v[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var y))
                t.localPosition = new Vector3(x, y, MovedZ);
            toys.Add(toy);
        }

        // 挪过的玩具稍微浮在字牌和飘带前面（像贴在最上层的布片），不会被盖住
        const float MovedZ = -0.013f, HeldZ = -0.03f;

        /// <summary>每帧由 SijiUI 调用：视线选中哪个玩具（视线在按钮上时传 null 清掉）。</summary>
        float hoverDwell; Toy candidate; bool candHog;
        public void UpdateHover(Ray? gaze)
        {
            hovered = null; hogHovered = false;
            if (held != null || !gaze.HasValue) { candidate = null; candHog = false; hoverDwell = 0; return; }
            var ray = gaze.Value; float best = float.MaxValue;
            foreach (var toy in toys)
            {
                if (!toy.t) continue;
                var d = toy.t.position - ray.origin; float dist = d.magnitude; if (dist < 0.05f) continue;
                float lim = Mathf.Atan2(toy.r * transform.lossyScale.x * 1.15f, dist) * Mathf.Rad2Deg;
                float a = Vector3.Angle(ray.direction, d);
                if (a < lim && a / lim < best) { best = a / lim; hovered = toy; }
            }
            bool newHog = false;
            if (hog)
            {
                var c = hog.position + hog.up * 0.035f * hog.lossyScale.y; var d = c - ray.origin;
                float lim = Mathf.Atan2(0.05f * hog.lossyScale.x, d.magnitude) * Mathf.Rad2Deg;
                float a = Vector3.Angle(ray.direction, d);
                if (a < lim && a / lim < best) { hovered = null; newHog = true; }
            }
            // 注视停留 0.15 秒才选中（和按钮的 GripMorph 一样；视线快速扫过不选中，放下手后视线落在摆件上不会"一直被选中"）
            if (hovered != candidate || newHog != candHog) { candidate = hovered; candHog = newHog; hoverDwell = 0; }
            hoverDwell += Time.unscaledDeltaTime;
            if (hoverDwell < 0.15f) { hovered = null; return; }
            hogHovered = candHog;
        }

        /// <summary>捏下去：选中的玩具被拿起（小刺猬直接缩成球）。没选中返回 false。</summary>
        public bool Begin(Vector3 handPt)
        {
            if (hogHovered && anim) { anim.Poke(); MarkTouched(); return true; }
            if (hovered == null) return false;
            held = hovered; hovered = null; grabHand = handPt; grabPos = held.t.localPosition; moved = 0; MarkTouched();
            SijiAudio.I?.Play("grab");
            return true;
        }

        /// <summary>捏着移动：手的位移（放大 1.6 倍）投到封面平面上，玩具跟着走，不出封面范围太多。</summary>
        public void Drag(Vector3 handPt)
        {
            if (held == null) return;
            var d = transform.InverseTransformVector((handPt - grabHand) * 1.6f);
            moved = Mathf.Max(moved, new Vector2(d.x, d.y).magnitude);
            if (moved < 0.006f) return;   // 手抖不算拖
            var p = grabPos + new Vector3(d.x, d.y, 0);
            p.x = Mathf.Clamp(p.x, -boardW * 0.5f - 0.04f, boardW * 0.5f + 0.04f);
            p.y = Mathf.Clamp(p.y, -boardH * 0.5f - 0.16f, boardH * 0.5f + 0.04f);   // 往下能拖出板子（栗子在板子下沿散步，吃的要能递到它嘴边）
            held.t.localPosition = new Vector3(p.x, p.y, held.t.localPosition.z);
        }

        /// <summary>松手：拖过就贴在新位置（记住）；没拖就是“点一下”，按种类做个小反应。</summary>
        public void End()
        {
            if (held == null) return;
            var toy = held; held = null;
            // 小彩蛋：果子 / 橡果拖到刺猬身上 = 喂它吃，它开心地蹦，吃的慢慢缩没了，过一会儿回到原处
            // 判定在封面平面里量（玩家看过去重叠就算递到了，不管前后深度）
            var dl = transform.InverseTransformPoint(toy.t.position) - transform.InverseTransformPoint(anim ? anim.HogCenter : Vector3.zero); dl.z = 0;
            if (moved >= 0.006f && anim && IsFood(toy.kind) && dl.magnitude * transform.lossyScale.x < anim.HogRadius * 1.3f + toy.r * transform.lossyScale.x * 0.6f)
            {
                toy.eaten = 1; anim.Happy();
                return;
            }
            if (moved >= 0.006f)
            {
                var p = toy.t.localPosition;
                toy.t.localPosition = new Vector3(p.x, p.y, MovedZ);
                PlayerPrefs.SetString(toy.key, $"{p.x:F4},{p.y:F4}"); PlayerPrefs.Save();
                toy.bounce = 1; SijiAudio.I?.Play("press");
                return;
            }
            switch (toy.kind)
            {
                case "Sun": case "Star": case "Flake": toy.spinV = 720; SijiAudio.I?.Play("hint"); break;   // 转一圈
                case "Ladybug": toy.bounce = 1.6f; SijiAudio.I?.Play("tick"); break;                         // 蹦一下
                case "Cloud": toy.bounce = 1.3f; SijiAudio.I?.Play("panel"); break;                          // 鼓一下
                default: toy.bounce = 1; SijiAudio.I?.Play("press"); break;
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!touched && toys.Count > 0 && held == null)
            {
                nudgeT -= dt;
                if (nudgeT <= 0) { nudgeT = 2.6f; nudgeIdx = (nudgeIdx + 1) % toys.Count; toys[nudgeIdx].nudge = 1; }
            }
            foreach (var toy in toys)
            {
                if (!toy.t) continue;
                bool isHeld = toy == held;
                toy.hoverK = Mathf.MoveTowards(toy.hoverK, toy == hovered || isHeld ? 1 : 0, dt * 7);
                toy.lift = Mathf.MoveTowards(toy.lift, isHeld ? 1 : 0, dt * 8);
                toy.bounce = Mathf.Max(0, toy.bounce - dt * 2.2f);
                // 转圈：带阻尼的角速度
                if (toy.spinV > 0) { toy.spin += toy.spinV * dt; toy.spinV = Mathf.Max(0, toy.spinV - 900 * dt); }
                else toy.spin = Mathf.LerpAngle(toy.spin, Mathf.Round(toy.spin / 360) * 360, dt * 6);
                float pop = Mathf.Sin(toy.bounce * Mathf.PI * 1.5f) * 0.18f * Mathf.Min(1, toy.bounce);
                toy.nudge = Mathf.Max(0, toy.nudge - dt * 1.4f);
                float nd = toy.nudge > 0 ? Mathf.Sin((1 - toy.nudge) * Mathf.PI) : 0;   // 0→1→0 的一下
                pop += 0.07f * nd;
                float s = 1 + 0.1f * toy.hoverK + 0.08f * toy.lift + pop;
                if (toy.eaten > 0)
                {
                    // 吃掉：0.5 秒缩没 → 藏 3 秒 → 回到原来的位置、从小慢慢长出来
                    toy.eaten += dt;
                    float e = toy.eaten - 1;
                    if (e < 0.5f) s *= 1 - e / 0.5f;
                    else if (e < 3.5f) { s = 0.001f; if (toy.t.localPosition != toy.home) toy.t.localPosition = toy.home; }
                    else if (e < 4.1f) s *= (e - 3.5f) / 0.6f;
                    else toy.eaten = 0;
                    toy.t.localScale = toy.scale0 * Mathf.Max(0.001f, s);
                    continue;
                }
                toy.t.localScale = toy.scale0 * s;
                // 拿在手里：浮到最前面、轻轻摇摆
                var p = toy.t.localPosition;
                float zRest = Mathf.Abs(p.x - toy.home.x) + Mathf.Abs(p.y - toy.home.y) > 1e-4f ? MovedZ : toy.home.z;
                p.z = Mathf.Lerp(zRest, HeldZ, toy.lift);
                if (toy.kind == "Ladybug" && toy.bounce > 0) p.z -= Mathf.Sin(toy.bounce / 1.6f * Mathf.PI) * 0.015f;   // 瓢虫往外蹦
                toy.t.localPosition = p;
                toy.t.localRotation = Quaternion.Euler(0, 0, toy.spin + (isHeld ? Mathf.Sin(Time.time * 7) * 6 : 0) + Mathf.Sin(toy.bounce * 9) * 8 * Mathf.Min(1, toy.bounce) + (toy.nudge > 0 ? Mathf.Sin((1 - toy.nudge) * Mathf.PI * 4) * 9 * toy.nudge : 0));
            }
        }
    }
}
