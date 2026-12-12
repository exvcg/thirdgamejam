Shader "BullFighting/Shadow screen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Projected shadow", 2D) = "white" {}
        _Beat ("Light pulse", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;
            float _Beat;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                o.color = color;
                return o;
            }

            float Light(float2 uv)
            {
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 1).r;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // The shadows fan out and soften farther from the foot of the screen.
                float2 uv = i.uv;
                float height = saturate(uv.y - 0.16) * i.color.a * i.color.a;
                float2 projected = uv;
                projected.x -= (uv.x - 0.73) * height * 0.18;
                projected.y -= height * 0.045;
                float2 r = abs(_MainTex_TexelSize.xy) * (1.2 + 2.6 * height);
                float light = Light(projected) * 4;
                light += 2 * (Light(projected + float2(r.x, 0)) + Light(projected - float2(r.x, 0))
                          + Light(projected + float2(0, r.y)) + Light(projected - float2(0, r.y)));
                light += Light(projected + r) + Light(projected - r)
                       + Light(projected + float2(r.x, -r.y)) + Light(projected - float2(r.x, -r.y));
                light *= 0.0625;

                // Light passing through loosely folded fabric, with a dark hem beneath the actors.
                float2 p = (uv - float2(0.5, 0.51)) * float2(1.45, 1.76);
                float glow = saturate(1 - dot(p, p));
                float fold = uv.x * 38 + 0.45 * sin(uv.y * 3 + uv.x * 12);
                float fabric = 0.92 + 0.05 * sin(fold) + 0.025 * sin(2.3 * fold + 1.5);
                float grain = frac(52.982 * frac(dot(i.positionCS.xy, float2(0.06711, 0.00584))));
                float3 red = lerp(float3(0.051, 0.001, 0.004), float3(1.15, 0.056, 0.026), glow * glow);
                red *= fabric * (0.96 + 0.08 * grain) * (1 + 0.48 * _Beat);
                red *= lerp(0.14, 1, smoothstep(0.07, 0.18, uv.y));
                return half4(red * lerp(0.003, 1, light), i.color.a);
            }
            ENDHLSL
        }
    }
}
