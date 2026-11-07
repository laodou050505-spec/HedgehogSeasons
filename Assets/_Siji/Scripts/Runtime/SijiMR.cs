// 头显上看场景用的入口（玩法做好之前的美术验收版）：
//   · 开 PICO 视频透视（相机清屏全透明，真实房间就是背景），追踪原点设为地面
//   · 头显追踪起来后把玩家对齐到浮岛环中心、面朝 +Z（浮岛环绕在玩家四周，桌面高度）
//   · 头显只用手势 + 眼动（没有手柄），交互全在 SijiPlay / SijiInput 里
using System.Collections.Generic;
using Siji.Logic;
using UnityEngine;
using UnityEngine.XR;

namespace Siji
{
    public class SijiMR : MonoBehaviour
    {
        public Camera cam;
        public LevelView level;
        public int startLevel = 0;
        bool aligned, floorSet; float retry;

        void Start()
        {
            ApplyPassthrough();
            if (level) level.Build(startLevel);
        }

        void OnApplicationPause(bool paused) { if (!paused) ApplyPassthrough(); }

        void ApplyPassthrough()
        {
            if (Application.isEditor || !XRSettings.isDeviceActive) return;
            ByteDance.PICO.XR.PXR_Manager.EnableVideoSeeThrough = true;
            if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); }
        }

        /// <summary>把 XR Origin 旋转 / 平移，使玩家此刻的头在原点正上方、面朝 +Z（地面高度不变）。</summary>
        public void Align()
        {
            var origin = transform;
            var lp = origin.InverseTransformPoint(cam.transform.position);
            var lf = Quaternion.Inverse(origin.rotation) * cam.transform.forward; lf.y = 0;
            if (lf.sqrMagnitude < 1e-4f) return;
            float lyaw = Mathf.Atan2(lf.x, lf.z) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0, -lyaw, 0);
            origin.rotation = rot;
            var p = new Vector3(0, lp.y, 0) - rot * lp;
            origin.position = new Vector3(p.x, 0, p.z);
            aligned = true;
        }

        void Update()
        {
            if (XRSettings.isDeviceActive && cam)
            {
                if (!aligned && cam.transform.localPosition.sqrMagnitude > 0.01f) Align();
                if (!floorSet)
                {
                    retry -= Time.unscaledDeltaTime;
                    if (retry <= 0)
                    {
                        retry = 1;
                        var subs = new List<XRInputSubsystem>();
                        SubsystemManager.GetSubsystems(subs);
                        foreach (var s in subs)
                            if ((s.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                                floorSet |= s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                    }
                }
            }
        }
    }
}
