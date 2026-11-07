// 拇指尖上的小季节轮：竖起大拇指时浮在拇指尖上方——四色季节盘（和面板转盘一样的排布：左上春、右上夏、右下秋、左下冬），
// 指针指着当前（预选）季节、跟着手腕转的角度实时转；盘顶左右各一道弧形箭头，往哪边歪哪边亮。
// 换季那一下指针落到新季节、轮子弹一下。只是提示，不参与判定（判定在 SijiPlay.TurnFrame）。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public class SijiThumbWheel : MonoBehaviour
    {
        public SijiPlay play;
        public const float R = 0.019f;
        class W
        {
            public Transform root, needle; public Renderer arrowL, arrowR;
            public float vis, needleDeg, kick, lit; public bool shown, has; public int litDir;
        }
        readonly Dictionary<string, W> ws = new Dictionary<string, W>();
        MaterialPropertyBlock mpb;
        static readonly Color Amber = new Color(0.98f, 0.72f, 0.24f), Dim = new Color(0.62f, 0.58f, 0.52f);

        W Get(string side)
        {
            if (ws.TryGetValue(side, out var w) && w.root) return w;
            w = new W();
            w.root = UIKit.SeasonWheel(transform, Vector3.zero, R, out w.needle, out w.arrowL, out w.arrowR).transform;
            w.root.name = "ThumbWheel_" + side;
            UIKit.CamLight(w.root); SijiUI.SetLayer(w.root);
            w.root.gameObject.SetActive(false);
            ws[side] = w; return w;
        }

        /// <summary>每帧（竖着大拇指时）调用：tip 拇指尖、dir 拇指方向、tilt 手腕从起点转过的角度（顺时针为正）、armed 已待命、baseSe 当前（预选）季节。</summary>
        public void Show(string side, Vector3 tip, Vector3 dir, float tilt, bool armed, int baseSe)
        {
            var w = Get(side); w.shown = true;
            var head = play && play.head ? play.head : Camera.main ? Camera.main.transform : null;
            var pos = tip + dir * 0.012f + Vector3.up * (R + 0.006f);
            if (head) pos += (head.position - pos).normalized * 0.01f;   // 往眼前挪一点，别被手指挡住
            if (!w.has) { w.root.position = pos; w.needleDeg = SeasonDial.QuadDeg[baseSe]; w.has = true; }
            else w.root.position = Vector3.Lerp(w.root.position, pos, 1 - Mathf.Exp(-Time.unscaledDeltaTime / 0.03f));
            if (head) w.root.rotation = Quaternion.LookRotation(w.root.position - head.position, Vector3.up);
            // 指针：待命时跟着拇指转（歪到触发角正好指到下一季中间），没待命 / 刚换完时落在当前季节
            float k = armed ? Mathf.Clamp(tilt, -SijiPlay.TurnFire, SijiPlay.TurnFire) / SijiPlay.TurnFire : 0;
            float target = SeasonDial.QuadDeg[baseSe] - k * 90f;
            w.needleDeg = Mathf.LerpAngle(w.needleDeg, target, 1 - Mathf.Exp(-Time.unscaledDeltaTime / 0.05f));
            w.needle.localRotation = Quaternion.Euler(0, 0, w.needleDeg);
            w.litDir = armed && Mathf.Abs(tilt) > 8 ? (tilt > 0 ? 1 : -1) : 0;
        }

        public void Hide(string side) { if (ws.TryGetValue(side, out var w)) w.shown = false; }

        public void Fired(string side, int dir, int newSe) { if (ws.TryGetValue(side, out var w)) { w.kick = 1; w.litDir = dir; } }

        void LateUpdate()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            float dt = Time.unscaledDeltaTime;
            foreach (var w in ws.Values)
            {
                if (!w.root) continue;
                w.vis = Mathf.MoveTowards(w.vis, w.shown ? 1 : 0, dt * (w.shown ? 7 : 5));
                bool on = w.vis > 0.01f;
                if (w.root.gameObject.activeSelf != on) w.root.gameObject.SetActive(on);
                if (!on) { w.has = false; w.shown = false; continue; }
                w.kick = Mathf.MoveTowards(w.kick, 0, dt * 4);
                float s = Mathf.SmoothStep(0, 1, w.vis) * (1 + 0.25f * Mathf.Sin(w.kick * Mathf.PI));
                w.root.localScale = Vector3.one * s;
                SetCol(w.arrowL, w.litDir < 0 ? Amber : Dim);
                SetCol(w.arrowR, w.litDir > 0 ? Amber : Dim);
                w.shown = false;   // 下一帧没有再 Show 就开始淡出
            }
        }

        void SetCol(Renderer r, Color c) { if (!r) return; r.GetPropertyBlock(mpb); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); }
    }
}
