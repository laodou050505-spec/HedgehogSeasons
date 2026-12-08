// 手眼输入：头显上读 PICO 手部追踪（捏合 / 捏合点 / 掌心速度）+ 眼动（无效时退回头部朝向）；
// 编辑器里没有头显时，用鼠标模拟一只“虚拟右手”：
//   鼠标射线 = 视线；左键按住 = 捏合（捏合点在射线上、按下时对准的物体深度）；右键按住 = 张开手挥动（扇风）；
//   中键拖动 = 转头；滚轮 = 改变捏合点的深度；按住 Q / E = 逆 / 顺时针转手腕（换季）。
using ByteDance.PICO.XR;
using UnityEngine;
using UnityEngine.XR;

namespace Siji
{
    public class HandState
    {
        public string side;
        public bool tracked, pinch, pinchStart, pinchEnd, open;
        public Vector3 pt, tip, palm, vel;
        public float speed;
        /// <summary>手腕累计转角（度）：伸直手臂、绕手自己的指向（手腕→中指根）左右转，向右（顺时针，从手背后面顺着手臂看）为正。</summary>
        public float roll;
        /// <summary>手指指向（手腕→中指根，单位向量）；编辑器 / 自动测试没有时为 0。</summary>
        public Vector3 fwd;
        /// <summary>手心朝向（单位向量，手心朝下时 y≈-1、朝上时 y≈+1）；没有数据时为 0。翻手换季用。</summary>
        public Vector3 palmNormal;
        /// <summary>竖大拇指（换季手势）：其余四指握拳、拇指伸直。thumbDir = 拇指根关节→拇指尖（单位向量），thumbTip = 拇指尖位置。</summary>
        public bool thumbsUp;
        public Vector3 thumbDir, thumbTip;
        Vector3 prevPalm; bool wasTracked;
        Quaternion prevRot; bool hasRot;

        // 对齐 PICO B3110 真机实测黄金阈值（原 1.8cm 过严，现 2.5cm/4.0cm 并融合系统捏合状态）
        public const float PinchOn = 0.025f, PinchOff = 0.040f;

        /// <summary>喂一帧数据：pinchDist 是拇指尖到食指尖的距离；sysPinch 为 PICO 系统级捏合判定兜底。</summary>
        public void Feed(bool ok, Vector3 thumb, Vector3 index, Vector3 palmPos, float pinchDist, bool openHand, float dt, bool sysPinch = false)
        {
            if (!ok)
            {
                pinchEnd = pinch; pinchStart = false; pinch = false; tracked = false; open = false; speed = 0; wasTracked = false; hasRot = false; thumbsUp = false;
                return;
            }
            tracked = true;
            bool was = pinch;
            pinch = was ? (pinchDist < PinchOff || (sysPinch && pinchDist < 0.055f)) : (pinchDist < PinchOn || (sysPinch && pinchDist < 0.042f));
            pinchStart = !was && pinch;
            pinchEnd = was && !pinch;
            open = openHand && !pinch;
            pt = (thumb + index) * 0.5f;
            tip = index;
            prevPalm = wasTracked ? palm : palmPos;
            palm = palmPos;
            vel = (palm - prevPalm) / Mathf.Max(dt, 1e-3f);
            speed = speed * 0.6f + vel.magnitude * 0.4f;
            wasTracked = true;
        }

        /// <summary>喂大拇指（Feed 之后调用）：strict = 严格判定（握拳 + 拇指伸直，进入用），loose = 宽松判定（已经竖着时用来保持，边界上不会闪）。</summary>
        public void FeedThumb(bool strict, bool loose, Vector3 dir, Vector3 tipPos)
        {
            thumbsUp = tracked && !pinch && (thumbsUp ? loose : strict);
            thumbDir = dir; thumbTip = tipPos;
        }

        /// <summary>喂手的朝向（Feed 之后调用）：取这一帧相对上一帧的转动里、绕“眼→手”连线的那一部分（swing-twist 分解），累加到 roll。</summary>
        public void FeedRotation(Quaternion rot, Vector3 eye)
        {
            if (!tracked) { hasRot = false; return; }
            if (hasRot)
            {
                var v = rot * Vector3.forward;   // 绕手自己的指向转（伸直手臂时就是前臂的轴）
                var dq = rot * Quaternion.Inverse(prevRot);
                float ang = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(Vector3.Dot(new Vector3(dq.x, dq.y, dq.z), v), dq.w) * Mathf.Rad2Deg);
                if (Mathf.Abs(ang) < 40) roll -= ang;   // Unity 左手系：顺着 v 看，正角是逆时针 → 取负 = 顺时针为正；一帧转太多当追踪跳变丢掉
            }
            prevRot = rot; hasRot = true; fwd = rot * Vector3.forward;
        }
    }

    public class SijiInput : MonoBehaviour
    {
        public static SijiInput Instance { get; private set; }
        public Camera cam;
        public Transform trackingOrigin;
        [Tooltip("眼动视线平滑（秒）")] public float gazeSmoothing = 0.035f;

        public readonly HandState Left = new HandState { side = "left" }, Right = new HandState { side = "right" };
        public Ray Gaze { get; private set; }
        public bool OnDevice => !Application.isEditor && XRSettings.isDeviceActive;
        public bool EyeTracked { get; private set; }
        /// <summary>手部追踪的 26 个关节（世界坐标）和半径；[0] 左手 [1] 右手；JointsOk 这一帧是否有效。真手遮挡（SijiHandOccluder）用。</summary>
        public readonly Vector3[][] JointPos = { new Vector3[26], new Vector3[26] };
        public readonly float[][] JointRad = { new float[26], new float[26] };
        public readonly bool[] JointsOk = new bool[2];
        /// <summary>头显当前是否处于手柄输入模式（用于 UI 温和提示玩家放下手柄切回裸手操作）</summary>
        public bool IsControllerMode { get; private set; }

        /// <summary>编辑器模拟：给一条射线，返回射线上“可以捏的东西”的距离（没有就返回 null）。由玩法层提供。</summary>
        public System.Func<Ray, float?> DepthHint;
        /// <summary>自动测试：为 true 时不读设备 / 鼠标，由测试脚本直接喂手的数据（Left / Right.Feed）。</summary>
        public bool scripted;
        public void SetGaze(Ray r) => Gaze = r;

        HandJointLocations locs = new HandJointLocations { jointLocations = new HandJointLocation[(int)HandJoint.JointMax] };
        EyeTrackingData eye = new EyeTrackingData { eyeDatas = new PerEyeData[(int)PerEyeUsage.EyeCount] };
        bool eyeStarted, eyeTried;
        // 眼动启动 / 自愈：第一次装好打开时系统会弹“允许眼动追踪”的授权框，授权之前启动眼动会失败——以前只试一次，失败了整局都退回头部朝向（看哪里都没反应）。
        // 现在：没启动成功就每 2 秒重试；启动了但连续 3 秒拿不到有效眼动数据就停掉重启；从授权框 / 系统界面回到游戏也重启。
        float eyeRetryT, eyeBadT; int eyeFrames, eyeOkFrames;
        /// <summary>最近一段时间里眼动有效的帧占比（性能日志里打出来，真机排查用），读一次清零。</summary>
        public float TakeEyeOkRatio() { float r = eyeFrames > 0 ? eyeOkFrames / (float)eyeFrames : 0; eyeFrames = eyeOkFrames = 0; return r; }
        void RestartEye(string why)
        {
            if (eyeStarted) { var stop = new EyeTrackingStopInfo(); PXR_MotionTracking.StopEyeTracking(ref stop); }
            eyeStarted = false; eyeTried = false; eyeRetryT = 0; eyeBadT = 0;
            Debug.Log("[Eye] 重启眼动：" + why);
        }
        void OnApplicationFocus(bool focus) { if (focus && OnDevice) RestartEye("回到游戏"); }
        void OnApplicationPause(bool paused) { if (!paused && OnDevice) RestartEye("从后台恢复"); }
        Vector3 gazeDir;
        float simDepth = 0.6f; float yaw, pitch = 25; bool lookInit;

        HandAimState aimState;
        readonly Vector3[] prevRawWrist = new Vector3[2], prevRawIdx = new Vector3[2];
        readonly int[] freezeCnt = new int[2];

        void Awake()
        {
            Instance = this;
            if (!GetComponent<SijiHandOccluder>()) gameObject.AddComponent<SijiHandOccluder>().input = this;   // 真手遮挡
            if (eye.eyeDatas != null)
                for (int i = 0; i < eye.eyeDatas.Length; i++)
                    eye.eyeDatas[i].SetVersion(PXR_MotionTracking.PXR_EYE_TRACKING_API_VERSION);
        }
        void OnDisable()
        {
            if (eyeStarted) { var stop = new EyeTrackingStopInfo(); PXR_MotionTracking.StopEyeTracking(ref stop); eyeStarted = false; eyeTried = false; }
        }

        Vector3 ToWorld(Vector3 p) => trackingOrigin ? trackingOrigin.TransformPoint(p) : p;

        void Update()
        {
            if (!cam) cam = Camera.main;
            if (!cam) return;
            if (!trackingOrigin) trackingOrigin = cam.transform.parent;
            float dt = Time.deltaTime;
            if (scripted) return;
            if (OnDevice) PollDevice(dt); else PollMouse(dt);
        }

        // ───────── 头显 ─────────
        void PollDevice(float dt)
        {
            var dev = PXR_HandTracking.GetActiveInputDevice();
            bool handsActive = dev == ActiveInputDevice.HandTrackingActive;
            IsControllerMode = dev == ActiveInputDevice.ControllerActive;
            ReadHand(handsActive, HandType.HandLeft, Left, dt, 0);
            ReadHand(handsActive, HandType.HandRight, Right, dt, 1);
            EyeTracked = ReadEye(out var e);
            var ct = cam.transform;
            var target = EyeTracked ? e : new Ray(ct.position, ct.forward);
            float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, gazeSmoothing));
            gazeDir = gazeDir == Vector3.zero ? target.direction : Vector3.Slerp(gazeDir, target.direction, k);
            Gaze = new Ray(target.origin, gazeDir.normalized);
        }

        void ReadHand(bool active, HandType type, HandState h, float dt, int idx)
        {
            if (!active || !PXR_HandTracking.GetJointLocations(type, ref locs) || locs.isActive == 0 || locs.jointLocations == null) { freezeCnt[idx] = 0; JointsOk[idx] = false; h.Feed(false, default, default, default, 1, false, dt); return; }
            const ulong need = (ulong)(HandLocationStatus.PositionValid | HandLocationStatus.PositionTracked);
            bool okAll = true;
            Vector3 P(HandJoint j) { var l = locs.jointLocations[(int)j]; if (((ulong)l.locationStatus & need) != need) okAll = false; return ToWorld(l.pose.Position.ToVector3()); }
            var thumb = P(HandJoint.JointThumbTip); var index = P(HandJoint.JointIndexTip);
            var wrist = P(HandJoint.JointWrist); var mid = P(HandJoint.JointMiddleProximal);
            var midTip = P(HandJoint.JointMiddleTip); var ringTip = P(HandJoint.JointRingTip);
            if (!okAll) { freezeCnt[idx] = 0; JointsOk[idx] = false; h.Feed(false, default, default, default, 1, false, dt); return; }
            // 硬件追踪卡帧/冻结帧过滤（连续 14 帧零位移视为冻结，避免幽灵手悬空误触）
            var rw = locs.jointLocations[(int)HandJoint.JointWrist].pose.Position.ToVector3();
            var ri = locs.jointLocations[(int)HandJoint.JointIndexTip].pose.Position.ToVector3();
            if ((rw - prevRawWrist[idx]).sqrMagnitude == 0f && (ri - prevRawIdx[idx]).sqrMagnitude == 0f)
            {
                if (++freezeCnt[idx] >= 14) { JointsOk[idx] = false; h.Feed(false, default, default, default, 1, false, dt); return; }
            }
            else { freezeCnt[idx] = 0; prevRawWrist[idx] = rw; prevRawIdx[idx] = ri; }
            for (int j = 0; j < 26 && j < locs.jointLocations.Length; j++) { var jl = locs.jointLocations[j]; JointPos[idx][j] = ToWorld(jl.pose.Position.ToVector3()); JointRad[idx][j] = jl.radius; }
            JointsOk[idx] = true;
            var palm = Vector3.Lerp(wrist, mid, 0.6f);
            // 张开手：中指、无名指都伸直（指尖离掌心远）
            bool open = Vector3.Distance(midTip, palm) > 0.075f && Vector3.Distance(ringTip, palm) > 0.065f;
            bool sysPinch = PXR_HandTracking.GetAimState(type, ref aimState) &&
                            ((aimState.aimStatus & HandAimStatus.AimIndexPinching) != 0 || aimState.touchStrengthRay > 0.85f);
            h.Feed(true, thumb, index, palm, Vector3.Distance(thumb, index), open, dt, sysPinch);
            // 手的朝向：手指方向（手腕→中指根）+ 掌心横向（小指根→食指根）
            var idxP = P(HandJoint.JointIndexProximal); var litP = P(HandJoint.JointLittleProximal);
            var fwd = mid - wrist; var across = idxP - litP;
            if (fwd.sqrMagnitude > 1e-6f && across.sqrMagnitude > 1e-6f)
            {
                h.FeedRotation(Quaternion.LookRotation(fwd, Vector3.Cross(fwd, across)), cam.transform.position);
                // 手心方向：右手 fwd×(食指根−小指根) 指向手心，左手相反
                var n = Vector3.Cross(fwd, across).normalized; h.palmNormal = type == HandType.HandLeft ? -n : n;
            }
            // 竖大拇指：食指 / 中指 / 无名指 / 小指的指尖都收在掌心附近（握拳），拇指伸直、指尖离食指根远
            var littleTip = P(HandJoint.JointLittleTip); var thProx = P(HandJoint.JointThumbProximal); var thDist = P(HandJoint.JointThumbDistal);
            float fi = Vector3.Distance(index, palm), fm = Vector3.Distance(midTip, palm), fr = Vector3.Distance(ringTip, palm), fl = Vector3.Distance(littleTip, palm);
            float maxF = Mathf.Max(fi, fm, fr, fl);
            float out1 = Vector3.Distance(thumb, idxP);
            float straight = Vector3.Dot((thDist - thProx).normalized, (thumb - thDist).normalized);
            bool strict = maxF < 0.062f && out1 > 0.048f && straight > 0.6f;
            bool loose = maxF < 0.078f && out1 > 0.038f && straight > 0.35f;
            var td = thumb - thProx;
            h.FeedThumb(strict, loose, td.sqrMagnitude > 1e-8f ? td.normalized : Vector3.zero, thumb);
        }

        bool ReadEye(out Ray ray)
        {
            ray = default;
            float udt = Time.unscaledDeltaTime;
            eyeFrames++;
            if (!eyeStarted)
            {
                eyeRetryT -= udt;
                if (eyeTried && eyeRetryT > 0) return false;
                eyeTried = true; eyeRetryT = 2f;
                var start = new EyeTrackingStartInfo { needCalibration = 0, mode = EyeTrackingMode.PXR_ETM_BOTH };
                int ret = PXR_MotionTracking.StartEyeTracking(ref start);
                eyeStarted = ret == 0; eyeBadT = 0;
                Debug.Log("[Eye] StartEyeTracking ret=" + ret);
                if (!eyeStarted) return false;
            }
            bool ok = ReadEyeData(out ray);
            if (ok) { eyeBadT = 0; eyeOkFrames++; }
            else if ((eyeBadT += udt) > 3f) RestartEye("连续 3 秒没有有效眼动数据");
            return ok;
        }

        bool ReadEyeData(out Ray ray)
        {
            ray = default;
            var info = new EyeTrackingDataGetInfo
            {
                displayTime = 0,
                flags = EyeTrackingDataGetFlags.PXR_EYE_POSITION | EyeTrackingDataGetFlags.PXR_EYE_ORIENTATION
            };
            if (PXR_MotionTracking.GetEyeTrackingData(ref info, ref eye) != 0 || eye.eyeDatas == null) return false;
            var cmb = eye.eyeDatas[(int)PerEyeUsage.Combined];
            if (cmb.isPoseValid == 0) return false;
            if (cmb.isOpennessValid != 0 && cmb.openness < 0.05f) return false;   // 真正闭眼才不用
            var o = new Vector3(cmb.pose.position.x, cmb.pose.position.y, -cmb.pose.position.z);
            var q = new Quaternion(cmb.pose.orientation.x, cmb.pose.orientation.y, -cmb.pose.orientation.z, -cmb.pose.orientation.w);
            if (float.IsNaN(o.x) || float.IsNaN(q.x)) return false;
            var rawDir = q * Vector3.forward;
            if (rawDir.sqrMagnitude < 1e-6f) return false;
            var dir = trackingOrigin ? trackingOrigin.TransformDirection(rawDir) : rawDir;
            // 对齐官方 PXR_EyeGazeCursorDriver：若设备返回原点全 0 则退回相机眼心位置
            var worldOrigin = o.sqrMagnitude > 1e-6f ? ToWorld(o) : (cam ? cam.transform.position : Vector3.zero);
            ray = new Ray(worldOrigin, dir.normalized);
            return true;
        }

        // ───────── 编辑器：鼠标模拟 ─────────
        void PollMouse(float dt)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Left.Feed(false, default, default, default, 1, false, dt);
            if (mouse == null) { Right.Feed(false, default, default, default, 1, false, dt); return; }
            var ct = cam.transform;
            if (!lookInit) { var e = ct.localEulerAngles; yaw = e.y; pitch = e.x > 180 ? e.x - 360 : e.x; lookInit = true; }
            if (mouse.middleButton.isPressed)
            {
                var d = mouse.delta.ReadValue();
                yaw += d.x * 0.15f; pitch = Mathf.Clamp(pitch - d.y * 0.15f, -60, 80);
                ct.localRotation = Quaternion.Euler(pitch, yaw, 0);
            }
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            Gaze = ray;
            bool pinchHeld = mouse.leftButton.isPressed, waving = mouse.rightButton.isPressed;
            // 捏合点深度：没捏的时候跟着射线上最近的可捏物体；捏住以后保持（这样拖动就是在一个面上移动）
            if (!Right.pinch)
            {
                var hint = DepthHint?.Invoke(ray);
                simDepth = hint ?? 0.6f;
            }
            float wheel = mouse.scroll.ReadValue().y;
            // 转手腕（不用捏）：按住 E 顺时针 / Q 逆时针；滚轮改捏合点深度
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null) { if (kb.eKey.isPressed) Right.roll += 240 * dt; if (kb.qKey.isPressed) Right.roll -= 240 * dt; }
            if (kb != null) Right.palmNormal = kb.eKey.isPressed ? Vector3.down : kb.qKey.isPressed ? Vector3.up : -ct.right;
            if (Mathf.Abs(wheel) > 0.01f) simDepth = Mathf.Clamp(simDepth + Mathf.Sign(wheel) * 0.03f, 0.15f, 3f);
            var p = ray.GetPoint(simDepth);
            Right.Feed(true, p, p, p, pinchHeld ? 0 : 1, waving || (kb != null && kb.fKey.isPressed), dt);   // 翻手要张开手（按 F 时视为张开）
            // 编辑器竖大拇指：按住 R = 拇指朝上（待命），再按住 E = 手腕顺时针转（下一季）/ Q = 逆时针（上一季）
            bool th = kb != null && (kb.rKey.isPressed || kb.eKey.isPressed || kb.qKey.isPressed);
            float tilt = kb == null ? 0 : kb.eKey.isPressed ? 70 : kb.qKey.isPressed ? -70 : 0;
            var hp = ct.position + ct.forward * 0.42f - Vector3.up * 0.12f;
            var tdir = Quaternion.AngleAxis(-tilt, ct.forward) * Vector3.up;
            Right.FeedThumb(th, th, tdir, hp + tdir * 0.05f);
            if (th) { Right.palm = hp; Right.fwd = ct.forward; }   // 前臂朝前：转手腕 = 拇指绕视线方向转
        }
    }
}
