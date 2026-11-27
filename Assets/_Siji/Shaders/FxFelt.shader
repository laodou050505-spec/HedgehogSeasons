// 季节飘落物（花瓣 / 萤火 / 落叶 / 雪花）：GPU 实例化，一次画几十上百片；每片颜色、发光走实例数组。
// 简单的毛毡感光照：光固定从上方偏前打来 + 包裹光 + 一点边缘亮，不吃场景灯光（飘在真实房间里，颜色要稳定）。
Shader "Siji/FxFelt"
{
    Properties
    {
        _Color ("颜色", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "FxFelt"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(half4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 nW : TEXCOORD0; float3 pW : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pW = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.pW);
                o.nW = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }
            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 c = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float3 n = normalize(i.nW) * (front ? 1 : -1);
                float3 l = normalize(float3(0.25, 0.9, 0.35));
                half wrap = saturate((dot(n, l) + 0.6) / 1.6);
                float3 v = normalize(GetCameraPositionWS() - i.pW);
                half rim = pow(1 - saturate(abs(dot(n, v))), 3) * 0.35;
                // c.a > 1 视为发光（萤火）：不受光照、直接亮
                half3 col = c.a > 1.01 ? c.rgb * c.a : c.rgb * (0.75 + 0.55 * wrap) + rim * c.rgb;   // 飘在真实房间里：亮一点才显眼
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
