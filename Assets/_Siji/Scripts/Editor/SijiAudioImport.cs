// 音频导入规则（Resources/Audio 下自动生效，PC 与 Android/PICO 用同一套）：
//   Music：流式播放 + Vorbis，不预载（省内存，切歌不卡）
//   Amb  ：压缩常驻内存 + Vorbis（循环底噪，单声道的挂在场景里做空间声）
//   SFX  ：短的用 ADPCM 解压常驻（零延迟），长的用 Vorbis；全部单声道，方便 3D 定位
using UnityEditor;
using UnityEngine;

namespace Siji.EditorTools
{
    public class SijiAudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/_Siji/Resources/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            s.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            s.sampleRateOverride = 44100;
            if (assetPath.Contains("/Audio/Music/"))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                s.preloadAudioData = false;
                imp.forceToMono = false;
                imp.loadInBackground = true;
            }
            else if (assetPath.Contains("/Audio/Amb/"))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.5f;
                s.preloadAudioData = true;
                imp.forceToMono = assetPath.Contains("/loop_");
                imp.loadInBackground = true;
            }
            else
            {
                bool longClip = assetPath.Contains("thunder") || assetPath.Contains("complete") || assetPath.Contains("gust") || assetPath.Contains("shimmer") || assetPath.Contains("splash_big");
                s.loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = longClip ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                s.quality = 0.7f;
                s.preloadAudioData = true;
                imp.forceToMono = true;
                imp.loadInBackground = false;
            }
            imp.defaultSampleSettings = s;
            imp.SetOverrideSampleSettings(BuildTargetGroup.Android.ToString(), s);
        }
    }
}
