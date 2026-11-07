// 羊毛毡绒毛壳：把网格沿法线撑大画三层（经典壳层毛发），纹理 G 通道是“毛发截面点”，值 = 这根毛的长度。
//   第 k 层只保留长度 > k 的毛 → 三层叠起来就是一根根往外变细的短绒毛；正面看是一层细密的毛糙颗粒，轮廓处是毛茸茸的光晕。
//   颜色取顶点色（和本体一致），顶点 alpha = 绒毛遮罩（眼睛、鼻头、嘴为 0）。
//   三个 pass 分别挂在 URP 前向会画的三个 LightMode 上（SRPDefaultUnlit → UniversalForward → UniversalForwardOnly，由内到外）。
Shader "Siji/FeltFuzz"
{
    Properties
    {
        _Color ("颜色", Color) = (1,1,1,1)
        _FuzzMap ("绒毛（R 散纤维 G 毛发点）", 2D) = "black" {}
        _FuzzScale ("毛发密度（每米，物体空间）", Float) = 90
        _FuzzLen ("绒毛长度（米）", Float) = 0.0012
        _Density ("正面密度", Range(0,1)) = 0.55
        _EdgeDensity ("轮廓密度", Range(0,1)) = 0.75
        _Wrap ("包裹光", Range(0,1)) = 0.6
        _Lift ("毛尖提亮", Range(0,1)) = 0.25
        _Photo ("用照片纤维（B 通道）代替毛发点", Range(0,1)) = 0
        _SeasonSlot ("四季色板（0 无 1 草 2 叶）", Float) = 0
        _SnowAmount ("积雪", Range(0,1)) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
    #include "SijiSeason.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _Color;
        float4 _FuzzMap_ST;
        float _FuzzScale, _FuzzLen, _Density, _EdgeDensity, _Wrap, _Lift, _Photo, _SeasonSlot, _SnowAmount;
    CBUFFER_END
    TEXTURE2D(_FuzzMap); SAMPLER(sampler_FuzzMap);

    struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 ws : TEXCOORD1; float3 os : TEXCOORD2; float3 nos : TEXCOORD3; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

    V VertShell(A v, float layer)
    {
        V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 nos = normalize(v.normalOS);
        // 绒毛遮罩为 0 的地方不撑开；毛尖略微下垂（重力），看起来更软
        float3 p = v.positionOS.xyz + (nos * layer - float3(0, 0.25, 0) * layer * layer) * _FuzzLen * v.color.a;
        o.ws = TransformObjectToWorld(p);
        o.positionCS = TransformWorldToHClip(o.ws);
        o.n = TransformObjectToWorldNormal(nos);
        o.os = v.positionOS.xyz;    // 用未撑开的位置采样：每层同一根毛对得上
        o.nos = nos;
        o.color = half4(SRGBToLinear(v.color.rgb), v.color.a);
        return o;
    }

    float Hair(float3 p, float3 n)
    {
        float3 bw = pow(abs(n), 6); bw /= (bw.x + bw.y + bw.z + 1e-5);
        float4 ta = SAMPLE_TEXTURE2D(_FuzzMap, sampler_FuzzMap, p.zy);
        float4 tb = SAMPLE_TEXTURE2D(_FuzzMap, sampler_FuzzMap, p.xz);
        float4 tc = SAMPLE_TEXTURE2D(_FuzzMap, sampler_FuzzMap, p.xy);
        // 照片模式：只有最亮的那些纤维丝才“浮”在表面上（真实羊毛毡表面那层散乱的白绒）
        float a = lerp(ta.g, saturate((ta.b - 0.55) * 2.6), _Photo);
        float b = lerp(tb.g, saturate((tb.b - 0.55) * 2.6), _Photo);
        float c = lerp(tc.g, saturate((tc.b - 0.55) * 2.6), _Photo);
        return a * bw.x + b * bw.y + c * bw.z;
    }

    half4 FragShell(V i, float layer)
    {
        if (i.color.a < 0.5) discard;
        float3 n = normalize(i.n);
        float3 vd = normalize(GetWorldSpaceViewDir(i.ws));
        float ndv = saturate(dot(n, vd));
        // 两套错开的毛发点叠加（避免看出重复）
        float h = max(Hair(i.os * _FuzzScale, i.nos), Hair(i.os.yzx * _FuzzScale * 1.37 + 0.41, i.nos.yzx) * 0.85);
        float dens = lerp(_EdgeDensity, _Density, smoothstep(0.1, 0.7, ndv));
        // 这一层的门槛：越外层要求毛越长；密度把整体门槛往下压
        float thr = layer * 0.7 + (1 - dens) * 0.3;
        float aa = max(fwidth(h), 1e-3);
        float alpha = saturate((h - thr) / aa + 0.5);
        clip(alpha - 0.05);

        Light ml = GetMainLight(TransformWorldToShadowCoord(i.ws));
        half diff = saturate((dot(n, ml.direction) + _Wrap) / (1 + _Wrap));
        half3 amb = SampleSH(n);
        half3 base = _Color.rgb * i.color.rgb;
        if (_SeasonSlot > 0.5 || _SnowAmount > 0)
        {
            float edge; float4 w = SijiSeasonWeights(i.ws, edge);
            if (_SeasonSlot > 0.5) base = (_SeasonSlot < 1.5 ? SijiPalette(_SijiGrass, w) : SijiPalette(_SijiFoliage, w)) * i.color.rgb;
            float snow = smoothstep(0.2, 0.55, n.y) * w.w * _SnowAmount;     // 冬天：朝上的绒毛也是白的
            base = lerp(base, _SijiSnowColor.rgb, snow);
        }
        // 毛根暗（被遮挡）、毛尖亮（透光）
        half occ = lerp(0.88, 1.0 + _Lift, layer);
        half3 col = base * (ml.color * diff * lerp(1, ml.shadowAttenuation, 0.7) + amb) * occ;
        col += base * ml.color * pow(1 - ndv, 2) * 0.3 * layer;
        return half4(col, alpha);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest+10" }

        Pass
        {
            Name "FuzzInner"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back ZWrite On AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            V vert(A v) { return VertShell(v, 0.34); }
            half4 frag(V i) : SV_Target { return FragShell(i, 0.34); }
            ENDHLSL
        }

        Pass
        {
            Name "FuzzMid"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            V vert(A v) { return VertShell(v, 0.67); }
            half4 frag(V i) : SV_Target { return FragShell(i, 0.67); }
            ENDHLSL
        }

        Pass
        {
            Name "FuzzOuter"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite On AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            V vert(A v) { return VertShell(v, 1.0); }
            half4 frag(V i) : SV_Target { return FragShell(i, 1.0); }
            ENDHLSL
        }
    }
}
