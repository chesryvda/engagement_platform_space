// Condensation on the inside of the cockpit windows (GlassFog). A milky, see-through layer that grows from the lower
// edge of the glass upwards, with an uneven border and a fine grain. URP, works in VR (single-pass instanced).
Shader "EngagementPlatform/GlassFog"
{
    Properties
    {
        _Color ("Fog colour", Color) = (0.30, 0.34, 0.39, 1)
        _Thickest ("Thickest (alpha, per side of the glass)", Range(0, 1)) = 0.85
        _Bottom ("Lowest glass (ship height, m)", Float) = 1.9
        _Top ("Highest glass (ship height, m)", Float) = 2.58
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
                float _Thickest, _Bottom, _Top, _Amount;
            CBUFFER_END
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
                float height = saturate((i.p.y - _Bottom) / max(0.01, _Top - _Bottom));
                float uneven = Noise(i.p * 5.0) * 0.6 + Noise(i.p * 13.0 + 3.0) * 0.4 - 0.5;
                // 0..1 how far the fog has come at this height; the top only fogs up at the end.
                float fog = smoothstep(0.0, 1.0, _Amount * 2.0 - height * 0.95 + uneven * 0.45 * saturate(_Amount * 4.0));
                fog *= saturate(_Amount * 3.0);
                float grain = Noise(i.p * 160.0) * 0.6 + Noise(i.p * 70.0) * 0.4;
                fog *= lerp(0.88, 1.0, grain) * lerp(0.85, 1.0, saturate(uneven + 0.6));
                fog *= lerp(0.3, 1.0, _Amount * _Amount);               // thin at first, then thicker and thicker
                fog = lerp(fog, 1.0, smoothstep(0.8, 1.0, _Amount));    // no thin spots left once it is fully fogged up
                return half4(_Color.rgb * lerp(0.92, 1.06, grain), fog * _Thickest);
            }
            ENDHLSL
        }
    }
}
