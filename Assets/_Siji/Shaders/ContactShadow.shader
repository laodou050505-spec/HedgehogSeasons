// 接触阴影：物体根部一块柔和的暗斑（乘法混合），让花草、石头、道具“长在”地上而不是摆在地上。
//   顶点：UV 是 -1~1 的方块坐标（中心 0），顶点色 alpha = 暗度。
//   季节装饰的阴影：_SeasonScale = 1 时按 _SeasonMask 跟着换季波纹慢慢淡入淡出（和装饰一起长出来）。
Shader "Siji/ContactShadow"
{
    Properties
    {
        _Tint ("暗部颜色", Color) = (0.42, 0.34, 0.27, 1)
        _Falloff ("边缘柔和", Range(0.5, 4)) = 1.1
        _SeasonMask ("出现的季节（春夏秋冬）", Vector) = (1,1,1,1)
        _SeasonScale ("随季节淡入淡出", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-50" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ContactShadow"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero
            ZWrite Off ZTest LEqual Cull Off
            Offset -2, -8
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SijiSeason.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; float _Falloff; float4 _SeasonMask; float _SeasonScale;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half a : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv; o.a = v.color.a;
                if (_SeasonScale > 0.5) { float edge; float sw = saturate(dot(SijiSeasonWeights(TransformObjectToWorld(v.positionOS.xyz), edge), _SeasonMask)); o.a *= sw * sw * (3 - 2 * sw); }
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv);
                float k = pow(saturate(1 - r), _Falloff) * i.a;
                return half4(lerp(half3(1, 1, 1), _Tint.rgb, k), 1);
            }
            ENDHLSL
        }
    }
}
