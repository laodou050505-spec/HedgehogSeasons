// 毛毡水：参考概念图——蓝色毛毡上一缕缕白色羊毛，顺着水流方向（UV.y）慢慢流动；冬天变成浅蓝的冰面（亮一点、有高光、不流动）。
Shader "Siji/FeltWater"
{
    Properties
    {
        _Color ("水色", Color) = (0.32,0.6,0.88,1)
        _Deep ("深处", Color) = (0.2,0.42,0.75,1)
        _SelfLit ("自发亮（竖直水帘在崖影里也不发灰）", Range(0,1)) = 0
        _Streak ("白色水纹", Color) = (0.93,0.96,1,1)
        _IceColor ("冰色", Color) = (0.82,0.93,0.98,1)
        _FiberMap ("纤维", 2D) = "bump" {}
        _FiberScale ("纤维密度（每米）", Float) = 40
        _Flow ("流速", Float) = 0.35
        _Ice ("冰（0 水 1 冰）", Range(0,1)) = 0
        _Alpha ("不透明度", Range(0,1)) = 0.92
        _StreakScale ("水纹疏密", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            // 分离 Alpha 混合：避免半透明水面拉低 Framebuffer Alpha 导致 MR 透视穿帮
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Deep, _Streak, _IceColor; half _SelfLit;
                float _FiberScale, _Flow, _Ice, _Alpha, _StreakScale;
            CBUFFER_END
            TEXTURE2D(_FiberMap); SAMPLER(sampler_FiberMap);
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.n);
                float t = _Time.y * _Flow * (1 - _Ice);
                // 羊毛纤维（世界空间俯视采样）
                float h = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, i.ws.xz * _FiberScale).b;
                // 白色水纹：沿流向拉长的纤维（UV.y 是流向），两层错开速度
                float2 su = float2(i.uv.x * 3.0, i.uv.y * 1.2 - t) * _StreakScale;
                // 拉得很长的少量白毛线（不是满屏碎点）：低频采样 + 高阈值
                float s1 = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, su * float2(0.45, 0.12)).b;
                float s2 = SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, su * float2(0.3, 0.08) + float2(0.37, -t * 0.25)).b;
                float streak = smoothstep(0.86, 0.97, max(s1, s2 * 0.97));
                float edge = abs(i.uv.x - 0.5) * 2;      // 0 中间 1 两岸
                half3 water = lerp(_Deep.rgb, _Color.rgb, edge * 0.6 + h * 0.4);
                water = lerp(water, _Streak.rgb, streak * 0.85);
                // 冰：中间深一点的蓝、靠岸浅，冻住的白纹 + 几道裂纹
                half3 ice = lerp(_IceColor.rgb * 0.82, _IceColor.rgb * 1.08, edge) * (0.9 + 0.16 * h);
                float crack = smoothstep(0.92, 0.985, SAMPLE_TEXTURE2D(_FiberMap, sampler_FiberMap, i.uv * float2(1.3, 0.7) + 0.21).b);
                ice = lerp(ice, half3(0.97, 0.99, 1), crack * 0.7);
                ice = lerp(ice, half3(1,1,1), smoothstep(0.8, 0.95, s1) * 0.5);   // 冰面里冻住的白纹
                half3 baseC = lerp(water, ice, _Ice);
                Light ml = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half diff = saturate((dot(n, ml.direction) + 0.5) / 1.5);
                half3 col = baseC * (ml.color * diff * lerp(1, ml.shadowAttenuation, 0.6) + SampleSH(n));
                col = lerp(col, baseC * 1.05, _SelfLit);
                // 高光：水是湿亮的、冰更亮
                float3 vd = normalize(GetWorldSpaceViewDir(i.ws));
                float3 hv = normalize(ml.direction + vd);
                float spec = pow(saturate(dot(n, hv)), lerp(60, 120, _Ice)) * lerp(0.35, 0.7, _Ice);
                col += spec * ml.color * ml.shadowAttenuation;
                return half4(col, lerp(_Alpha, 0.97, _Ice));
            }
            ENDHLSL
        }
    }
}
