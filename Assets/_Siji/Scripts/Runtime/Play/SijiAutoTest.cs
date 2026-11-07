// 开发用自动测试：在播放模式里模拟一只手去捏转盘、摇树、推木头……让刺猬真的走完关卡，验证手势 → 机关 → 过关整条链路。
//   结果写到 /tmp/siji_autotest.txt。由编辑器脚本挂到场景里启动，平时不在场景中。
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class SijiAutoTest : MonoBehaviour
    {
        public SijiPlay play;
        public List<string> plan = new List<string>();   // 例："level 0", "dial Winter", "wait passed 0", "act shake 1", "wait won"
        public string outFile = "/tmp/siji_autotest.txt";
        public float timeScale = 4;
        readonly List<string> log = new List<string>();
        bool tapMode, gazeTap;   // "tap on"：所有交互点都用“点一下”（捏住马上松开，手不动）——编辑器里鼠标点击就是这样
        HandState Hand => play.input.Right;
        /// <summary>隔空操作时手放的位置：身前偏下，手的指向朝地面（不指着任何东西），目标只由视线决定。</summary>
        Vector3 Idle => play.head.position + Vector3.down * 0.55f + play.head.forward * 0.12f;

        IEnumerator Start()
        {
            yield return null;
            play.input.scripted = true;
            Time.timeScale = timeScale;
            var passed = new HashSet<int>();
            play.level.OnSimEvent += e => { if (e.Type == "passed") passed.Add(e.Gi); log.Add($"  事件 {e.Type} #{e.Gi} {e.Season} {e.Why}"); };
            play.OnAct += (v, r, p) => log.Add($"  动作 {v.G.Type}#{v.G.Gi} → {r}");
            foreach (var step in plan)
            {
                var a = step.Split(' ');
                File.WriteAllLines(outFile + ".part", log);   // 边跑边存，中途被打断也有记录
                log.Add($"> {step}");
                switch (a[0])
                {
                    case "tap": tapMode = a.Length > 1 && a[1] == "on"; break;
                    case "gaze": gazeTap = a.Length > 1 && a[1] == "on"; break;   // 隔空看着点：手停在面前、视线对准交互点捏一下
                    case "level": play.LoadLevel(int.Parse(a[1])); passed.Clear(); yield return null; break;
                    case "solve":
                        {
                            // 用求解器的最优解回放：每一步按“刺猬停下时 / 刚走过某个谜题点时”出手，季节用捏转盘，机关用对应手势
                            int li = int.Parse(a[1]);
                            play.LoadLevel(li); passed.Clear(); yield return null;
                            var res = Solver.Solve(Levels.All[li]);
                            if (res == null) { log.Add("  求解失败"); break; }
                            log.Add($"  关卡 {Levels.All[li].Id} {Levels.All[li].Name}：最优 {res.Turns} 次换季，步骤 {string.Join(" ", res.Plan)}");
                            foreach (var stp in res.Plan)
                            {
                                float t = 0;
                                if (stp.After >= 0) while (!passed.Contains(stp.After) && t < 40) { t += Time.deltaTime; yield return null; }
                                else { float still = 0; while (still < 0.4f && t < 40 && !play.Sim.Won) { t += Time.deltaTime; still = Solver.Stable(play.Sim) ? still + Time.deltaTime : 0; yield return null; } }
                                if (stp.Wait) continue;
                                if (stp.Season.HasValue) { yield return Twist(stp.Season.Value); log.Add($"  拧手腕 → {play.Sim.Season}"); }
                                if (stp.ActKind != null)
                                {
                                    { float tc = 0; while (tc < 0.65f) { tc += Time.unscaledDeltaTime; yield return null; } }   // 同一机关 0.6 秒内只认一次（防误触），连着两下要隔开
                                    var v = play.level.Gates.Find(x => x.G.Gi == stp.ActGi);
                                    if (stp.ActKind == "jar")
                                    {
                                        play.holdingJar = true;
                                        play.input.SetGaze(new Ray(play.head.position, (v.Center() - play.head.position).normalized)); yield return null;
                                        yield return Pinch(Idle, Vector3.zero, 2);
                                    }
                                    else yield return DoHand(stp.ActKind, v);
                                }
                            }
                            float tw = 0; while (!play.Sim.Won && tw < 60) { tw += Time.deltaTime; yield return null; }
                            var st0 = play.Sim.GetStars();
                            log.Add(play.Sim.Won ? $"  ✔ 到家：换季 {play.Sim.Turns} 次（最优 {res.Turns}）星级 {st0.Count}" : $"  ✘ 没到家：刺猬 {play.Sim.Hog.Mode} 卡在 {play.Sim.Block()}");
                            break;
                        }
                    case "dial":
                        {
                            var se = (Season)System.Enum.Parse(typeof(Season), a[1]);
                            yield return Pinch(DialPoint(se, true), Vector3.zero, 3);
                            log.Add($"  季节 = {play.Sim.Season} 换季次数 {play.Sim.Turns}");
                            break;
                        }
                    case "toy":
                        {
                            // 封面玩具："toy Star 0.05 -0.03" = 看着它捏住、手往右 / 上移这么多再松开；"toy hog" = 捏一下封面上的小刺猬
                            var cv = SijiUI.Instance.transform.Find("Cover");
                            var t = a[1] == "hog" ? cv.Find("CoverHog") : cv.Find("Toy_" + a[1]);
                            if (!t) { log.Add("  找不到玩具 " + a[1]); break; }
                            var c = a[1] == "hog" ? t.position + Vector3.up * 0.04f : t.position;
                            play.input.SetGaze(new Ray(play.head.position, (c - play.head.position).normalized));
                            var at = play.head.position + play.head.forward * 0.35f + Vector3.down * 0.15f;
                            Feed(at, false); yield return null; yield return null;
                            float dx = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0, dy = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0;
                            var before = t.localPosition;
                            yield return Pinch(at, play.head.right * dx + play.head.up * dy, 12);
                            log.Add($"  玩具 {a[1]}：{before:F3} → {t.localPosition:F3}");
                            break;
                        }
                    case "thumbret":
                        {
                            // 误触测试：竖拇指往右转一下（换一季），拇指不放下就往回转、再转过头到左边 70°、再转回右边——应该只换了一季
                            var before = play.Sim.Season; int turns0 = play.Sim.Turns;
                            var at = play.head.position + play.head.forward * 0.42f + Vector3.down * 0.12f;
                            play.input.SetGaze(new Ray(play.head.position, Vector3.up));
                            var fwdA = play.head.forward;
                            System.Action<float> thumb = tl => { Feed(at, false); var dd = Quaternion.AngleAxis(-tl, fwdA) * Vector3.up; Hand.FeedThumb(true, true, dd, at + dd * 0.05f); Hand.fwd = fwdA; };
                            float t = 0; while (t < 0.3f || Hand.speed > 0.3f) { t += Time.unscaledDeltaTime; thumb(0); yield return null; }
                            float[] keys = { 70, 70, 0, -70, -70, 0, 70, 0 };
                            for (int ki = 1; ki < keys.Length; ki++)
                            {
                                int f = 0; t = 0; while (t < 0.22f || f < 3) { t += Time.unscaledDeltaTime; f++; thumb(Mathf.Lerp(keys[ki - 1], keys[ki], Mathf.Min(1, t / 0.22f))); yield return null; }
                            }
                            t = 0; while (t < 0.6f) { t += Time.unscaledDeltaTime; thumb(0); yield return null; }
                            Hand.FeedThumb(false, false, Vector3.zero, Vector3.zero); Feed(Idle, false); yield return null;
                            log.Add($"  竖拇指右转后不放下来回转：{before} → {play.Sim.Season}，换季 {play.Sim.Turns - turns0} 次（应为 1 次、下一季）");
                            break;
                        }
                    case "twistret":
                        {
                            // 顺时针拧一下再把手腕快速转回原位（复位不能算成逆时针）：应该只走一季
                            var before = play.Sim.Season;
                            var at = play.head.position + play.head.forward * 0.45f + Vector3.down * 0.12f;
                            play.input.SetGaze(new Ray(play.head.position, Vector3.up));
                            float t = 0; while (t < 1.1f) { t += Time.unscaledDeltaTime; Feed(at, false); yield return null; }
                            float r0 = Hand.roll; t = 0;
                            while (t < 0.25f) { t += Time.unscaledDeltaTime; Hand.roll = r0 + 80f * Mathf.Min(1, t / 0.25f); Feed(at, false); yield return null; }
                            t = 0; while (t < 0.15f) { t += Time.unscaledDeltaTime; Feed(at, false); yield return null; }
                            t = 0; while (t < 0.3f) { t += Time.unscaledDeltaTime; Hand.roll = r0 + 80f * (1 - Mathf.Min(1, t / 0.3f)); Feed(at, false); yield return null; }
                            t = 0; while (t < SijiPlay.TwistCommit + SijiPlay.TwistSpan + 0.6f) { t += Time.unscaledDeltaTime; Feed(at, false); yield return null; }
                            log.Add($"  拧一下再复位：{before} → {play.Sim.Season}（应为下一季）");
                            break;
                        }
                    case "flip":
                        {
                            // 翻手：张开手、手心朝下停一下，再翻到手心朝上（0.25 秒），重复 n 次；等预选提交
                            int n = a.Length > 1 ? int.Parse(a[1]) : 1; var before = play.Sim.Season;
                            var at = play.head.position + play.head.forward * 0.4f + Vector3.down * 0.12f;
                            play.input.SetGaze(new Ray(play.head.position, Vector3.up));
                            for (int k = 0; k < n; k++)
                            {
                                float t = 0; while (t < 0.35f) { t += Time.unscaledDeltaTime; Hand.palmNormal = Vector3.down; Feed(at, false, true); yield return null; }
                                t = 0; while (t < 0.25f) { t += Time.unscaledDeltaTime; float u = t / 0.25f; Hand.palmNormal = Vector3.Slerp(Vector3.down, Vector3.up, u); if (Hand.palmNormal.sqrMagnitude < 0.5f) Hand.palmNormal = new Vector3(0.01f, Mathf.Lerp(-1, 1, u), 0).normalized; Feed(at, false, true); yield return null; }
                                t = 0; while (t < 0.2f) { t += Time.unscaledDeltaTime; Hand.palmNormal = Vector3.up; Feed(at, false, true); yield return null; }
                            }
                            { float t = 0; while (t < 1.6f) { t += Time.unscaledDeltaTime; Hand.palmNormal = Vector3.down; Feed(at, false, false); yield return null; } }
                            log.Add($"  翻手 {n} 下：{before} → {play.Sim.Season}");
                            break;
                        }
                    case "knob":
                        {
                            // 转岛按钮：看着「转岛」捏住，手往左拖 0.1 米
                            UIButton kb = null; foreach (var b in play.dial.GetComponentsInChildren<UIButton>()) if (b.id == "spin") kb = b;
                            if (!kb) { log.Add("  找不到转岛按钮"); break; }
                            float before = play.level.transform.eulerAngles.y;
                            play.input.SetGaze(new Ray(play.head.position, (kb.transform.position - play.head.position).normalized));
                            var at = Idle;
                            float t2 = 0; while (t2 < 0.3f) { t2 += Time.unscaledDeltaTime; Feed(at, false); yield return null; }
                            yield return Pinch(at, -play.head.right * 0.1f, 12);
                            log.Add($"  转岛按钮往左拖：浮岛转了 {Mathf.DeltaAngle(before, play.level.transform.eulerAngles.y):F1}°");
                            play.input.SetGaze(new Ray(play.head.position, Vector3.up));
                            break;
                        }
                    case "twist":
                        {
                            var se = (Season)System.Enum.Parse(typeof(Season), a[1]);
                            yield return Twist(se);
                            log.Add($"  拧手腕：季节 = {play.Sim.Season} 换季次数 {play.Sim.Turns}");
                            break;
                        }
                    case "dialdrag":
                        {
                            // 从当前季节捏住拖到目标季节（测试拖动）
                            var se = (Season)System.Enum.Parse(typeof(Season), a[1]);
                            var from = DialPoint(play.Sim.Season, false); var to = DialPoint(se, false);
                            yield return Pinch(from, to - from, 12);
                            log.Add($"  季节 = {play.Sim.Season} 换季次数 {play.Sim.Turns}");
                            break;
                        }
                    case "act":
                        {
                            string kind = a[1]; int gi = int.Parse(a[2]);
                            var v = play.level.Gates.Find(x => x.G.Gi == gi);
                            var hs = new List<GateView.Handle>(v.Handles());
                            if (hs.Count == 0) { log.Add("  没有抓取点"); break; }
                            var h = hs[0];
                            if (kind == "shake") yield return Shake(h.pos);
                            else if (kind == "fan" || kind == "wave") yield return Wave(h.pos, kind == "fan" ? 3.5f : 0.6f);
                            else
                            {
                                var dir = kind == "pull" ? Vector3.up * 0.04f : kind == "press" ? Vector3.down * 0.03f : (h.pos - play.head.position).normalized * 0.045f;
                                yield return Pinch(h.pos, dir, 8);
                            }
                            break;
                        }
                    case "jar":
                        {
                            int gi = int.Parse(a[1]);
                            var v = play.level.Gates.Find(x => x.G.Gi == gi);
                            play.holdingJar = true;
                            play.input.SetGaze(new Ray(play.head.position, (v.Center() - play.head.position).normalized));
                            yield return null;
                            yield return Pinch(Idle, Vector3.zero, 2);
                            log.Add($"  罩子 = {(play.Sim.Jar.HasValue ? play.Sim.Jar.Value.Gi + " " + play.Sim.Jar.Value.Season : "无")}");
                            break;
                        }
                    case "spin":
                        {
                            var p = play.level.transform.TransformPoint(play.level.Path.Pos(1.0)); float before = play.level.transform.eulerAngles.y;
                            var side = Vector3.Cross(Vector3.up, p - play.level.transform.position).normalized;
                            yield return Pinch(p, side * 0.15f, 10);
                            log.Add($"  浮岛转了 {Mathf.DeltaAngle(before, play.level.transform.eulerAngles.y):F1}°");
                            break;
                        }
                    case "wait":
                        {
                            float t = 0, limit = 40;
                            System.Func<bool> cond = a[1] == "won" ? () => play.Sim.Won
                                : a[1] == "passed" ? (System.Func<bool>)(() => passed.Contains(int.Parse(a[2])))
                                : a[1] == "block" ? () => play.Sim.Block().HasValue
                                : () => false;
                            while (!cond() && t < limit) { t += Time.deltaTime; yield return null; }
                            log.Add(cond() ? $"  OK（{t:F1}s）" : $"  超时！刺猬 {play.Sim.Hog.Mode} s={play.Sim.Hog.S:F2} 卡在 {play.Sim.Block()}");
                            break;
                        }
                }
            }
            var st = play.Sim.GetStars();
            log.Add($"结果：到家={st.Home} 换季 {play.Sim.Turns} 次 星级 {st.Count} 浆果 {st.Berries}/{st.BerriesTotal}");
            File.WriteAllLines(outFile, log);
            Time.timeScale = 1;
            play.input.scripted = false;
        }

        IEnumerator DoHand(string kind, GateView v)
        {
            var hs = new List<GateView.Handle>(v.Handles());
            if (hs.Count == 0) { log.Add($"  {v.G.Type}#{v.G.Gi} 没有抓取点"); yield break; }
            var h = hs[0];
            if (gazeTap)
            {
                play.input.SetGaze(new Ray(play.head.position, (h.pos - play.head.position).normalized));
                var far = Idle;   // 手离交互点很远、指向地面
                { float tw = 0; while (tw < 0.18f) { tw += Time.unscaledDeltaTime; Feed(far, false); yield return null; } }   // 看住一小会儿（目标要稳定才算选中）
                var dir = kind == "pull" ? Vector3.up * 0.04f : kind == "press" ? Vector3.down * 0.03f : kind == "shake" || kind == "fan" || kind == "wave" || kind == "tap" ? Vector3.zero : (h.pos - play.head.position).normalized * 0.045f;
                yield return Pinch(far, dir, dir == Vector3.zero ? 3 : 8);
                play.input.SetGaze(new Ray(play.head.position, Vector3.up));
                yield break;
            }
            if (tapMode || kind == "tap") { yield return Pinch(h.pos, Vector3.zero, 3); yield break; }
            if (kind == "shake") yield return Shake(h.pos);
            else if (kind == "fan" || kind == "wave") yield return Wave(h.pos, kind == "fan" ? 3.5f : 0.6f);
            else
            {
                var dir = kind == "pull" ? Vector3.up * 0.04f : kind == "press" ? Vector3.down * 0.03f : (h.pos - play.head.position).normalized * 0.045f;
                yield return Pinch(h.pos, dir, 8);
            }
        }

        Vector3 DialPoint(Season se, bool center)
        {
            float deg = SeasonDial.QuadDeg[(int)se] * Mathf.Deg2Rad, r = SeasonDial.R * 0.6f;
            return play.dial.transform.TransformPoint(new Vector3(Mathf.Cos(deg) * r, Mathf.Sin(deg) * r, -0.01f));
        }

        void Feed(Vector3 p, bool pinch, bool open = false) { Hand.Feed(true, p, p, p, pinch ? 0 : 1, open, Time.deltaTime); }

        IEnumerator Pinch(Vector3 at, Vector3 move, int frames)
        {
            Feed(at, false); yield return null;
            for (int i = 0; i <= frames; i++) { Feed(at + move * (i / (float)Mathf.Max(1, frames)), true); yield return null; }
            Feed(at + move, false); yield return null;
            Feed(at + move + Vector3.down * 0.3f, false); yield return null;
        }

        /// <summary>换季：伸手做握手姿势，顺时针（手心转到朝下）= 下一季、逆时针（手心转到朝上）= 上一季，走最近的方向；每下之间回到握手姿势；最后等预选提交。</summary>
        IEnumerator Twist(Season target)
        {
            if (play.Sim.Season == target) yield break;
            int d = ((int)target - (int)play.Sim.Season + 4) % 4, steps = d == 3 ? -1 : d;
            var at = play.head.position + play.head.forward * 0.42f + Vector3.down * 0.12f;
            play.input.SetGaze(new Ray(play.head.position, Vector3.up));
            var fwdA = play.head.forward;
            // 竖着大拇指转手腕：停稳 → 绕前臂顺时针（下一季）/ 逆时针（上一季）转 70° → 转回来
            System.Func<float, Vector3> dirAt = tl => Quaternion.AngleAxis(-tl, fwdA) * Vector3.up;
            System.Action<float> thumb = tl => { Feed(at, false); var dd = dirAt(tl); Hand.FeedThumb(true, true, dd, at + dd * 0.05f); Hand.fwd = fwdA; };
            // 一次竖拇指只换一季：每一季都是 竖拇指停稳 → 转 70° → 放下拇指（不放下就换不了下一季）
            for (int k = 0, tries = 0; k < Mathf.Abs(steps); k++)
            {
                var seBefore = play.Sim.Season;
                float end = steps > 0 ? 70 : -70;
                float t = 0;
                while (t < 0.25f || Hand.speed > 0.3f) { t += Time.unscaledDeltaTime; thumb(0); yield return null; }
                // 每段既要够时长、也要够帧数（编辑器卡顿时一帧可能就过去 0.2 秒）
                // 转动按真实时间插值（0.2 秒转到位，和真手一样快）；编辑器卡顿时少几帧也没关系——不能按帧数拖慢，否则会被“0.7 秒内要转过去”的防漂移规则当成慢漂
                int f = 0; t = 0; while (t < 0.2f || f < 3) { t += Time.unscaledDeltaTime; f++; thumb(Mathf.Lerp(0, end, Mathf.Min(1, t / 0.2f))); yield return null; }
                f = 0; t = 0; while (t < 0.15f || f < 6) { t += Time.unscaledDeltaTime; f++; thumb(end); yield return null; }
                // 放下拇指（张开手 / 不竖拇指）几帧
                f = 0; t = 0; while (t < 0.15f || f < 6) { t += Time.unscaledDeltaTime; f++; Feed(at, false); Hand.FeedThumb(false, false, Vector3.zero, Vector3.zero); yield return null; }
                // 没换成（编辑器刚加载完关卡时一帧可能卡 1 秒）：记一笔再试，最多 2 次——日志里能看到发生了几次
                if (play.Sim.Season == seBefore && tries < 2) { tries++; k--; log.Add($"  （第 {tries} 次没换成，重试；dt={Time.unscaledDeltaTime:F2}）"); }
            }
            Hand.FeedThumb(false, false, Vector3.zero, Vector3.zero);
            Feed(Idle, false); yield return null;
        }

        IEnumerator Shake(Vector3 at)
        {
            Feed(at, false); yield return null;
            for (int i = 0; i < 24; i++) { Feed(at + Vector3.right * 0.03f * Mathf.Sin(i * 1.3f), true); yield return null; }
            Feed(at, false); yield return null;
        }

        IEnumerator Wave(Vector3 at, float seconds)
        {
            float t = 0;
            while (t < seconds) { t += Time.deltaTime; var p = at + Vector3.right * 0.08f * Mathf.Sin(t * 14) + Vector3.forward * 0.02f; Feed(p, false, true); yield return null; }
            Feed(at + Vector3.down * 0.4f, false); yield return null;
        }
    }
}
