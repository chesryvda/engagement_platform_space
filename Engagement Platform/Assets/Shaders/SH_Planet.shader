// Background planet (Venus, Mars, Jupiter, Saturn). With Use Texture on, the surface is a real equirectangular
// map. Without it, the surface is two colours mixed by latitude bands (Jupiter, Saturn) and a few soft blotches
// (Mars), which is enough at the few pixels a planet covers in the headset.
// Lighting does not use the scene's sun light but its own _LightDir. From near the Earth the outer planets are
// always almost fully lit (Jupiter is never less than ~99 % lit), while a Unity directional light would give a
// planet that is 90 degrees from the sun a half-lit disc. PlanetSky → Place Planets sets _LightDir per planet from a phase angle.
// URP, unlit, works with single-pass instanced VR.
Shader "EngagementPlatform/Planet"
{
    Properties
    {
        [Toggle] _UseTexture ("Use Texture", Float) = 0
        [NoScaleOffset] _BaseMap ("Surface Map (equirectangular)", 2D) = "white" {}
        _MipBias ("Sharpness (mip bias, negative = sharper)", Range(-3, 0)) = -1.5
        _ColorA ("Colour A", Color) = (0.9, 0.85, 0.75, 1)
        _ColorB ("Colour B", Color) = (0.7, 0.55, 0.4, 1)
        _BandCount ("Band Count", Range(0, 12)) = 0
        _BandStrength ("Band Strength", Range(0, 1)) = 0
        _BlotchStrength ("Blotch Strength", Range(0, 1)) = 0
        _LightDir ("Direction To Light (world)", Vector) = (0, 0, -1, 0)
        _Brightness ("Brightness", Range(0, 2)) = 1
        // Linear value: even 0.01 shows as ~10 % grey on screen. Real night sides are black.
        _NightSide ("Night Side Brightness", Range(0, 0.2)) = 0
        _LimbDarkening ("Limb Darkening", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Planet"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half _UseTexture;
                half _MipBias;
                half4 _ColorA;
                half4 _ColorB;
                half _BandCount;
                half _BandStrength;
                half _BlotchStrength;
                float4 _LightDir;
                half _Brightness;
                half _NightSide;
                half _LimbDarkening;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionOS = normalize(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 p = i.positionOS;

                // Latitude bands, slightly wavy so they do not look ruled.
                float wave = sin(p.x * 9.0 + p.z * 5.0) * 0.04;
                float band = sin((p.y + wave) * _BandCount * PI) * 0.5 + 0.5;
                // Soft blotches (dark regions on Mars).
                float blotch = saturate(sin(p.x * 5.3 + 1.7) * sin(p.y * 4.1 + 0.4) * sin(p.z * 6.7 + 2.9) * 2.0 + 0.5);
                half mixAmount = saturate(band * _BandStrength + blotch * _BlotchStrength);
                half3 albedo = lerp(_ColorA.rgb, _ColorB.rgb, mixAmount);
                // Real surface map. Unity's sphere UVs are equirectangular, like the maps.
                // A planet is only ~20 pixels wide, so the GPU picks a tiny, blurry mip level. The negative bias
                // picks a sharper one; at this size that gives crisp bands without visible shimmer.
                if (_UseTexture > 0.5h)
                    albedo = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, _MipBias).rgb;

                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 l = normalize(_LightDir.xyz);

                // Slightly soft terminator: a hard edge flickers at a few pixels wide.
                half lit = smoothstep(-0.08, 0.2, dot(n, l));
                half limb = lerp(1.0h, pow(saturate(dot(n, v)), 0.4h), _LimbDarkening);
                half3 color = albedo * _Brightness * limb * max(lit, _NightSide);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
