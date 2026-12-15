// Soft halo around a background planet, on a quad (Unity's built-in Quad, UV 0..1) that PlanetSky turns to the ship.
// Purely additive (Blend One One) and computed from the distance to the quad's centre, so it can only brighten
// what is behind it. In space a planet has no real glow; this stands in for the slight bloom of the eye or a lens,
// so keep it subtle.
// URP, unlit, works with single-pass instanced VR.
Shader "EngagementPlatform/PlanetGlow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.92, 0.8, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0.15
        _Falloff ("Falloff (higher = tighter)", Range(1, 8)) = 3
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PlanetGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Falloff;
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
                // 0 in the centre, 1 at the quad's inscribed circle; fades to exactly 0 there.
                half r = saturate(length(i.uv - 0.5) * 2.0);
                half glow = pow(1.0h - r, _Falloff);
                return half4(_Color.rgb * glow * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
