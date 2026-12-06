Shader "Dual Lift Rescue/Hotel"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                half3 color : COLOR;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.color = input.color.rgb;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half light = saturate(dot(normalize(input.normalWS), half3(-0.45, 0.74, -0.50)));
                half floorHeight = frac(max(0.0, input.positionWS.y) / 1.38);
                // A restrained contact shade ties the matte room walls to the slabs.
                half backWall = smoothstep(0.43, 0.72, input.positionWS.z)
                    * step(1.13, abs(input.positionWS.x)) * step(input.positionWS.y, 8.27);
                half ceilingShade = backWall * smoothstep(0.68, 0.96, floorHeight) * 0.18;
                return half4(input.color * half3(1.03, 1.0, 0.965) * (0.55 + 0.50 * light - ceilingShade), 1);
            }
            ENDHLSL
        }
    }
}
