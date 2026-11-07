// 界面零件（全部是 3D 毛毡 / 木头，和场景同一种质感）：木牌、毛毡按钮、文字、毛毡星星、季节小图标、手势小图标。
// 约定：每个零件都在父物体的本地 XY 平面上，正面朝 -Z（面板整体用 LookRotation(面板 - 头) 朝向玩家）。
using System.Collections.Generic;
using Siji.Logic;
using TMPro;
using UnityEngine;

namespace Siji
{
    public class UIButton : MonoBehaviour
    {
        public string id;
        public Vector2 size;
        public System.Action onPress;
        public bool interactable = true;
        public Color color = Color.white;
        public Color labelColor = new Color32(59, 42, 32, 255);
        public float faceZ = -0.0072f;     // 文字相对按钮根节点的 z（垫子正面再往前一点）
        public TextMeshPro label;
        public Transform pad;
        [HideInInspector] public bool hovered;
        /// <summary>新手引导点名这个按钮：一呼一吸地放大、发暖光，提示“捏这里”。</summary>
        [HideInInspector] public bool attention;
        Renderer padR; MaterialPropertyBlock mpb; float hoverK, pressK; bool wasHovered;
        Vector3 padBase, scale0; bool scaled;

        void Awake() { mpb = new MaterialPropertyBlock(); }
        /// <summary>命中范围占按钮大小的比例（GripMorph 缩成小球时变小）。</summary>
        [HideInInspector] public float hitScale = 1;
        public void Init(Transform padT)
        {
            pad = padT; padR = padT.GetComponent<Renderer>(); padBase = padT.localPosition;
            Apply();
        }

        /// <summary>射线打到按钮正面（矩形）。</summary>
        public bool Hit(Ray r, out float dist)
        {
            dist = 0;
            if (!isActiveAndEnabled) return false;
            var pl = new Plane(-transform.forward, transform.position);
            if (!pl.Raycast(r, out dist)) return false;
            var p = transform.InverseTransformPoint(r.GetPoint(dist));
            var s = transform.lossyScale;
            float hx = Mathf.Max(size.x * hitScale, Mathf.Min(size.x, 0.04f)) * 0.5f, hy = Mathf.Max(size.y * hitScale, Mathf.Min(size.y, 0.04f)) * 0.5f;
            return Mathf.Abs(p.x) < hx && Mathf.Abs(p.y) < hy && Vector3.Dot(r.direction, transform.forward) > 0;
        }

        public void Press()
        {
            if (!interactable) return;
            pressK = 1;
            SijiAudio.I?.Play("press");
            onPress?.Invoke();
        }

        void Apply()
        {
            if (!padR) return;
            mpb ??= new MaterialPropertyBlock();   // 在隐藏的父物体下创建时 Awake 还没跑
            var c = interactable ? color : Color.Lerp(color, new Color(0.62f, 0.6f, 0.58f), 0.75f);
            // 看着它：颜色明显提亮、发暖光（一眼看出“捏一下会按到这个”）
            if (interactable && hoverK > 0) c = Color.Lerp(c, Color.Lerp(c, new Color(1f, 0.97f, 0.86f), 0.45f), hoverK);
            padR.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", c);
            float att = attention && interactable ? 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f) : 0;
            float g = interactable ? hoverK * (0.3f + 0.08f * Mathf.Sin(Time.time * 6)) + att * 0.22f : 0;
            mpb.SetColor("_Emission", new Color(g, g * 0.92f, g * 0.75f, 0));
            padR.SetPropertyBlock(mpb);
            if (label) label.color = interactable ? labelColor : new Color(0.45f, 0.4f, 0.36f, 0.8f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (hovered && interactable && !wasHovered) SijiAudio.I?.Play("hover");
            wasHovered = hovered && interactable;
            hoverK = Mathf.MoveTowards(hoverK, hovered && interactable ? 1 : 0, dt * 8);
            pressK = Mathf.MoveTowards(pressK, 0, dt * 5);
            if (pad)
            {
                // 看着它：微微鼓出来；按下：陷进去再弹回
                float z = -hoverK * 0.004f + Mathf.Sin(pressK * Mathf.PI) * 0.004f;
                pad.localPosition = padBase + new Vector3(0, 0, z);
                if (label) label.transform.localPosition = new Vector3(label.transform.localPosition.x, label.transform.localPosition.y, faceZ + z);
            }
            // 看着它：整个按钮放大一点（命中区域也跟着变大，不容易滑掉）
            if (!scaled) { scale0 = transform.localScale; scaled = true; }
            float att2 = attention && interactable && hoverK < 0.5f ? 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f) : 0;
            transform.localScale = scale0 * (1 + 0.12f * hoverK * (2 - hoverK) + 0.12f * att2);
            Apply();
        }
    }

    /// <summary>拖动把手：平时是一颗和按钮同色的毛毡小球；视线 / 手指过去时展开成“拖动”按钮（命中范围一直按按钮大小算，靠近小球就会展开）。</summary>
    public class GripMorph : MonoBehaviour
    {
        UIButton b; Transform ball; float k, lookT; Vector3 labelS;
        /// <summary>看着小球多久才展开（视线扫过不展开：玩家看刺猬时视线常常掠过它）。</summary>
        public float openDelay = 0.35f;
        public static void Attach(UIButton b, float ballR = 0.011f)
        {
            var g = b.gameObject.AddComponent<GripMorph>(); g.b = b;
            var mc = new MeshCombiner(); mc.Ellipsoid(Vector3.zero, Vector3.one * ballR, Quaternion.identity, Color.white, Vector3.zero, 16, 12);
            g.ball = new GameObject("Ball").transform; g.ball.SetParent(b.transform, false); g.ball.localPosition = new Vector3(0, 0, -0.004f);
            g.ball.gameObject.AddComponent<MeshFilter>().sharedMesh = mc.ToMesh("GripBall");
            var r = g.ball.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = FeltLibrary.Get("UIFelt"); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", b.color); mpb.SetFloat("_CamLight", 1); r.SetPropertyBlock(mpb);
            if (b.label) g.labelS = b.label.transform.localScale;
        }
        void LateUpdate()
        {
            if (!b) return;
            lookT = b.hovered ? lookT + Time.unscaledDeltaTime : 0;
            bool open = (b.hovered && (lookT >= openDelay || k > 0.5f)) || b.attention;
            k = Mathf.MoveTowards(k, open ? 1 : 0, Time.unscaledDeltaTime * 7);
            b.hitScale = Mathf.Lerp(0.42f, 1f, k);   // 缩成小球时只有小球那一点能看中，展开后整块都算
            float e = k * k * (3 - 2 * k);
            if (b.pad) { b.pad.localScale = Vector3.one * Mathf.Max(0.001f, e); b.pad.gameObject.SetActive(e > 0.01f); }
            if (b.label) { b.label.transform.localScale = labelS * Mathf.Max(0.001f, e); b.label.gameObject.SetActive(e > 0.05f); }
            ball.localScale = Vector3.one * Mathf.Max(0.001f, 1 - e) * (1 + 0.06f * Mathf.Sin(Time.time * 3));
            ball.gameObject.SetActive(e < 0.99f);
        }
    }

    /// <summary>单行文字超宽就按比例缩小字号（TMP 自带的自动缩放按 0.05 一档跳，我们的字号太小用不了）。文字一变就重算。</summary>
    public class TextFit : MonoBehaviour
    {
        public float max, width; TextMeshPro tmp; string last;
        public void Apply()
        {
            if (!tmp) tmp = GetComponent<TextMeshPro>();
            last = tmp.text;
            tmp.fontSize = max;
            float w = tmp.GetPreferredValues(last).x;
            tmp.fontSize = w > width ? Mathf.Max(max * 0.45f, max * width / w) : max;
        }
        void LateUpdate() { if (tmp && tmp.text != last) Apply(); }
    }

    public static class UIKit
    {
        public static readonly Color Ink = new Color32(59, 42, 32, 255);
        public static readonly Color Cream = new Color32(255, 250, 240, 255);
        static TMP_FontAsset font; static float unit = -1;
        /// <summary>1 号字的高度（米）：fontSize = 想要的字高 / TextUnit。至少建过一次 Text 之后才准。</summary>
        public static float TextUnit => unit > 0 ? unit : 0.01f;
        static Mesh starMesh;

        public static Color Hex(string h) => SeasonDirector.Hex(h);

        static MaterialPropertyBlock camMpb;
        /// <summary>界面 / 封面 / 转盘：子物体全部开 Felt 的 _CamLight（光跟着视角走，玩家朝哪个方向颜色都一样亮）。用 MPB，不动共用材质。</summary>
        public static void CamLight(Transform root)
        {
            camMpb ??= new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(camMpb);
                camMpb.SetFloat("_CamLight", 1);
                r.SetPropertyBlock(camMpb);
            }
        }
        public static TMP_FontAsset Font => font ? font : (font = Resources.Load<TMP_FontAsset>("UI/ZCOOLKuaiLe SDF"));

        static Transform Node(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; return t;
        }

        static void Mesh(Transform t, Mesh m, Material mat, bool shadows = false)
        {
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>
        /// 面板：圆边木框 + 嵌在里面、微微鼓起的奶油色毛毡 + 一圈棕色虚线缝线。
        /// 毛毡正面大约在 z = -0.82·thick，文字 / 按钮放在 z ≤ -thick 即可。
        /// </summary>
        public static Transform Board(Transform parent, string name, Vector3 pos, float w, float h, float corner = 0.012f, float thick = 0.006f)
        {
            var t = Node(name, parent, pos);
            float mn = Mathf.Min(w, h);
            float ex = Mathf.Clamp(mn / Mathf.Max(corner, 1e-4f) * 0.9f, 4, 12);
            // 木框：板子 + 一圈半圆木边（侧面和正面边缘都是圆的）
            float tw = thick * 0.55f, rr = tw * 0.5f;
            var mc = new MeshCombiner();
            var inner = UIShapes.SuperEllipse(w - rr * 2, h - rr * 2, ex, 128);
            mc.Extrude(inner, tw, new Vector3(0, 0, -tw * 0.5f), Quaternion.identity, Color.white);
            var loop = new List<Vector3>(); foreach (var q in inner) loop.Add(new Vector3(q.x, q.y, -rr)); loop.Add(loop[0]); loop.Add(loop[1]);
            mc.Tube(loop, rr, rr, 10, Color.white);
            Mesh(Node("Wood", t, Vector3.zero), mc.ToMesh("BoardWood"), FeltLibrary.Get("UIBoard"));
            // 毛毡面
            float m = Mathf.Clamp(mn * 0.065f, 0.007f, 0.026f);
            float fw = w - m * 2, fh = h - m * 2, ft = thick * 0.32f, fz = -tw + 0.0003f;
            var felt = Node("Felt", t, new Vector3(0, 0, fz));
            Mesh(felt, UIShapes.PillowEx(fw, fh, ft, ex), FeltLibrary.Get("UIPanel"));
            // 缝线
            float fm = Mathf.Min(fw, fh), sIn = Mathf.Clamp(fm * 0.05f, 0.0045f, 0.016f);
            float L = Mathf.Clamp(fm * 0.03f, 0.0032f, 0.0085f);
            Stitches(felt, UIShapes.SuperEllipse(fw - sIn * 2, fh - sIn * 2, ex, 128), p => UIShapes.PillowZ(p, fw, fh, ft, ex), L, L * 0.62f, L * 0.17f, StitchBrown);
            return t;
        }

        public static readonly Color StitchBrown = new Color32(138, 90, 54, 255);

        /// <summary>沿闭合轮廓的一圈虚线缝线（每针是一小段鼓鼓的毛线）；z(p) 给出毛毡表面高度。</summary>
        public static Transform Stitches(Transform parent, List<Vector2> outline, System.Func<Vector2, float> zAt, float dash, float gap, float r, Color c)
        {
            int n = outline.Count;
            var cum = new float[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + Vector2.Distance(outline[i], outline[(i + 1) % n]);
            float total = cum[n], step = dash + gap;
            int count = Mathf.Max(4, Mathf.RoundToInt(total / step)); step = total / count;
            Vector2 At(float d, out Vector2 tan)
            {
                d = Mathf.Repeat(d, total);
                int k = 0; while (k < n - 1 && cum[k + 1] < d) k++;
                var a = outline[k]; var b = outline[(k + 1) % n];
                tan = (b - a).normalized;
                return Vector2.Lerp(a, b, (d - cum[k]) / Mathf.Max(1e-6f, cum[k + 1] - cum[k]));
            }
            var mc = new MeshCombiner();
            for (int i = 0; i < count; i++)
            {
                var p = At(i * step + step * 0.5f, out var tan);
                float z = zAt(p) - r * 0.35f;
                var rot = Quaternion.FromToRotation(Vector3.right, new Vector3(tan.x, tan.y, 0));
                mc.Ellipsoid(new Vector3(p.x, p.y, z), new Vector3(dash * 0.5f, r, r * 0.8f), rot, c, Vector3.zero, 7, 4);
            }
            var tr = Node("Stitches", parent, Vector3.zero);
            Mesh(tr, mc.ToMesh("Stitches"), FeltLibrary.Get("UIFelt"));
            return tr;
        }

        /// <summary>文字（站酷快乐体，中英文都有）。h = 字高（米）；maxW > 0 时自动换行；fit > 0 时单行、超宽就自动缩小字号（英文往往更长）。</summary>
        public static TextMeshPro Text(Transform parent, string text, Vector3 pos, float h, TextAlignmentOptions align = TextAlignmentOptions.Center, float maxW = 0, Color? color = null, float fit = 0)
        {
            var t = Node("Text", parent, pos);
            var tmp = t.gameObject.AddComponent<TextMeshPro>();
            if (Font) tmp.font = Font;
            if (unit < 0)
            {
                tmp.fontSize = 10; tmp.text = "测"; tmp.ForceMeshUpdate();
                unit = Mathf.Max(1e-4f, tmp.GetPreferredValues("测").y / 10f);
            }
            tmp.fontSize = h / unit;
            tmp.alignment = align;
            tmp.color = color ?? Ink;
            tmp.textWrappingMode = maxW > 0 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(maxW > 0 ? maxW : fit > 0 ? fit : 1, h * 1.4f);
            tmp.text = text;
            if (fit > 0 && maxW <= 0) { var f = tmp.gameObject.AddComponent<TextFit>(); f.max = h / unit; f.width = fit; f.Apply(); }
            tmp.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tmp;
        }

        /// <summary>毛毡按钮：鼓鼓的彩色毛毡垫 + 一圈深色缝线 + 文字（深色垫子用奶油色字）。puff = 鼓起高度 / 短边。</summary>
        public static UIButton Button(Transform parent, string id, string label, Vector3 pos, float w, float h, string colorHex, System.Action onPress, float textH = 0, float puff = 0.18f, float stitchIn = 0.13f)
        {
            var t = Node("Btn_" + id, parent, pos);
            var b = t.gameObject.AddComponent<UIButton>();
            b.id = id; b.size = new Vector2(w, h); b.onPress = onPress; b.color = Hex(colorHex);
            float mn = Mathf.Min(w, h), th = mn * puff, ex = UIShapes.CornerEx(0.55f);
            var pad = Node("Pad", t, new Vector3(0, 0, -0.001f));
            Mesh(pad, UIShapes.PillowEx(w, h, th, ex), FeltLibrary.Get("UIFelt"));
            float sIn = mn * stitchIn, L = Mathf.Clamp(mn * 0.085f, 0.0022f, 0.006f);
            var sc = Color.Lerp(b.color, new Color(0.3f, 0.17f, 0.09f), 0.42f);
            Stitches(pad, UIShapes.SuperEllipse(w - sIn * 2, h - sIn * 2, ex, 72), p => UIShapes.PillowZ(p, w, h, th, ex), L, L * 0.6f, L * 0.18f, sc);
            float lum = b.color.r * 0.3f + b.color.g * 0.59f + b.color.b * 0.11f;
            b.labelColor = lum > 0.74f ? Ink : Cream;
            b.faceZ = -0.001f - th - 0.0012f;
            if (!string.IsNullOrEmpty(label))
            {
                b.label = Text(t, label, new Vector3(0, 0, b.faceZ), textH > 0 ? textH : h * 0.42f, fit: w * 0.84f);
                if (lum <= 0.74f) { b.label.outlineWidth = 0.18f; b.label.outlineColor = Color.Lerp(b.color, new Color(0.25f, 0.14f, 0.08f), 0.55f); }
            }
            b.Init(pad);
            return b;
        }

        /// <summary>毛毡星星（lit = 亮黄，否则是没点亮的灰米色）。</summary>
        public static Transform Star(Transform parent, Vector3 pos, float r, bool lit)
        {
            if (!starMesh) starMesh = UIShapes.Puff(UIShapes.ChubbyStar(1, 0.56f), 0.42f, 0.5f, 12);
            var t = Node("Star", parent, pos);
            t.localScale = new Vector3(r, r, r);
            Mesh(t, starMesh, FeltLibrary.Get(lit ? "UIStarOn" : "UIStarOff"));
            return t;
        }

        static Mesh dotMesh;
        /// <summary>圆圆的毛毡小球（音量格）。</summary>
        public static Transform Dot(Transform parent, Vector3 pos, float r, bool lit)
        {
            if (!dotMesh) dotMesh = UIShapes.Puff(UIShapes.SuperEllipse(2, 2, 2, 40), 0.7f, 0.5f, 8);
            var t = Node("Dot", parent, pos);
            t.localScale = new Vector3(r, r, r);
            Mesh(t, dotMesh, FeltLibrary.Get(lit ? "UIStarOn" : "UIStarOff"));
            return t;
        }

        public static void SetStar(Transform star, bool lit) { if (star) star.GetComponent<MeshRenderer>().sharedMaterial = FeltLibrary.Get(lit ? "UIStarOn" : "UIStarOff"); }

        public static readonly string[] SeasonHex = { "#f49fbc", "#ffcc45", "#ee8038", "#8cccf7" };
        public static readonly string[] SeasonName = { "春", "夏", "秋", "冬" };

        /// <summary>季节小图标：季节色的圆毛毡垫 + 转盘上同款的奶油色贴花。</summary>
        public static Transform SeasonChip(Transform parent, Vector3 pos, Season se, float d, Transform dialModel)
        {
            var t = Node("Chip_" + se, parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(d, d, d * 0.16f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex(SeasonHex[(int)se])); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            WoodRing(t, d);
            var src = dialModel ? dialModel.Find("Dial_Icon_" + (int)se) : null;
            if (src)
            {
                var icon = Object.Instantiate(src.gameObject, t).transform;
                icon.name = "Icon";
                var mf = icon.GetComponent<MeshFilter>();
                var b = mf.sharedMesh.bounds;
                float k = d * 0.62f / Mathf.Max(b.size.x, b.size.y);
                icon.localRotation = Quaternion.identity; icon.localScale = Vector3.one * k;
                icon.localPosition = -new Vector3(b.center.x, b.center.y, 0) * k + new Vector3(0, 0, -d * 0.17f - b.max.z * k);
                foreach (var r in icon.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var core = dialModel.Find("Dial_IconCore_" + (int)se);
                if (core)
                {
                    var c2 = Object.Instantiate(core.gameObject, t).transform;
                    c2.localRotation = Quaternion.identity; c2.localScale = icon.localScale; c2.localPosition = icon.localPosition;
                }
            }
            return t;
        }

        /// <summary>圆形小徽章外面的一圈木环。</summary>
        static void WoodRing(Transform t, float d)
        {
            var mc = new MeshCombiner(); var loop = new List<Vector3>();
            float R = d * 0.53f, r = d * 0.075f;
            for (int i = 0; i <= 41; i++) { float a = i / 40f * Mathf.PI * 2; loop.Add(new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, -r * 0.6f)); }
            mc.Tube(loop, r, r, 8, Color.white);
            Mesh(Node("Ring", t, Vector3.zero), mc.ToMesh("WoodRing"), FeltLibrary.Get("UIBoard"));
        }

        /// <summary>手势小图标：奶油色毛毡的小手（掌心 + 五根手指）。</summary>
        /// <summary>锁住的关卡：一把缝上去的毛毡小锁（深棕锁身 + 奶油色锁梁 + 锁孔）。</summary>
        public static Transform Lock(Transform parent, Vector3 pos, float d)
        {
            var t = Node("Lock", parent, pos);
            var body = Node("Body", t, new Vector3(0, -d * 0.12f, 0));
            Mesh(body, UIShapes.Pillow(d * 0.9f, d * 0.68f, d * 0.14f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#8a6a4c")); body.GetComponent<Renderer>().SetPropertyBlock(mpb);
            var mc = new MeshCombiner(); var cream = new Color(0.93f, 0.86f, 0.74f);
            var arc = new List<Vector3>();
            for (int i = 0; i <= 12; i++) { float a = Mathf.PI * i / 12f; arc.Add(new Vector3(Mathf.Cos(a) * d * 0.27f, d * 0.2f + Mathf.Sin(a) * d * 0.3f, d * 0.02f)); }
            mc.Tube(arc, d * 0.07f, d * 0.07f, 8, cream, Vector3.zero);
            mc.Ellipsoid(new Vector3(0, -d * 0.1f, -d * 0.1f), new Vector3(d * 0.09f, d * 0.12f, d * 0.03f), Quaternion.identity, new Color(0.35f, 0.24f, 0.17f), Vector3.zero, 8, 6);
            var sh = Node("Shackle", t, Vector3.zero);
            Mesh(sh, mc.ToMesh("LockIcon"), FeltLibrary.Get("FeltCream"));
            return t;
        }

        /// <summary>小季节轮：深色毛毡圆底 + 四块季节色软垫（左上春、右上夏、右下秋、左下冬，和面板转盘一致）+ 指针（本地 +X 为 0°，绕 Z 转）
        /// + 盘顶左右两道弧形箭头（左 = 往左转 / 上一季，右 = 往右转 / 下一季）。正面朝 -Z（朝着看的人）。</summary>
        public static Transform SeasonWheel(Transform parent, Vector3 pos, float R, out Transform needle, out Renderer arrowL, out Renderer arrowR)
        {
            var t = Node("SeasonWheel", parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(R * 2.3f, R * 2.3f, R * 0.32f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#3f5d63")); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            // 四块季节软垫（扇形，中间略鼓）
            var v = new List<Vector3>(); var c = new List<Color>(); var n = new List<Vector3>(); var tri = new List<int>();
            for (int q = 0; q < 4; q++)
            {
                var col = Hex(SeasonHex[q]); float mid = SeasonDial.QuadDeg[q];
                const int N = 8; int o = v.Count;
                for (int i = 0; i <= N; i++)
                {
                    float a = (mid - 41 + 82f * i / N) * Mathf.Deg2Rad; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    v.Add(d * R * 0.24f + Vector3.forward * -R * 0.44f); v.Add(d * R * 0.6f + Vector3.forward * -R * 0.52f); v.Add(d * R * 0.93f + Vector3.forward * -R * 0.4f);
                    for (int k = 0; k < 3; k++) { c.Add(col); n.Add(Vector3.back); }
                }
                for (int i = 0; i < N; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        int a0 = o + i * 3 + k, a1 = a0 + 1, b0 = a0 + 3, b1 = b0 + 1;
                        tri.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                    }
            }
            var m = new Mesh { name = "WheelPads" }; m.SetVertices(v); m.SetColors(c); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
            // 法线 / 绕序：正面朝 -Z
            var nn = m.normals; m.RecalculateNormals(); if (m.normals[0].z > 0) { tri.Reverse(); m.SetTriangles(tri, 0); } m.SetNormals(nn);
            Mesh(Node("Pads", t, Vector3.zero), m, FeltLibrary.Get("FeltCream"));
            // 指针
            var nd = Node("Needle", t, new Vector3(0, 0, -R * 0.66f)); needle = nd;
            var mc = new MeshCombiner(); var brown = Hex("#4a3426");
            mc.Tube(new[] { Vector3.zero, new Vector3(R * 0.8f, 0, 0) }, R * 0.1f, R * 0.045f, 8, brown, Vector3.zero);
            mc.Ellipsoid(Vector3.zero, new Vector3(R * 0.18f, R * 0.18f, R * 0.12f), Quaternion.identity, new Color(0.98f, 0.93f, 0.85f), Vector3.zero, 10, 6);
            Mesh(nd, mc.ToMesh("WheelNeedle"), FeltLibrary.Get("FeltCream"));
            arrowL = WheelArrow(t, R, -1); arrowR = WheelArrow(t, R, 1);
            return t;
        }

        static Renderer WheelArrow(Transform t, float R, int dir)
        {
            var mc = new MeshCombiner(); var arc = new List<Vector3>();
            float a0 = dir > 0 ? 82 : 98, a1 = dir > 0 ? 28 : 152, rr = R * 1.42f;
            for (int i = 0; i <= 10; i++) { float a = Mathf.Lerp(a0, a1, i / 10f) * Mathf.Deg2Rad; arc.Add(new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, -R * 0.2f)); }
            mc.Tube(arc, R * 0.11f, R * 0.11f, 8, Color.white, Vector3.zero);
            var tip = arc[arc.Count - 1]; var dv = (arc[arc.Count - 1] - arc[arc.Count - 3]).normalized;
            mc.Cone(tip, dv, R * 0.26f, R * 0.42f, 10, Vector3.zero, Color.white);
            var node = Node(dir > 0 ? "ArrowR" : "ArrowL", t, Vector3.zero);
            Mesh(node, mc.ToMesh("WheelArrow"), FeltLibrary.Get("FeltCream"));
            return node.GetComponent<Renderer>();
        }

        /// <summary>换季手势图标：深色毛毡圆章 + 木圈，里面一只竖大拇指的奶油色毛毡拳头，拇指尖上顶着一个小季节轮，旁边一道暖色弧形箭头指向歪的方向。
        /// dir = +1 往右歪（顺时针，下一季）/ -1 往左歪（逆时针，上一季）。子节点 "Arrow" 是拇指 + 小轮（枢轴在拇指根），可以朝 dir 方向来回歪。</summary>
        public static Transform TurnChip(Transform parent, Vector3 pos, float d, int dir)
        {
            var t = Node("Chip_Turn", parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(d, d, d * 0.16f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#3f5d63")); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            WoodRing(t, d);
            float s = d * 0.5f, z = -d * 0.2f; var cream = new Color(0.98f, 0.93f, 0.85f); var crease = new Color(0.86f, 0.78f, 0.68f);
            // 拳头（正面看）：圆团掌心 + 四根横着弯起来的手指 + 手腕
            var mc = new MeshCombiner();
            var fistC = new Vector3(0, -s * 0.26f, z);
            mc.Ellipsoid(fistC, new Vector3(s * 0.34f, s * 0.3f, s * 0.2f), Quaternion.identity, cream, Vector3.zero, 14, 10);
            for (int i = 0; i < 4; i++)
                mc.Ellipsoid(fistC + new Vector3(s * 0.05f, s * 0.17f - i * s * 0.115f, -s * 0.13f), new Vector3(s * 0.3f, s * 0.07f, s * 0.08f), Quaternion.identity, i % 2 == 0 ? cream : crease, Vector3.zero, 12, 6);
            mc.Tube(new[] { fistC + new Vector3(0, -s * 0.24f, 0), fistC + new Vector3(0, -s * 0.5f, 0) }, s * 0.2f, s * 0.22f, 10, cream, Vector3.zero);
            Mesh(Node("Hand", t, Vector3.zero), mc.ToMesh("ThumbFist"), FeltLibrary.Get("FeltCream"));
            // 拇指 + 小季节轮（一起歪）
            var pivot = new Vector3(-s * 0.18f, -s * 0.02f, z - s * 0.04f);
            var arrow = Node("Arrow", t, pivot);
            var th = new MeshCombiner();
            th.Tube(new[] { Vector3.zero, new Vector3(0.01f * s, s * 0.2f, 0), new Vector3(0.02f * s, s * 0.36f, 0) }, s * 0.095f, s * 0.08f, 10, cream, Vector3.zero);
            Mesh(Node("Thumb", arrow, Vector3.zero), th.ToMesh("Thumb"), FeltLibrary.Get("FeltCream"));
            SeasonWheel(arrow, new Vector3(0.02f * s, s * 0.6f, -s * 0.02f), s * 0.17f, out _, out var aL, out var aR);
            var amber = Hex("#f2b544"); var dimC = Hex("#9a8f80");
            var mp2 = new MaterialPropertyBlock();
            mp2.SetColor("_Color", dir < 0 ? amber : dimC); aL.SetPropertyBlock(mp2);
            mp2.SetColor("_Color", dir > 0 ? amber : dimC); aR.SetPropertyBlock(mp2);
            // 外圈大弧形箭头：从拇指上方朝 dir 那边弯下去
            var am = new MeshCombiner(); var arc = new List<Vector3>();
            float r = s * 0.78f, a0 = dir > 0 ? 112 : 68, a1 = dir > 0 ? 18 : 162;
            for (int i = 0; i <= 16; i++) { float a = Mathf.Lerp(a0, a1, i / 16f) * Mathf.Deg2Rad; arc.Add(new Vector3(Mathf.Cos(a) * r - s * 0.12f, Mathf.Sin(a) * r * 0.8f - s * 0.18f, z - s * 0.1f)); }
            am.Tube(arc, s * 0.05f, s * 0.05f, 8, amber, Vector3.zero);
            var tip = arc[arc.Count - 1]; var dirv = (arc[arc.Count - 1] - arc[arc.Count - 3]).normalized;
            am.Cone(tip, dirv, s * 0.12f, s * 0.22f, 10, Vector3.zero, amber);
            Mesh(Node("Swing", t, Vector3.zero), am.ToMesh("TurnArrow"), FeltLibrary.Get("FeltCream"));
            return t;
        }

        /// <summary>胖箭头轮廓（指向 +X，宽 1、高约 0.92，原点在箭头中部偏前，便于做鼓包）。</summary>
        public static List<Vector2> ArrowOutline(float w, float h, int dir = 1)
        {
            var o = new List<Vector2> { new Vector2(-0.5f, -0.17f), new Vector2(0.02f, -0.17f), new Vector2(0.02f, -0.46f), new Vector2(0.5f, 0f), new Vector2(0.02f, 0.46f), new Vector2(0.02f, 0.17f), new Vector2(-0.5f, 0.17f) };
            for (int it = 0; it < 3; it++)
            {
                var n = new List<Vector2>();
                for (int i = 0; i < o.Count; i++) { var p0 = o[i]; var p1 = o[(i + 1) % o.Count]; n.Add(Vector2.Lerp(p0, p1, 0.25f)); n.Add(Vector2.Lerp(p0, p1, 0.75f)); }
                o = n;
            }
            var r = new List<Vector2>(); foreach (var q in o) r.Add(new Vector2((q.x - 0.06f) * w * dir, q.y * h));
            if (dir < 0) r.Reverse();
            return r;
        }

        static readonly Dictionary<string, Material> stickerMats = new Dictionary<string, Material>();
        /// <summary>手绘毛毡贴纸图标（Resources/UI/Icon_xxx.png，圆形、透明底）：一块方片贴在面板上，背后垫一圈略大的深色毛毡当投影，
        /// 像一枚缝上去的布贴。没有贴图时返回 null（调用方退回程序图标）。正面朝 -Z。</summary>
        public static Transform Sticker(Transform parent, string icon, Vector3 pos, float d)
        {
            if (!stickerMats.TryGetValue(icon, out var m) || !m)
            {
                var tex = Resources.Load<Texture2D>("UI/Icon_" + icon);
                if (!tex) return null;
                m = FeltLibrary.FromBase("Sticker", "Siji/Sticker"); m.name = "Icon_" + icon; m.SetTexture("_MainTex", tex);
                stickerMats[icon] = m;
            }
            var t = Node("Sticker_" + icon, parent, pos);
            var shadow = Node("Shadow", t, new Vector3(d * 0.02f, -d * 0.03f, 0));
            Mesh(shadow, UIShapes.Pillow(d * 1.02f, d * 1.02f, d * 0.04f, 1), FeltLibrary.Get("UIFelt"));
            var sm = new MaterialPropertyBlock(); sm.SetColor("_Color", new Color(0.36f, 0.24f, 0.16f)); shadow.GetComponent<Renderer>().SetPropertyBlock(sm);
            var q = Node("Face", t, new Vector3(0, 0, -d * 0.05f));
            var mesh = new Mesh { name = "StickerQuad" };
            float h = d * 0.5f;
            mesh.vertices = new[] { new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(-h, h, 0), new Vector3(h, h, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            Mesh(q, mesh, m);
            return t;
        }

        /// <summary>刺猬徽章：奶油色毛毡圆章 + 木圈，里面一只侧脸小刺猬（栗色刺帽一圈小尖刺、奶油脸、黑珠眼、深棕鼻头）。正面朝 -Z。</summary>
        public static Transform HogBadge(Transform parent, Vector3 pos, float d)
        {
            var t = Node("HogBadge", parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(d, d, d * 0.16f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#f3e6cc")); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            WoodRing(t, d);
            float s = d * 0.5f, z = -d * 0.16f;
            var mc = new MeshCombiner();
            var chest = Hex("#8a5532"); var tipC = Hex("#d9a86a"); var face = Hex("#f6ead2"); var ink = Hex("#2a1c14");
            var bc = new Vector3(s * 0.08f, -s * 0.08f, z);
            mc.Ellipsoid(bc, new Vector3(s * 0.5f, s * 0.36f, s * 0.16f), Quaternion.identity, chest, Vector3.zero, 16, 10);   // 刺帽
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.Lerp(18, 170, i / 8f) * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                var b0 = bc + new Vector3(dir.x * s * 0.42f, dir.y * s * 0.3f, -s * 0.02f);
                mc.Cone(b0, dir + Vector3.back * 0.15f, s * 0.085f, s * 0.2f, 7, Vector3.zero, i % 2 == 0 ? chest : tipC);
            }
            var fc = bc + new Vector3(-s * 0.36f, -s * 0.06f, -s * 0.06f);
            mc.Ellipsoid(fc, new Vector3(s * 0.24f, s * 0.2f, s * 0.14f), Quaternion.Euler(0, 0, 12), face, Vector3.zero, 12, 8);      // 脸
            mc.Ellipsoid(fc + new Vector3(-s * 0.24f, -s * 0.06f, -s * 0.04f), Vector3.one * s * 0.055f, Quaternion.identity, ink, Vector3.zero, 8, 6);   // 鼻头
            mc.Ellipsoid(fc + new Vector3(-s * 0.03f, s * 0.05f, -s * 0.12f), Vector3.one * s * 0.04f, Quaternion.identity, ink, Vector3.zero, 8, 6);   // 眼睛
            mc.Ellipsoid(bc + new Vector3(-s * 0.12f, s * 0.2f, -s * 0.1f), new Vector3(s * 0.07f, s * 0.08f, s * 0.04f), Quaternion.identity, face, Vector3.zero, 8, 6);   // 耳朵
            Mesh(Node("Hog", t, Vector3.zero), mc.ToMesh("HogBadge"), FeltLibrary.Get("FeltCream"));
            return t;
        }

        /// <summary>转岛图标：浅色圆章 + 木圈，里面一左一右两支暖黄毛毡箭头（和浮岛两边的转岛箭头同一个样子）。</summary>
        public static Transform ArrowChip(Transform parent, Vector3 pos, float d)
        {
            var t = Node("Chip_Arrow", parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(d, d, d * 0.16f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#cfe3c8")); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            WoodRing(t, d);
            foreach (int dir in new[] { -1, 1 })
            {
                var a = Node(dir > 0 ? "R" : "L", t, new Vector3(dir * d * 0.2f, 0, -d * 0.12f));
                Mesh(a, UIShapes.Puff(ArrowOutline(d * 0.4f, d * 0.36f, dir), d * 0.07f, 0.55f, 6), FeltLibrary.Get("UIFelt"));
                var m2 = new MaterialPropertyBlock(); m2.SetColor("_Color", Hex(SijiSpace.ArrowHex)); a.GetComponent<Renderer>().SetPropertyBlock(m2);
            }
            return t;
        }

        /// <summary>拖动图标：浅色圆章 + 木圈，中间一颗把手小球，四个方向各一支小箭头。</summary>
        public static Transform MoveChip(Transform parent, Vector3 pos, float d)
        {
            var t = Node("Chip_Move", parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(d, d, d * 0.16f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#e8dcc4")); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            WoodRing(t, d);
            var mc = new MeshCombiner(); var brown = Hex("#c9ad86");
            mc.Ellipsoid(new Vector3(0, 0, -d * 0.14f), new Vector3(d * 0.11f, d * 0.11f, d * 0.07f), Quaternion.identity, brown, Vector3.zero, 12, 8);
            Mesh(Node("Knob", t, Vector3.zero), mc.ToMesh("MoveKnob"), FeltLibrary.Get("FeltCream"));
            for (int k = 0; k < 4; k++)
            {
                var a = Node("A" + k, t, Quaternion.Euler(0, 0, k * 90) * new Vector3(d * 0.27f, 0, 0) + new Vector3(0, 0, -d * 0.12f));
                a.localRotation = Quaternion.Euler(0, 0, k * 90);
                Mesh(a, UIShapes.Puff(ArrowOutline(d * 0.2f, d * 0.2f, 1), d * 0.05f, 0.55f, 5), FeltLibrary.Get("UIFelt"));
                var m2 = new MaterialPropertyBlock(); m2.SetColor("_Color", Hex("#8a5a36")); a.GetComponent<Renderer>().SetPropertyBlock(m2);
            }
            return t;
        }

        public static Transform HandChip(Transform parent, Vector3 pos, float d)
        {
            var t = Node("Chip_Hand", parent, pos);
            var pad = Node("Pad", t, Vector3.zero);
            Mesh(pad, UIShapes.Pillow(d, d, d * 0.16f, 1), FeltLibrary.Get("UIFelt"));
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", Hex("#cfe3c8")); pad.GetComponent<Renderer>().SetPropertyBlock(mpb);
            WoodRing(t, d);
            var mc = new MeshCombiner();
            float s = d * 0.5f, z = -d * 0.2f; var cream = new Color(0.98f, 0.93f, 0.85f);
            mc.Ellipsoid(new Vector3(0, -s * 0.22f, z), new Vector3(s * 0.42f, s * 0.38f, s * 0.12f), Quaternion.identity, cream, Vector3.zero, 14, 8);
            float[] ang = { -62, -22, 0, 20, 40 }; float[] len = { 0.3f, 0.48f, 0.54f, 0.5f, 0.4f };
            for (int i = 0; i < 5; i++)
            {
                float a = ang[i] * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                var b0 = new Vector3(0, -s * 0.22f, z) + dir * s * (i == 0 ? 0.3f : 0.32f);
                mc.Tube(new[] { b0, b0 + dir * s * len[i] }, s * 0.085f, s * 0.075f, 8, cream, Vector3.zero);
                mc.Ellipsoid(b0 + dir * s * len[i], Vector3.one * s * 0.075f, Quaternion.identity, cream, Vector3.zero, 8, 6);
            }
            var hand = Node("Hand", t, Vector3.zero);
            Mesh(hand, mc.ToMesh("HandIcon"), FeltLibrary.Get("FeltCream"));
            return t;
        }

        /// <summary>小浆果图标（三颗蓝紫色毛毡果）。</summary>
        public static Transform BerryIcon(Transform parent, Vector3 pos, float d)
        {
            var t = Node("Berry", parent, pos);
            var b = PropKit.Berry(t, d * 1.25f);   // 和浮岛上的浆果同一个模型（含描边）
            b.localPosition = new Vector3(0, -d * 0.62f, -d * 0.35f);
            b.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
    }
}
