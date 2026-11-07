// 玩法反馈（不靠文字）：
//   · 刺猬卡住：头顶冒出思考气泡，图标说明卡在什么上（高坎 / 河 / 缺口 / 花 / 大雁 / 蜜蜂 / 往下跳 / 坑）
//   · 手部操作在当前季节不成立：那里冒一个 ✕，轻轻弹一下就消失
//   贴图在 Resources/UI/Bubble_<类型>（nano banana 生成的毛毡贴花，背景已抠掉）；缺图时不显示。
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiFeedback : MonoBehaviour
    {
        public SijiPlay play;
        public float bubbleSize = 0.055f, nopeSize = 0.045f;

        static readonly Dictionary<GateType, string> Icon = new Dictionary<GateType, string>
        {
            { GateType.Apples, "ledge" }, { GateType.Vine, "ledge" }, { GateType.Icefall, "ledge" }, { GateType.Mush, "ledge" },
            { GateType.River, "river" }, { GateType.Dam, "river" }, { GateType.Pond, "river" },
            { GateType.Bridge, "gap" }, { GateType.Tree, "gap" }, { GateType.Geese, "geese" }, { GateType.Dande, "drop" },
            { GateType.Flower, "flower" }, { GateType.Bees, "bees" }, { GateType.Drop, "drop" }, { GateType.Pit, "pit" },
            { GateType.Turtle, "river" }, { GateType.Lily, "river" }, { GateType.Swing, "gap" }, { GateType.Mole, "tunnel" },   // 鼹鼠：土堆 + 地道（不是往上爬、也不是填坑）
        };

        Transform bubble, nope; Renderer bubbleR, nopeR;
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        float bubbleK, nopeT, t;
        string shown;

        void Start()
        {
            if (!play) play = FindAnyObjectByType<SijiPlay>();
            bubble = Quad("HogBubble", out bubbleR);
            nope = Quad("Nope", out nopeR);
            nopeR.sharedMaterial = Mat("nope");
            if (play) play.OnAct += (v, r, p) => { if (r == "nope") { nope.position = p + Vector3.up * 0.02f; nopeT = 0.9f; } };
        }

        Transform pointer, arrow; float pointerK, callT = 1.2f;
        void UpdatePointer(float dt, HedgehogView hog)
        {
            var cam = play && play.head ? play.head : null;
            bool active = cam && hog && play.level.gameObject.activeInHierarchy && !(SijiUI.Instance && SijiUI.Instance.Modal);
            Vector3 dir = Vector3.zero; float ang = 0;
            if (active) { dir = hog.transform.position - cam.position; ang = Vector3.Angle(cam.forward, dir); }
            pointerK = Mathf.MoveTowards(pointerK, active && ang > 38 ? 1 : 0, dt * 4);
            if (!pointer)
            {
                // 木圈毛毡徽章（里面一只小刺猬）+ 外圈一支鼓起来的暖黄毛毡箭头，绕着徽章转到刺猬那一侧
                pointer = new GameObject("HogPointer").transform; pointer.SetParent(transform, false);
                if (!UIKit.Sticker(pointer, "hog", Vector3.zero, 0.042f)) UIKit.HogBadge(pointer, Vector3.zero, 0.036f);   // 手绘毛毡刺猬贴纸
                arrow = new GameObject("ArrowPivot").transform; arrow.SetParent(pointer, false);
                var ah = new GameObject("Arrow").transform; ah.SetParent(arrow, false); ah.localPosition = new Vector3(0, 0.032f, -0.004f); ah.localRotation = Quaternion.Euler(0, 0, 90);
                ah.gameObject.AddComponent<MeshFilter>().sharedMesh = UIShapes.Puff(UIKit.ArrowOutline(0.024f, 0.022f, 1), 0.004f, 0.55f, 6);
                var ar = ah.gameObject.AddComponent<MeshRenderer>(); ar.sharedMaterial = FeltLibrary.Get("UIFelt");
                var am = new MaterialPropertyBlock(); am.SetColor("_Color", UIKit.Hex("#f0b848")); ar.SetPropertyBlock(am);
                UIKit.CamLight(pointer);
                SijiUI.SetLayer(pointer);
            }
            pointer.gameObject.SetActive(pointerK > 0.01f);
            // 刺猬在视野外：每隔几秒从它那个方向传来一声小叫（空间音效，听声就能找到它）
            if (pointerK > 0.5f && hog) { callT -= dt; if (callT <= 0) { callT = 3.5f; SijiAudio.I?.Play("squeak", hog.transform.position, 0.75f); } } else callT = 1.2f;
            if (pointerK <= 0.01f || !cam) return;
            // 在视野里离中心约 24° 的一圈上，朝刺猬那个方向；箭头在盘面里指向刺猬
            var local = cam.InverseTransformDirection(dir); var d2 = new Vector2(local.x, local.y);
            if (local.z < 0 && d2.sqrMagnitude < 1e-4f) d2 = Vector2.right;
            d2 = d2.sqrMagnitude > 1e-6f ? d2.normalized : Vector2.right;
            float r = Mathf.Tan(24 * Mathf.Deg2Rad) * 0.6f;
            var p = cam.position + cam.forward * 0.6f + (cam.right * d2.x + cam.up * d2.y) * r;
            pointer.SetPositionAndRotation(p, Quaternion.LookRotation(p - cam.position, cam.up));
            pointer.localScale = Vector3.one * (0.6f + 0.4f * pointerK);
            if (arrow.childCount > 0) arrow.GetChild(0).localPosition = new Vector3(0, 0.032f + 0.003f * Mathf.Sin(t * 5), -0.004f);   // 箭头往刺猬那边一下一下探
            arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-d2.x, d2.y) * Mathf.Rad2Deg);
        }

        Transform Quad(string name, out Renderer r)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(transform, false);
            r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        Material Mat(string type)
        {
            if (mats.TryGetValue(type, out var m)) return m;
            var tex = Resources.Load<Texture2D>("UI/Bubble_" + type);
            m = FeltLibrary.FromBase("Sticker", "Siji/Sticker"); m.name = "Bubble_" + type;
            if (tex) m.SetTexture("_MainTex", tex); else m.SetColor("_Color", new Color(1, 1, 1, 0));
            mats[type] = m;
            return m;
        }

        void Face(Transform q, Vector3 pos, float size)
        {
            q.position = pos;
            var cam = play && play.head ? play.head : Camera.main ? Camera.main.transform : null;
            if (cam) q.rotation = Quaternion.LookRotation(q.position - cam.position, Vector3.up);
            q.localScale = Vector3.one * size;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime; t += dt;
            var sim = play ? play.Sim : null;
            var hog = play && play.level ? play.level.Hog : null;
            // 卡住气泡
            var b = sim?.Block();
            bool show = b.HasValue && hog && sim.Hog.Curl < 0.05 && play.level.gameObject.activeInHierarchy && !(SijiUI.Instance && SijiUI.Instance.Modal);   // 封面 / 选关 / 暂停时不冒气泡
            if (show)
            {
                string type = b.Value.Riding ? "flower" : Icon.TryGetValue(b.Value.Type, out var s) ? s : "ledge";
                if (type != shown) { bubbleR.sharedMaterial = Mat(type); shown = type; }
            }
            if (show && bubbleK <= 0.001f && hog) { SijiAudio.I?.Play("think", hog.transform.position); SijiAudio.I?.Play("squeak", hog.transform.position, 0.7f, 0.9f, 0.08f); }
            bubbleK = Mathf.MoveTowards(bubbleK, show ? 1 : 0, dt * 6);
            bubble.gameObject.SetActive(bubbleK > 0.02f);
            if (bubbleK > 0.02f && hog)
            {
                float pop = bubbleK < 1 ? Mathf.Sin(bubbleK * Mathf.PI * 0.5f) * (1 + 0.15f * Mathf.Sin(bubbleK * Mathf.PI)) : 1;
                float ls = play.level.transform.lossyScale.x, bs = Mathf.Lerp(1, ls, 0.55f);   // 小岛模式：气泡跟着缩小，但留大一点保证看得清
                Face(bubble, hog.transform.position + Vector3.up * (0.1f + 0.004f * Mathf.Sin(t * 2.5f)) * ls, bubbleSize * bs * pop * (1 + 0.03f * Mathf.Sin(t * 4)));
            }
            // 刺猬跑出视野：视野边缘一个毛毡小圆片 + 箭头指着它（玩家转头或转浮岛就能找回来）
            UpdatePointer(dt, hog);
            // ✕
            if (nopeT > 0)
            {
                nopeT -= dt;
                float k = nopeT / 0.9f;
                nope.gameObject.SetActive(true);
                Face(nope, nope.position, nopeSize * (k > 0.8f ? Mathf.Lerp(1.25f, 1, (1 - k) / 0.2f) : 1));
                nopeR.sharedMaterial.SetColor("_Color", new Color(1, 1, 1, Mathf.Min(1, k * 2.5f)));
            }
            else if (nope.gameObject.activeSelf) nope.gameObject.SetActive(false);
        }
    }
}
