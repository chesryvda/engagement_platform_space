// Saturn's rings on a flat quad (Unity's built-in Quad, UV 0..1). The ring shape is cut out with alpha by the
// distance from the quad's centre: inner edge of the C ring to outer edge of the A ring, with the darker
// Cassini Division in between. Radii are fractions of the outer edge (real ratios).
// Transparent and double sided; the opaque Saturn ball behind it hides the back half of the rings by depth.
// URP, unlit, works with single-pass instanced VR.
Shader "EngagementPlatform/PlanetRing"
{
    Properties
    {
        [Toggle] _UseTexture ("Use Texture", Float) = 0
        [NoScaleOffset] _RingMap ("Ring Strip (left = inner edge, right = outer edge, alpha = density)", 2D) = "white" {}
        _Color ("Colour", Color) = (0.85, 0.78, 0.62, 1)
        _Brightness ("Brightness", Range(0, 2)) = 0.8
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _InnerRadius ("Inner Radius (C ring)", Range(0, 1)) = 0.55
        _BRingStart ("B Ring Start", Range(0, 1)) = 0.67
        _CassiniStart ("Cassini Division Start", Range(0, 1)) = 0.83
        _CassiniEnd ("Cassini Division End", Range(0, 1)) = 0.88
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PlanetRing"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_RingMap);
            SAMPLER(sampler_RingMap);

            CBUFFER_START(UnityPerMaterial)
                half _UseTexture;
                half4 _Color;
                half _Brightness;
                half _Opacity;
                half _InnerRadius;
                half _BRingStart;
                half _CassiniStart;
                half _CassiniEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv - 0.5) * 2.0;
                float aa = fwidth(r) * 1.5;

                // Inside the outer edge and outside the inner edge, soft by one pixel.
                half ring = smoothstep(_InnerRadius - aa, _InnerRadius + aa, r) * (1.0 - smoothstep(1.0 - aa, 1.0, r));
                // C ring is faint, B ring is the densest, A ring in between.
                half density = r < _BRingStart ? 0.35h : (r < _CassiniStart ? 1.0h : 0.75h);
                // Cassini Division: a dark gap, widened to at least ~1 pixel so it does not flicker.
                half gapHalf = max((_CassiniEnd - _CassiniStart) * 0.5, aa);
                half gapCentre = (_CassiniStart + _CassiniEnd) * 0.5;
                half gap = 1.0h - 0.8h * (1.0 - smoothstep(gapHalf - aa, gapHalf + aa, abs(r - gapCentre)));

                half alpha = ring * density * gap * _Opacity;
                half3 color = _Color.rgb;

                // Real ring strip: sampled along the radius from the inner to the outer edge, tinted by Colour
                // (the strip itself is nearly grey).
                if (_UseTexture > 0.5h)
                {
                    float u = saturate((r - _InnerRadius) / (1.0 - _InnerRadius));
                    half4 strip = SAMPLE_TEXTURE2D(_RingMap, sampler_RingMap, float2(u, 0.5));
                    color = strip.rgb * _Color.rgb;
                    alpha = ring * strip.a * _Opacity;
                }
                return half4(color * _Brightness, alpha);
            }
            ENDHLSL
        }
    }
}
