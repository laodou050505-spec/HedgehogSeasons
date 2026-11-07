// 玩家设置：语言、音乐音量、音效音量（PlayerPrefs，和关卡进度分开存）。
//   语言默认跟系统：中文系统用中文，其它用英文。
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public static class SijiSettings
    {
        const string KLang = "hedgehog.lang", KMusic = "hedgehog.vol.music", KSfx = "hedgehog.vol.sfx";
        public static float Music { get; private set; } = 0.8f;
        public static float Sfx { get; private set; } = 1f;
        public static event System.Action Changed;
        static bool loaded;

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            string l = PlayerPrefs.GetString(KLang, "");
            if (l == "")
            {
                var sl = Application.systemLanguage;
                l = sl == SystemLanguage.Chinese || sl == SystemLanguage.ChineseSimplified || sl == SystemLanguage.ChineseTraditional ? "zh" : "en";
            }
            Loc.Current = l == "en" ? Lang.En : Lang.Zh;
            Music = PlayerPrefs.GetFloat(KMusic, 0.8f);
            Sfx = PlayerPrefs.GetFloat(KSfx, 1f);
        }

        public static void SetLang(Lang lang)
        {
            Loc.Current = lang;
            PlayerPrefs.SetString(KLang, lang == Lang.En ? "en" : "zh"); PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void SetMusic(float v) { Music = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KMusic, Music); PlayerPrefs.Save(); Changed?.Invoke(); }
        public static void SetSfx(float v) { Sfx = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KSfx, Sfx); PlayerPrefs.Save(); Changed?.Invoke(); }
    }
}
