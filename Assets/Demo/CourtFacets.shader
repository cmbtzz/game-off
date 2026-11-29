Shader "Projection Demo/Architectural Ink"
{
    Properties
    {
        _BaseColor ("Paper", Color) = (1,1,1,1)
        _StrokeColor ("Ink", Color) = (0.08,0.08,0.08,1)
        _StrokeWidth ("Stroke width in pixels", Range(0,3)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _StrokeColor;
                float _StrokeWidth;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 barycentric : TEXCOORD0;
                float3 opposite0 : TEXCOORD1;
                float3 opposite1 : TEXCOORD2;
                float3 opposite2 : TEXCOORD3;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 barycentric : TEXCOORD0;
                float3 edgeFacing : TEXCOORD1;
            };

            // A zero neighbor marks a crease or an open boundary. For smooth
            // surfaces draw only where the adjacent triangle turns away.
            float EdgeFacing(float3 neighbor, float3 viewDirection)
            {
                if (dot(neighbor, neighbor) < 0.5) return 1.0;
                return -dot(TransformObjectToWorldNormal(neighbor), viewDirection);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                float3 sight = GetWorldSpaceNormalizeViewDir(world);
                output.positionCS = TransformWorldToHClip(world);
                output.barycentric = input.barycentric;
                output.edgeFacing = float3(EdgeFacing(input.opposite0, sight),
                    EdgeFacing(input.opposite1, sight), EdgeFacing(input.opposite2, sight));
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 dx = ddx(input.barycentric), dy = ddy(input.barycentric);
                float3 pixels = input.barycentric / max(sqrt(dx * dx + dy * dy), 0.000001);
                float3 coverage = saturate(_StrokeWidth + 0.5 - pixels) * step(0.0, input.edgeFacing);
                float amount = max(coverage.x, max(coverage.y, coverage.z));
                return half4(lerp(_BaseColor.rgb, _StrokeColor.rgb, amount), 1);
            }
            ENDHLSL
        }
    }
}
