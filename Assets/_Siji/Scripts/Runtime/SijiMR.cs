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
        bool aligned, floorSet, passthroughApplied; float retry;
        readonly List<XRInputSubsystem> subs = new List<XRInputSubsystem>();

        void Start()
        {
            ApplyPassthrough(false);
            // 若场景已有 SijiUI，由 SijiUI 按进度统一加载关卡，避免启动重复构建两遍浮岛
            if (level && !FindAnyObjectByType<SijiUI>()) level.Build(startLevel);
        }

        void OnDestroy()
        {
            for (int i = 0; i < subs.Count; i++) if (subs[i] != null) subs[i].trackingOriginUpdated -= OnOriginUpdated;
        }

        void OnOriginUpdated(XRInputSubsystem s)
        {
            // 玩家长按系统键回中后重新对齐浮岛中心
            if (aligned && cam) Align();
        }

        void OnApplicationPause(bool paused) { if (!paused) ApplyPassthrough(true); }
        void OnApplicationFocus(bool focus) { if (focus) ApplyPassthrough(true); }

        void ApplyPassthrough(bool forceReset)
        {
            if (Application.isEditor || !XRSettings.isDeviceActive) return;
            // 避免 PXR_Manager.EnableVideoSeeThrough setter 缓存短路导致后台恢复黑屏
            if (forceReset) ByteDance.PICO.XR.PXR_Manager.EnableVideoSeeThrough = false;
            ByteDance.PICO.XR.PXR_Manager.EnableVideoSeeThrough = true;
            ByteDance.PICO.XR.PXR_Plugin.Boundary.UPxr_SetSeeThroughBackground(true);
            // 锁定 PICO 72Hz 舒适流畅档，避免在 90Hz 下轻微波动触发 45Hz 半帧掉帧
            ByteDance.PICO.XR.PXR_Plugin.System.UPxr_SetSystemDisplayFrequency(72f);
            passthroughApplied = true;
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
                // 冷启动 XR 晚于 Start() 激活时在此补开透视，防止整局卡在不透明米色背景
                if (!passthroughApplied) ApplyPassthrough(false);
                if (!floorSet)
                {
                    retry -= Time.unscaledDeltaTime;
                    if (retry <= 0)
                    {
                        retry = 0.25f;
                        SubsystemManager.GetSubsystems(subs);
                        for (int i = 0; i < subs.Count; i++)
                        {
                            var s = subs[i];
                            if (s == null) continue;
                            if ((s.GetSupportedTrackingOriginModes() & TrackingOriginModeFlags.Floor) != 0)
                                floorSet |= s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                            s.trackingOriginUpdated -= OnOriginUpdated;
                            s.trackingOriginUpdated += OnOriginUpdated;
                        }
                    }
                }
                if (floorSet && !aligned && cam.transform.localPosition.sqrMagnitude > 0.01f) Align();
            }
        }
    }
}
