// 毛毡材质库：从 Resources/Felt/<名字> 读取（材质由菜单“四季/生成毛毡材质”创建）。
using System.Collections.Generic;
using UnityEngine;

namespace Siji
{
    public static class FeltLibrary
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Get(string name)
        {
            if (cache.TryGetValue(name, out var m) && m) return m;
            m = Resources.Load<Material>("Felt/" + name);
            if (!m)
            {
                Debug.LogWarning($"[四季] 缺少毛毡材质 Felt/{name}，先用默认材质代替（请运行菜单 四季/生成毛毡材质）");
                m = new Material(Shader.Find("Siji/Felt")) { name = name };
            }
            cache[name] = m;
            return m;
        }

        public static void ClearCache() => cache.Clear();

        /// <summary>
        /// 复制一份着色器母材质（Resources/Shaders/&lt;名字&gt;）。真机打包会剔除没被资源引用的着色器，
        /// 代码里直接 Shader.Find 在头显上会拿到空（编辑器里看不出来）——所以一律从母材质复制。
        /// </summary>
        public static Material FromBase(string baseName, string fallbackShader)
        {
            var b = Resources.Load<Material>("Shaders/" + baseName);
            if (b) return new Material(b);
            var sh = Shader.Find(fallbackShader);
            if (sh) return new Material(sh);
            Debug.LogError($"[四季] 缺少着色器母材质 Shaders/{baseName}，也找不到着色器 {fallbackShader}");
            return null;
        }
    }
}
