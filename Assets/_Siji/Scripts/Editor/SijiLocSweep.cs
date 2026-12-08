// 英文版巡检（12-08 PICO 评审：部分文字没翻译成英文）：播放模式下切到英文，逐个打开封面 / 选关 / 玩法 / 设置 / 暂停 / 20 关 HUD 和提示 /
// 拒绝提示 / 片尾字幕 / 谢幕卡，收集画面上仍带汉字的文字（除了特意保留的双语：英文封面飘带“刺猬的四季”、语言按钮“中文”）和运行时查不到英文的词（Loc.Missing）。
using System.Collections.Generic;
using System.Reflection;
using Siji.Logic;
using UnityEngine;

namespace Siji.EditorTools
{
    public static class SijiLocSweep
    {
        static readonly HashSet<string> Allowed = new HashSet<string> { "刺猬的四季", "中文" };
        public static string Run()
        {
            var u = Object.FindAnyObjectByType<SijiUI>(); if (!u) return "没有 SijiUI（要在播放模式里跑）";
            var T = typeof(SijiUI); const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            var keep = Loc.Current;
            SijiSettings.SetLang(Lang.En); Loc.Missing.Clear();
            var found = new Dictionary<string, string>();
            void Scan(string tag)
            {
                foreach (var t in Object.FindObjectsByType<TMPro.TMP_Text>())
                {
                    if (!t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text) || Allowed.Contains(t.text)) continue;
                    bool han = false; foreach (var ch in t.text) if (ch >= 0x4e00 && ch <= 0x9fff) { han = true; break; }
                    if (!han) continue;
                    string path = t.name; var x = t.transform.parent; for (int k = 0; k < 4 && x; k++) { path = x.name + "/" + path; x = x.parent; }
                    var key = t.text.Replace("\n", "⏎"); if (!found.ContainsKey(key)) found[key] = tag + " @ " + path;
                }
            }
            void Call(string m, params object[] a) => T.GetMethod(m, BF).Invoke(u, a);
            u.OpenCover(); Scan("封面");
            u.OpenMenu(); Scan("选关");
            u.OpenHowTo("cover"); Scan("玩法");
            u.OpenSettings("cover"); Scan("设置"); Call("CloseSettings");
            for (int i = 0; i < Levels.All.Length; i++) { u.StartLevel(i); Scan("关卡 " + Levels.All[i].Id); u.Hint(); Scan("提示 " + Levels.All[i].Id); }
            u.OpenPause(); Scan("暂停"); Call("ClosePause");
            var nope = T.GetMethod("NopeText", BF);
            foreach (var why in new[] { "frozen", "riverIce", "flood", "notSpring", "budClosed", "noMush", "noSnow", "asleep", "noVine", "x" }) { u.Toast(Loc.T((string)nope.Invoke(null, new object[] { why })), null); Scan("拒绝提示 " + why); }
            for (int i = 0; i < 5; i++) { Call("Caption", i); Scan("片尾字幕 " + i); }
            Call("Caption", -1);
            Call("BuildEnding"); Scan("谢幕卡");
            var sb = new System.Text.StringBuilder();
            sb.Append("残留汉字 ").Append(found.Count).Append(" 条");
            foreach (var kv in found) sb.Append("\n  [").Append(kv.Value).Append("] ").Append(kv.Key);
            sb.Append("\n缺词 ").Append(Loc.Missing.Count).Append(" 条");
            foreach (var m in Loc.Missing) sb.Append("\n  ").Append(m.Replace("\n", "⏎"));
            SijiSettings.SetLang(keep);
            return sb.ToString();
        }
    }
}
