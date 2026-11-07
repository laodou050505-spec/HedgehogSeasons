// 柔和投影：浮岛投在地面 / 桌面上的影子（顶点 alpha 做柔边），也用来泛季节颜色光。
// MR 透视下地面是摄像头画面，乘法阴影看不见；这里用普通半透明混合，并把 alpha 写进缓冲（透视合成时这块就被压暗 / 染色）。
Shader "Siji/SoftShadow"
{
    Properties
    {
        _Color ("颜色（alpha = 浓度）", Color) = (0, 0, 0, 0.42)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "SoftShadow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return half4(_Color.rgb, i.color.a * _Color.a); }
            ENDHLSL
        }
    }
}
