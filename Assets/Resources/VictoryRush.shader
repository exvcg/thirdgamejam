Shader "BullFighting/Victory rush"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Travel ("Charge progress", Range(0,1)) = 0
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

            float _Travel;
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.p = uv * 2 - 1;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Taper the speed lines toward the lens. Driving them by distance
                // locks them to the same freeze frame as the horns and flying sand.
                float radius = length(i.p);
                float sector = atan2(i.p.y, i.p.x) * (144 / TWO_PI);
                float seed = frac(52.982 * frac(floor(sector) * 0.06711));
                float pulse = 0.5 + 0.5 * sin(23 * seed - 30 * _Travel);
                float reach = smoothstep(0.54 + 0.35 * seed + 0.14 * pulse, 1.35, radius);
                float dist = abs(frac(sector) - (0.24 + 0.52 * seed));
                float ray = 1 - smoothstep(0, 0.025 + 0.18 * reach, dist);
                float rim = smoothstep(0.45, 1.22, radius);
                float ink = ray * reach * (0.35 + 0.65 * pulse);
                half3 color = lerp(half3(0.035, 0.005, 0.01), half3(1, 0.71, 0.32), ink);
                return half4(color, saturate(0.69 * rim + ink) * smoothstep(0.04, 0.94, _Travel));
            }
            ENDHLSL
        }
    }
}
