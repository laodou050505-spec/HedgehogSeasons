// 存档（PlayerPrefs，JSON）：每关最高星级、果袋里的浆果数、已经拿过的浆果（重玩不再出现）。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    [System.Serializable]
    public class SijiSave
    {
        const string Key = "hedgehog.progress.v1";
        public int pouch = 1;                                  // 开局果袋里 1 颗
        public List<string> starIds = new List<string>();      // 关卡 id
        public List<int> stars = new List<int>();              // 对应的最高星级（0 = 玩过没到家）
        public List<string> taken = new List<string>();        // 拿过的浆果：“关卡id/浆果id”

        static SijiSave cur;
        public static SijiSave Get()
        {
            if (cur != null) return cur;
            var j = PlayerPrefs.GetString(Key, "");
            cur = string.IsNullOrEmpty(j) ? new SijiSave() : JsonUtility.FromJson<SijiSave>(j) ?? new SijiSave();
            return cur;
        }
        public void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
        public static void Reset() { cur = new SijiSave(); cur.Save(); }

        public int Stars(string id) { int i = starIds.IndexOf(id); return i < 0 ? -1 : stars[i]; }
        public void SetStars(string id, int s)
        {
            int i = starIds.IndexOf(id);
            if (i < 0) { starIds.Add(id); stars.Add(s); } else stars[i] = Mathf.Max(stars[i], s);
        }
        public HashSet<string> TakenIn(string levelId)
        {
            var r = new HashSet<string>();
            foreach (var t in taken) if (t.StartsWith(levelId + "/")) r.Add(t.Substring(levelId.Length + 1));
            return r;
        }
        public bool Take(string levelId, string berryId)
        {
            var k = levelId + "/" + berryId;
            if (taken.Contains(k)) return false;
            taken.Add(k); pouch++;
            return true;
        }
    }
}
