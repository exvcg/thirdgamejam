Shader "Hidden/Bull/DashFocus"
{
    Properties { _Dimming ("Dimming", Range(0,1)) = 0.54 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Dimming;
            float4 _Focus; // Bull viewport position, aspect, strength

            half3 SceneColor(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 viewport = input.positionCS.xy * _ScreenSize.zw;
                #if UNITY_UV_STARTS_AT_TOP
                    viewport.y = 1.0 - viewport.y;
                #endif
                float2 aspect = float2(_Focus.z, 1);
                float distanceToBull = length((viewport - _Focus.xy) * aspect);
                float outside = smoothstep(0.065, 0.23, distanceToBull);
                float2 p = viewport * 2 - 1;
                float edge = smoothstep(0.52, 1.25, length(p)) * outside;
                float2 stepUV = (uv - 0.5) * (0.0034 * edge * _Focus.w);
                half3 c = SceneColor(uv);
                half3 a = SceneColor(uv - stepUV);
                half3 b = SceneColor(uv + stepUV);
                half3 blurred = (2*c + a + b + SceneColor(uv - 2*stepUV) + SceneColor(uv + 2*stepUV)) / 6;
                blurred.rb = lerp(blurred.rb, half2(a.r, b.b), 0.38);
                half3 color = lerp(blurred, Luminance(blurred).xxx, 0.35) * (1.0 - _Dimming);

                return half4(lerp(c, color, _Focus.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex OpponentVert
            #pragma fragment OpponentFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Focus;
            struct OpponentVaryings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            OpponentVaryings OpponentVert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                OpponentVaryings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 OpponentFrag(OpponentVaryings input) : SV_Target
            {
                half light = saturate(dot(normalize(input.normalWS), half3(-0.4, 0.8, -0.45)));
                return half4(lerp(half3(0.58, 0.001, 0.004), half3(1, 0.024, 0.016), light), _Focus.w);
            }
            ENDHLSL
        }
    }
}
