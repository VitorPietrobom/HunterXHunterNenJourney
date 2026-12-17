// The aura as one soft shape around the hunter's silhouette (see AuraSilhouette.cs): the body's mask is blurred
// outward (pass 0 across, pass 1 up and down, biased upward so the aura rises off the head and shoulders), then
// pass 2 draws it around the body — never over it — with a slowly wavering, rising edge and a paler heart.
Shader "Hidden/HunterAwakening/AuraSilhouette"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        float2 _AuraRadius;      // blur reach in UV (x, y)
        float _AuraTime, _AuraOpacity;
        float _AuraRise;         // 1+: a huge aura towers upward instead of swelling into a blob around the body
        TEXTURE2D_X(_AuraMask);

        #define TAPS 32

        // The field is the body grown outward, not blurred: each pixel takes the strongest body sample within reach,
        // fading with distance (a dilation). A blur averages the thin body away as it widens, so a big aura used to
        // shrink into a dim blob around the waist; grown, the shape keeps the hunter's outline at any size.
        float4 Strongest(float4 best, float4 s, float x)
        {
            float f = saturate(1.0 - abs(x));
            f = f * f * (3.0 - 2.0 * f); // a soft falloff instead of a cone's crease
            return s.a * f > best.a ? s * f : best;
        }

        float4 FragBlurX(Varyings i) : SV_Target
        {
            float4 best = 0;
            for (int k = -TAPS; k <= TAPS; k++)
            {
                float x = k / (float)TAPS;
                best = Strongest(best, SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord + float2(x * _AuraRadius.x, 0)), x);
            }
            return best;
        }

        float4 FragBlurY(Varyings i) : SV_Target
        {
            float4 best = 0;
            for (int k = -TAPS; k <= TAPS; k++)
            {
                float x = k / (float)TAPS;
                // Reach further up than down: a pixel above the head gathers from the body below it, so the aura rises.
                float reach = x > 0 ? 1.8 * max(_AuraRise, 1.0) : 0.55;
                best = Strongest(best, SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord - float2(0, x * reach * _AuraRadius.y)), x);
            }
            return best;
        }

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
        }
        float Fbm(float2 p) { return 0.55 * Noise(p) + 0.3 * Noise(p * 2.07 + 13.1) + 0.15 * Noise(p * 4.13 + 7.7); }

        float4 FragComposite(Varyings i) : SV_Target
        {
            float2 uv = i.texcoord;
            // Noise in units of the aura's own size, scrolling upward.
            float2 p = uv / max(_AuraRadius.y, 1e-3) * float2(_AuraRadius.y / max(_AuraRadius.x, 1e-3), 1) * 0.9;
            float n1 = Fbm(p * float2(1.0, 0.55) + float2(0, -_AuraTime * 1.1));
            float n2 = Fbm(p * float2(1.3, 0.6) + float2(5.2, -_AuraTime * 1.5));
            // The edge wavers and drifts upward (sampling a little below and to the side).
            float2 warp = float2(n1 - 0.5, -abs(n2 - 0.35) * max(_AuraRise, 1.0)) * _AuraRadius * 0.45;
            float4 field = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + warp);
            float body = SAMPLE_TEXTURE2D_X(_AuraMask, sampler_LinearClamp, uv).a;

            float a = smoothstep(0.05, 0.1, field.a + (n1 - 0.5) * 0.06);
            // A slightly brighter band just inside the edge: the anime's clean aura outline.
            float rim = a * (1.0 - smoothstep(0.1, 0.2, field.a));
            float heart = smoothstep(0.2, 0.6, field.a);
            float3 color = field.rgb / max(field.a, 1e-4);
            color = lerp(color, float3(1, 1, 1), heart * 0.4 + rim * 0.25);
            a *= 0.7 + 0.3 * rim;
            // Over the body itself only a faint veil: the hunter stays fully readable.
            a *= (1.0 - 0.85 * saturate(body * 4.0)) * _AuraOpacity;
            return float4(color, saturate(a));
        }
        ENDHLSL

        Pass { Name "BlurX" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurX
            ENDHLSL }
        Pass { Name "BlurY" HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBlurY
            ENDHLSL }
        Pass { Name "Composite" Blend SrcAlpha OneMinusSrcAlpha HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite
            ENDHLSL }
    }
}
