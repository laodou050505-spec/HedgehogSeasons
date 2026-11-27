// 毛毡四季材质：所有毛毡物件共用。
//   · 毛毡质感：三平面采样的纤维法线 + 包裹光（暗面不死黑）+ 绒毛边缘光（sheen）
//   · 四季：_SeasonSlot = 1 草地 / 2 树叶 时，颜色由全局四季色板决定；冬天朝上的表面自动积雪（_SnowAmount）
//   · 换季波纹：从刺猬脚下一圈圈扩散，前沿有一道柔光
//   · 玻璃罩：罩子范围内显示罩住时的季节
//   · 装饰（花、草、落叶、雪团）：_SeasonScale = 1 时按 _SeasonMask（春夏秋冬）随季节长出 / 缩回，枢轴存在 UV2
Shader "Siji/Felt"
{
    Properties
    {
        _Color ("颜色", Color) = (1,1,1,1)
        _BaseMap ("贴图", 2D) = "white" {}
        _FiberMap ("纤维（RG 法线 B 高度）", 2D) = "bump" {}
        _FiberScale ("纤维密度（每米）", Float) = 45
        _FiberStrength ("纤维起伏", Range(0,1.5)) = 0.55
        _Wrap ("包裹光", Range(0,1)) = 0.45
        _Sheen ("绒毛边缘光", Range(0,2)) = 0.6
        _SheenColor ("绒毛颜色", Color) = (1,0.96,0.9,1)
        _SeasonSlot ("四季色板（0 无 1 草 2 叶）", Float) = 0
        _SnowAmount ("积雪", Range(0,1)) = 1
        _SnowThreshold ("积雪坡度", Range(-1,1)) = 0.35
        _SeasonMask ("出现的季节（春夏秋冬）", Vector) = (1,1,1,1)
        _Grow ("长出程度（脚本逐个物体控制，0 缩回 1 长全）", Range(0, 1)) = 1
        _ClipPlane ("裁切平面（物体空间，xyz 法线 w 偏移，保留正面一侧）", Vector) = (0,1,0,0)
        _ClipPlane2 ("第二裁切平面", Vector) = (0,1,0,1000)
        _ClipOn ("裁切开关", Float) = 0
        _CamLight ("相机灯光（界面 / 封面：光固定从视角左上前方来，转向也不变色）", Float) = 0
        _SeasonScale ("随季节缩放", Float) = 0
        _Emission ("自发光", Color) = (0,0,0,0)
        _Grain ("木纹强度（0 = 毛毡）", Range(0,1)) = 0
        _GrainFreq ("木纹密度", Float) = 160
        _GrainMode ("木纹方向（0 车削年轮 1 沿 X 2 沿 Y 3 水平层板）", Float) = 0
        _FiberObj ("纤维跟随物体（会动的角色 = 1）", Float) = 0
        _Strata ("岩层条纹（每米层数，0 = 关）", Float) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "SijiSeason.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _Color, _SheenColor, _Emission;
        float4 _SeasonMask;
        float _FiberScale, _FiberStrength, _Wrap, _Sheen, _SeasonSlot, _SnowAmount, _SnowThreshold, _SeasonScale, _Grain, _GrainFreq, _GrainMode, _FiberObj, _Strata, _Grow, _ClipOn, _CamLight;
        float4 _ClipPlane, _ClipPlane2;
    CBUFFER_END

    // 装饰随季节缩放：以 UV2 里的枢轴为中心
    float3 SijiSeasonScale(float3 posOS, float3 pivotOS)
    {
        if (_SeasonScale < 0.5 && _Grow > 0.999) return posOS;
        float3 pws = TransformObjectToWorld(pivotOS);
        float s = _SeasonScale > 0.5 ? SijiDecorGrow(pws, _SeasonMask) : 1;
        if (_Grow < 0.999)
        {
            // 脚本控制的长出 / 缩回：每一小件按枢轴错开先后，长到头稍微鼓一下
            float g = saturate((_Grow - SijiHash31(floor(pws * 400)) * 0.5) / 0.5);
            s *= g * g * (3 - 2 * g) + 0.14 * sin(g * 3.14159);
        }
        return pivotOS + (posOS - pivotOS) * max(s, 1e-4);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_FiberMap); SAMPLER(sampler_FiberMap);

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float3 pivot : TEXCOORD1; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; float2 uv : TEXCOORD2; float3 os : TEXCOORD3; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = SijiSeasonScale(v.positionOS.xyz, v.pivot);
                o.ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.os = p;
                o.color = half4(SRGBToLinear(v.color.rgb), v.color.a);
                return o;
            }

            // 三平面纤维（粗细两层）：返回扰动后的法线和纤维高度
            void FiberLayer(float3 p, float3 bw, out float h, out float3 d)
            {
                float4 tx = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, p.zy);
                float4 ty = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, p.xz);
                float4 tz = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, p.xy);
                h = tx.b * bw.x + ty.b * bw.y + tz.b * bw.z;
                float2 nx = tx.rg * 2 - 1, ny = ty.rg * 2 - 1, nz = tz.rg * 2 - 1;
                d = float3(0, nx.y, nx.x) * bw.x + float3(ny.x, 0, ny.y) * bw.y + float3(nz.x, nz.y, 0) * bw.z;
            }
            float3 Fiber(float3 ws, float3 n, out float h, bool singleLayer)
            {
                float3 bw = pow(abs(n), 4); bw /= (bw.x + bw.y + bw.z + 1e-5);
                float h1; float3 d1;
                FiberLayer(ws * _FiberScale, bw, h1, d1);
                if (singleLayer)
                {
                    h = saturate(h1);
                    return normalize(n + d1 * (0.85 * _FiberStrength));
                }
                float h2; float3 d2;
                FiberLayer(ws.zxy * _FiberScale * 2.37 + 0.37, bw.zxy, h2, d2);
                h = saturate(h1 * 0.62 + h2 * 0.38);
                return normalize(n + (d1 * 0.7 + d2.yzx * 0.5) * _FiberStrength);
            }

            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_ClipOn > 0.5) clip(min(dot(i.os, _ClipPlane.xyz) + _ClipPlane.w, dot(i.os, _ClipPlane2.xyz) + _ClipPlane2.w));   // 雷劈断的树：切掉根部
                float3 ng = normalize(i.n);
                float h;
                float3 n;
                bool isCamUi = _CamLight > 0.5;
                // 优化：统一采用单层高质量三平面纤维 + 双频斑驳，每像素纹理采样从 9~10 次降至 5~6 次，大幅降低移动端 GPU 带宽
                float3 fp = i.ws;
                if (_FiberObj > 0.5 || isCamUi)
                {
                    float3 nos = normalize(TransformWorldToObjectDir(ng));
                    n = TransformObjectToWorldDir(Fiber(i.os, nos, h, true));
                    fp = i.os;
                }
                else n = Fiber(i.ws, ng, h, true);
                float3 vd = normalize(GetWorldSpaceViewDir(i.ws));

                half3 baseC = _Color.rgb * i.color.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                // 羊毛毡的大块色差：低频斑驳（复用纤维高度 h 替代第 3 次随机斑驳采样，降低移动端带宽开销）
                float3 mp = fp * _FiberScale * 0.07;
                float m1 = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, mp.xz + mp.y * 0.37).b;
                float m2 = isCamUi ? m1 : SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, mp.zy * 0.71 + 0.3).b;
                float mott = (m1 + m2) * 0.5 - 0.5 + (h - 0.5) * 0.35;
                half3 mottle = half3(1 + mott * 0.34, 1 + mott * 0.26, 1 + mott * 0.08);
                float fib = 0.62 + 0.62 * h + 0.22 * smoothstep(0.72, 0.92, h);          // 缝隙更暗、浮在表面的亮纤维更亮
                baseC *= lerp(fib * mottle, 1, _Grain);   // 纤维明暗起伏 + 斑驳（木头不要）
                if (_Grain > 0)
                {
                    // 木纹：物体空间的年轮 / 顺纹，被纤维噪声扭一扭
                    if (_GrainMode > 2.5)
                    {
                        float L = i.ws.y * _GrainFreq;
                        float tone = frac(L * 0.5) < 0.5 ? 1.0 : 0.9;
                        float glue = smoothstep(0.86, 0.98, frac(L)) * smoothstep(1.0, 0.98, frac(L));
                        float grainX = sin(i.ws.x * 410 + i.ws.z * 377 + sin(L * 2.1) * 2.0) * 0.5 + 0.5;
                        baseC *= tone * (1 - 0.32 * glue) * (0.96 + 0.06 * grainX);
                    }
                    // 顺纹木头：纹线随着另一个方向缓缓起伏（像真木板上的山纹），不是一条条平行直线
                    float wob1 = 0.014 * sin(i.os.x * 31 + i.os.y * 7) + 0.006 * sin(i.os.x * 83 + 1.7);
                    float wob2 = 0.014 * sin(i.os.y * 31 + i.os.x * 7) + 0.006 * sin(i.os.y * 83 + 1.7);
                    float g = _GrainMode < 0.5 ? length(i.os.xy) : _GrainMode < 1.5 ? i.os.y + i.os.z * 0.3 + wob1 : _GrainMode < 2.5 ? i.os.x + i.os.z * 0.3 + wob2 : -1000;
                    g = g * _GrainFreq + (h - 0.5) * 2.2 + sin(i.os.z * 90) * 0.3;
                    float ring = pow(abs(sin(g * 3.14159)), 6);
                    baseC *= 1 - _Grain * (0.16 * ring + 0.08 * (1 - h));
                }

                if (_Strata > 0)
                {
                    // 一层层叠起来的毛毡岩：世界高度分层，层线被纤维和低频噪声扭动，层与层之间有一道暗缝
                    float sy = i.ws.y * _Strata + (h - 0.5) * 0.35 + mott * 1.6 + sin(i.ws.x * 23 + i.ws.z * 19) * 0.18;
                    float li = floor(sy), lf = frac(sy);
                    float r = frac(sin(li * 12.9898) * 43758.5453);
                    half3 layer = lerp(half3(1.0, 0.95, 0.86), half3(0.78, 0.66, 0.5), r);
                    float seam = smoothstep(0.0, 0.12, lf) * smoothstep(1.0, 0.82, lf);
                    baseC *= layer * lerp(0.62, 1.0, seam) * (0.93 + 0.1 * lf);
                }
                float edge;
                float4 w = SijiSeasonWeights(i.ws, edge);
                if (_SeasonSlot > 0.5)
                {
                    float3 pal = _SeasonSlot < 1.5 ? SijiPalette(_SijiGrass, w) : SijiPalette(_SijiFoliage, w);
                    // 草地一块块冷暖不一（秋天尤其明显：有的偏橙红、有的还带点黄绿）
                    float pm = (m2 - 0.5) * (1 + w.z * 1.2);
                    pal *= half3(1 + 0.16 * pm, 1 - 0.02 * pm + 0.1 * w.z * (m1 - 0.5), 1 - 0.2 * pm);
                    baseC = pal * i.color.rgb * fib * mottle;
                }
                // 冬天积雪：朝上的表面，边缘被纤维打散
                float snow = smoothstep(_SnowThreshold, _SnowThreshold + 0.25, ng.y + (h - 0.5) * 0.4) * w.w * _SnowAmount;
                baseC = lerp(baseC, _SijiSnowColor.rgb * (0.94 + 0.08 * h), snow);
                n = normalize(lerp(n, ng, snow * 0.5));

                // 光照：主光（包裹 + 阴影）+ 环境 + 附加光
                float4 sc = TransformWorldToShadowCoord(i.ws);
                Light ml = GetMainLight(sc);
                if (_CamLight > 0.5)
                {
                    // 界面 / 封面总是正对玩家：光也跟着视角走（左上前方），不管玩家转向哪边颜色都一样
                    ml.direction = normalize(mul((float3x3)UNITY_MATRIX_I_V, float3(-0.35, 0.55, 0.75)));
                    ml.color = half3(1.0, 0.96, 0.9) * 0.62;   // 界面：柔和的暖光（以前 1.25 过曝，奶油色底板变白）
                    ml.shadowAttenuation = 1; ml.distanceAttenuation = 1;
                }
                // 大形用几何法线的包裹光（柔和），纤维细节单独再调制一次（看得出毛毡纹理）
                half ndl = dot(ng, ml.direction);
                half diff = saturate((ndl + _Wrap) / (1 + _Wrap));
                half detail = saturate(dot(n, ml.direction) - ndl + 0.5);
                diff *= 0.55 + 0.9 * detail;
                half3 lit = ml.color * diff * ml.shadowAttenuation * ml.distanceAttenuation;
                // 环境光按法线方向采样，世界里朝北朝南会不一样；界面换成“相对视角”的法线（像永远面朝同一方向那样采样）
                float3 nsh = n;
                if (_CamLight > 0.5) { float3 nv = mul((float3x3)UNITY_MATRIX_V, n); nsh = normalize(float3(nv.x, nv.y, -nv.z)); }
                half3 amb = (_CamLight > 0.5 ? half3(0.32, 0.31, 0.30) : SampleSH(nsh)) * (0.78 + 0.44 * h);   // 界面用固定的低环境光（不随场景 / 季节变）
                #if defined(_ADDITIONAL_LIGHTS)
                uint cnt = _CamLight > 0.5 ? 0 : GetAdditionalLightsCount();
                for (uint li = 0; li < cnt; li++)
                {
                    Light al = GetAdditionalLight(li, i.ws);
                    lit += al.color * al.distanceAttenuation * saturate((dot(n, al.direction) + _Wrap) / (1 + _Wrap));
                }
                #endif
                amb *= lerp(half3(1, 1, 1), half3(0.82, 0.92, 1.18), snow);    // 雪的背光面偏冷蓝（天光），向光面仍是暖的
                half3 col = baseC * (lit + amb);
                // 绒毛边缘光：毛毡最重要的观感
                half fres = _CamLight > 0.5 ? 0 : pow(1 - saturate(dot(n, vd)), 3);   // 界面不要随视角变的边缘光
                // 绒毛的光晕带着自身颜色（不是白边），粗糙纤维处更亮
                col += _Sheen * fres * lerp(baseC * 1.6 + 0.12, 1, snow) * _SheenColor.rgb * (amb + ml.color * 0.3 * ml.shadowAttenuation) * (0.6 + 0.6 * h);
                // 换季波纹前沿的柔光
                if (_Grain > 0.5)
                {
                    float3 hv = normalize(ml.direction + vd);
                    col += pow(saturate(dot(ng, hv)), 36) * 0.22 * ml.color * ml.shadowAttenuation;   // 上漆木头的柔和高光
                }
                col += edge * half3(1, 0.95, 0.82) * 0.28;
                col += _Emission.rgb;
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 pivot : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 os : TEXCOORD0; };
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                o.os = SijiSeasonScale(v.positionOS.xyz, v.pivot);
                float3 ws = TransformObjectToWorld(o.os);
                float3 nw = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
                #else
                float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nw, ld));
                #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 frag(V i) : SV_Target { if (_ClipOn > 0.5) clip(min(dot(i.os, _ClipPlane.xyz) + _ClipPlane.w, dot(i.os, _ClipPlane2.xyz) + _ClipPlane2.w)); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 pivot : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 os : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.os = SijiSeasonScale(v.positionOS.xyz, v.pivot); o.positionCS = TransformObjectToHClip(o.os); return o; }
            half4 frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); if (_ClipOn > 0.5) clip(min(dot(i.os, _ClipPlane.xyz) + _ClipPlane.w, dot(i.os, _ClipPlane2.xyz) + _ClipPlane2.w)); return 0; }
            ENDHLSL
        }
    }
}
