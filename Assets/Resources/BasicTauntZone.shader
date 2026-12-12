Shader "BullFighting/BasicTauntZone"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.uv = uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = length(input.uv * 2.0 - 1.0);
                float aa = max(fwidth(radius), 0.001);
                float edge = 1.0 - smoothstep(1.0 - aa, 1.0, radius);
                float rim = smoothstep(0.973 - aa, 0.973, radius);
                half3 red = lerp(half3(0.95, 0.003, 0.008), half3(1.0, 0.045, 0.02), rim);
                return half4(red, edge * (0.19 + 0.2 * radius * radius + 0.57 * rim));
            }
            ENDHLSL
        }
    }
}
