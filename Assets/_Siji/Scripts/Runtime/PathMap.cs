// 路径映射：把关卡的一维小路 s 映射到玩家周围的螺旋弧线上（浮岛本地坐标）。
// 玩家在原点、面朝 +Z；s 增大时从左后方绕过正前方到右后方。u 是离小路中心线的横向偏移（向外为正）。
using Siji.Logic;
using UnityEngine;

namespace Siji
{
    public class PathMap
    {
        public readonly LevelLayout Lay;
        public readonly float R, Y0, Theta0;

        public PathMap(LevelLayout lay, float radius = 0.95f, float y0 = 0.86f)
        {
            Lay = lay; R = radius; Y0 = y0;
            Theta0 = -(float)lay.L / (2 * radius);
        }

        public float Theta(double s) => Theta0 + (float)s / R;
        public float Height(double s) => Y0 + (float)Lay.HeightAt(s);

        /// <summary>小路上 s 处、横向偏移 u 的岛面位置（超出 [0, L] 的部分沿切线外延）。</summary>
        public Vector3 Pos(double s, float u = 0)
        {
            double sc = s < 0 ? 0 : s > Lay.L ? Lay.L : s;
            float th = Theta(sc);
            float r = R + u;
            var p = new Vector3(Mathf.Sin(th) * r, Height(sc), Mathf.Cos(th) * r);
            if (s < 0) p += Tangent(0) * (float)s;
            else if (s > Lay.L) p += Tangent(Lay.L) * (float)(s - Lay.L);
            return p;
        }

        public Vector3 Tangent(double s) { float th = Theta(s); return new Vector3(Mathf.Cos(th), 0, -Mathf.Sin(th)); }
        public Vector3 Outward(double s) { float th = Theta(s); return new Vector3(Mathf.Sin(th), 0, Mathf.Cos(th)); }

        /// <summary>物体本地 +Z 指向前进方向时的旋转。</summary>
        public Quaternion Rot(double s) => Quaternion.LookRotation(Tangent(s), Vector3.up);
    }
}
