// 帧率记录：每 5 秒往日志写一行 [Perf]（平均帧率、最慢一帧、超过 1.5 倍目标帧时间的帧数），
// 真机上用 adb logcat -s Unity | grep Perf 就能看到玩家实际的流畅度。不分配内存。
using UnityEngine;

namespace Siji
{
    public class SijiPerf : MonoBehaviour
    {
        float t, worst; int frames, slow;
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            t += dt; frames++; worst = Mathf.Max(worst, dt);
            float target = 1f / Mathf.Max(60, Application.targetFrameRate > 0 ? Application.targetFrameRate : 72);
            if (dt > target * 1.5f) slow++;
            if (t >= 5)
            {
                var inp = SijiInput.Instance;
                Debug.Log($"[Perf] fps={frames / t:F1} worst={worst * 1000:F1}ms slow={slow}/{frames} eye={(inp ? inp.TakeEyeOkRatio() : 0):P0}");   // eye = 这 5 秒里眼动有效的帧占比
                t = 0; frames = 0; slow = 0; worst = 0;
            }
        }
    }
}
