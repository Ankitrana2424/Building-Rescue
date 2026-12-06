Shader "Dual Lift Rescue/Hotel Courtyard"
{
    Properties
    {
        _Portrait ("Portrait courtyard", 2D) = "white" {}
        _Landscape ("Landscape courtyard", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Background" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Portrait);
            SAMPLER(sampler_Portrait);
            TEXTURE2D(_Landscape);
            SAMPLER(sampler_Landscape);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float2 clip = input.positionOS.xy * 2.0;
                output.positionCS = float4(clip.x, clip.y * _ProjectionParams.x, UNITY_RAW_FAR_CLIP_VALUE, 1);
                output.uv = clip * 0.5 + 0.5;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 uv = input.uv;
                // Keep the sidewalk at the same height when the viewport changes shape.
                if (aspect < 1)
                {
                    uv.x = (uv.x - 0.5) * min(1.0, aspect / (9.0 / 16.0)) + 0.5;
                    return SAMPLE_TEXTURE2D(_Portrait, sampler_Portrait, uv);
                }
                uv.x = (uv.x - 0.5) * min(1.0, aspect / (16.0 / 9.0)) + 0.5;
                return SAMPLE_TEXTURE2D(_Landscape, sampler_Landscape, uv);
            }
            ENDHLSL
        }
    }
}
