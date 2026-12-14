// Condensation on the inside of the cockpit windows (GlassFog). A fresh patch with every breath in front of the face,
// and fog that stays behind and spreads out from there, with an uneven border and a fine grain of tiny droplets.
// Clear around the holes in the glass. URP, works in VR (single-pass instanced).
Shader "EngagementPlatform/GlassFog"
{
    Properties
    {
        _Color ("Fog colour", Color) = (0.30, 0.34, 0.39, 1)
        _Thickest ("Thickest (alpha, per side of the glass)", Range(0, 1)) = 0.85
        _Amount ("Amount (set by GlassFog)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off ZTest LEqual Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Thickest, _Amount;
            CBUFFER_END
            float _Breath;      // the patch of the breath of this moment
            float3 _Mouth;      // ship space
            float4 _Holes[8];
            float _HoleCount;
            float4x4 _ToShip; // from the mesh to the ship, so the pattern stays put on the glass

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.p = mul(_ToShip, float4(v.positionOS.xyz, 1.0)).xyz;
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // How far this spot is from where the breath lands: the glass straight ahead first, the sides and top later.
                float3 dir = normalize(i.p - _Mouth);
                float away = acos(clamp(dot(dir, normalize(float3(0.0, 0.16, 1.0))), -1.0, 1.0));
                float uneven = Noise(i.p * 5.0) * 0.6 + Noise(i.p * 13.0 + 3.0) * 0.4 - 0.5;
                float edge = away + uneven * 0.35;

                // What stayed behind from all the breaths so far: spreads out and gets thicker.
                float fog = smoothstep(0.0, 0.45, _Amount * 2.3 - edge) * saturate(_Amount * 5.0);
                fog *= lerp(0.45, 1.0, _Amount * _Amount);
                fog = lerp(fog, 1.0, smoothstep(0.8, 1.0, _Amount)); // no thin spots left once it is fully fogged up
                // The breath of this moment: a soft round patch that grows while breathing out and dries up again.
                float size = 0.30 + 0.30 * _Breath;
                float patch = saturate(_Breath * 1.1) * 0.75 * smoothstep(size, size * 0.45, edge);
                fog = 1.0 - (1.0 - fog) * (1.0 - patch);

                // Tiny droplets: a fine grain, coarser where it is wet.
                float grain = Noise(i.p * 230.0) * 0.55 + Noise(i.p * 90.0) * 0.45;
                fog *= lerp(0.80, 1.0, grain);

                // The air rushes out through the holes and takes the moisture along.
                for (int h = 0; h < (int)_HoleCount; h++)
                    fog *= smoothstep(0.007, 0.045, distance(i.p, _Holes[h].xyz) + uneven * 0.02);

                // Fresh droplets scatter more light, so the breath of this moment is a bit whiter.
                return half4(_Color.rgb * lerp(0.92, 1.06, grain) * (1.0 + 0.45 * patch), fog * _Thickest);
            }
            ENDHLSL
        }
    }
}
