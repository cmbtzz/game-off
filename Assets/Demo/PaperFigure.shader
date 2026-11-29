Shader "Projection Demo/Porcelain Paper"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _ZWrite ("Depth write", Float) = 1
        _FigureVisibility ("Visibility", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Cull [_Cull]
            ZWrite [_ZWrite]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _FIGURE_OUTLINE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _FigureVisibility;
            CBUFFER_END

            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                half4 paper : COLOR;
                float2 stroke : TEXCOORD0;
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                half3 normal : TEXCOORD0;
                half tone : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(input.position);
                o.normal = TransformObjectToWorldNormal(input.normal);
                #if defined(_FIGURE_OUTLINE)
                    float4 projected = mul(UNITY_MATRIX_VP, float4(o.normal, 0));
                    float2 size = _ScaledScreenParams.xy;
                    float2 delta = (projected.xy - projected.w * o.clip.xy / o.clip.w) * size;
                    float2 unit = delta * rsqrt(max(dot(delta, delta), 1e-8));
                    o.clip.xy += unit * (2.0 * input.stroke.x / size) * o.clip.w;
                    o.tone = input.stroke.y;
                #else
                    o.tone = input.paper.r;
                #endif
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                // Shared screen-space coverage keeps the opaque fill and outline together.
                if (_FigureVisibility < 1)
                    clip(_FigureVisibility - InterleavedGradientNoise(input.clip.xy, 0) - 0.00001);
                #if defined(_FIGURE_OUTLINE)
                    half value = 0.20h, alpha = input.tone;
                #else
                    half lit = dot(normalize(input.normal), half3(-0.48h, 0.72h, -0.50h));
                    half light = smoothstep(-0.85h, 0.60h, lit);
                    half value = input.tone * lerp(0.815h, 1.0h, light);
                    half alpha = 1.0h;
                #endif
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    return half4(SRGBToLinear(value.xxx), alpha);
                #else
                    return half4(value.xxx, alpha);
                #endif
            }
            ENDHLSL
        }
    }
}
