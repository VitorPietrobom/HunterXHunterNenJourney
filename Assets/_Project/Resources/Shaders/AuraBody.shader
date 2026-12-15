// The aura's body: one big flame-shaped mass standing behind and around the hunter, the way the anime paints a strong
// Ren — a solid, saturated silhouette with a white-hot heart, crisp wavering edges and tongues licking upward. Drawn on
// a camera-facing quad set just behind the body, so the hunter stands in front of it and stays readable.
// UV: x across (0..1), y up from the feet (0) to the tips of the tongues (1).
Shader "HunterAwakening/AuraBody"
{
    Properties
    {
        _Color ("Aura colour", Color) = (1, 0.55, 0.15, 1)
        _Alpha ("Alpha", Float) = 0.8
        _Rise ("Rise speed", Float) = 1
        _Wild ("Tongues (0 calm .. 1 wild)", Float) = 0.6
        _Seed ("Seed", Float) = 0
        _Flicker ("Flicker", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "AuraBody"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Alpha, _Rise, _Wild, _Seed, _Flicker;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * vnoise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Rise + _Seed;
                float x = i.uv.x * 2.0 - 1.0;
                float y = i.uv.y;

                // Silhouette: full around the body, narrowing as it rises into tongues.
                float width = lerp(0.62, 0.95, smoothstep(0.0, 0.3, y)) * (1.0 - 0.55 * smoothstep(0.45, 1.0, y));
                // The edge wavers as the aura pours upward.
                float side = fbm(float2(x * 2.2 + _Seed, y * 2.6 - t * 1.1));
                float f = width - abs(x) + (side - 0.5) * (0.25 + 0.35 * _Wild) * (0.4 + y);
                // Tongues: the top is torn into rising flames, taller and sharper the wilder the aura.
                float tongues = fbm(float2(x * (2.5 + 2.0 * _Wild) + _Seed * 3.0, y * 0.9 - t * 1.4));
                float top = lerp(0.82, 0.5 + 0.7 * tongues, _Wild) - y;
                f = min(f, top * 1.2);

                float shape = smoothstep(0.0, 0.035, f) * smoothstep(0.0, 0.1, y);   // crisp edge, no cut at the feet
                float rim = shape * (1.0 - smoothstep(0.03, 0.11, f));               // the bright outline band
                float core = smoothstep(0.08, 0.55, f) * (1.0 - 0.6 * y);            // white-hot near the body's middle
                // Streaks flowing upward inside the mass.
                float flow = fbm(float2(x * 5.0 + _Seed, y * 2.0 - t * 2.2));

                float3 c = _Color.rgb * (0.75 + 0.5 * flow);
                c = lerp(c, float3(1.0, 0.97, 0.88), saturate(core * 0.55 + rim * 0.45));
                float flick = 1.0 - _Flicker * step(0.5, frac(sin(floor(_Time.y * 24.0)) * 999.0));
                float a = shape * (0.5 + 0.25 * flow + 0.25 * core + 0.3 * rim) * _Alpha * flick;
                return half4(c, saturate(a));
            }
            ENDHLSL
        }
    }
}
