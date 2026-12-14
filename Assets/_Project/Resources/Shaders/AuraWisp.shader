// Hunter x Hunter aura: pale, translucent, smoke-like (alpha-blended, not glowing like fire). Soft inside with a crisp,
// slightly brighter edge — the anime draws aura as flowing shapes with clean outlines. _Mode 0: round puffs that merge
// into an envelope around the body; _Mode 1: ribbons (particle trails) — the tendrils of Ren, tapering at both ends.
Shader "HunterAwakening/AuraWisp"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1
        _Mode ("Mode (0 puff, 1 ribbon)", Float) = 0
        _Edge ("Edge sharpness", Range(0.05, 0.6)) = 0.22
        _Rim ("Edge brightening", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "AuraWisp"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity, _Mode, _Edge, _Rim;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d, taper;
                if (_Mode < 0.5)
                {
                    d = length(i.uv * 2.0 - 1.0);   // distance from the puff's centre
                    taper = 1.0;
                }
                else
                {
                    d = abs(i.uv.y * 2.0 - 1.0);    // distance from the ribbon's spine
                    // Grow in at the head, thin and fade toward the tail: no straight cuts.
                    taper = smoothstep(0.0, 0.06, i.uv.x) * (1.0 - smoothstep(0.45, 1.0, i.uv.x));
                    d = saturate(d / max(0.15, 1.0 - 0.7 * i.uv.x));
                }
                float body = 1.0 - smoothstep(1.0 - _Edge, 1.0, d);    // crisp outline
                float density = lerp(0.55, 1.0, 1.0 - d);              // a little denser toward the middle
                float edge = smoothstep(1.0 - 2.2 * _Edge, 1.0 - 0.6 * _Edge, d) * body; // the bright rim band
                float a = i.color.a * body * density * taper;
                float3 c = i.color.rgb * _Intensity * (1.0 + _Rim * edge);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
