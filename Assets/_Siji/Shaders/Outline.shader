// 毛毡描边（反向外壳）：把网格沿法线往外鼓一圈、只画背面，得到一道柔和的描边。
//   作为第二个材质挂在渲染器上（同一份网格再画一遍）。用途：
//   · 浆果：奶油色描边，在草地上一眼就能看见
//   · 交互点（能捏 / 能扇的东西）：淡淡的暖色描边，眼睛看过去时（_Hover）变粗变亮
//   · 爬藤：深绿色描边，在岩壁上把藤的轮廓勾出来
//   宽度按离头显的距离略微放大，远处也看得清；跟着毛毡材质一样支持季节缩放（UV2 枢轴）和 _Grow。
Shader "Siji/Outline"
{
    Properties
    {
        _OutlineColor ("描边颜色", Color) = (1, 0.95, 0.82, 1)
        _OutlineWidth ("描边宽度（米）", Float) = 0.001
        _Hover ("悬停（0~1）", Range(0, 1)) = 0
        _HoverColor ("悬停颜色", Color) = (1, 0.88, 0.45, 1)
        _SeasonMask ("出现的季节（春夏秋冬）", Vector) = (1,1,1,1)
        _SeasonScale ("随季节缩放", Float) = 0
        _Grow ("长出程度", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SijiSeason.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor, _HoverColor; float _OutlineWidth, _Hover; float4 _SeasonMask; float _SeasonScale, _Grow;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 pivot : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            float3 Scale(float3 posOS, float3 pivotOS)
            {
                if (_SeasonScale < 0.5 && _Grow > 0.999) return posOS;
                float3 pws = TransformObjectToWorld(pivotOS);
                float s = _SeasonScale > 0.5 ? SijiDecorGrow(pws, _SeasonMask) : 1;
                if (_Grow < 0.999)
                {
                    float g = saturate((_Grow - SijiHash31(floor(pws * 400)) * 0.5) / 0.5);
                    s *= g * g * (3 - 2 * g) + 0.14 * sin(g * 3.14159);
                }
                return pivotOS + (posOS - pivotOS) * max(s, 1e-4);
            }

            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = Scale(v.positionOS.xyz, v.pivot);
                float3 ws = TransformObjectToWorld(p);
                float3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                float dist = distance(ws, GetCameraPositionWS());
                float w = _OutlineWidth * clamp(dist / 0.6, 0.7, 2.2) * (1 + _Hover * 0.8);
                // 缩回去的装饰不要留一圈描边
                float3 pp = TransformObjectToWorld(v.pivot);
                w *= saturate(distance(ws, pp) * 400);
                o.positionCS = TransformWorldToHClip(ws + n * w);
                return o;
            }
            half4 frag(V i) : SV_Target { return lerp(_OutlineColor, _HoverColor, _Hover); }
            ENDHLSL
        }
    }
}
