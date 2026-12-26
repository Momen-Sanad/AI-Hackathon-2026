Shader "Egyptian Village/Alluvial Ground"
{
    Properties
    {
        _Sand ("Sand", 2D) = "white" {}
        _Dirt ("Packed earth", 2D) = "white" {}
        _Loam ("Loam", 2D) = "white" {}
        _Mud ("Mud", 2D) = "white" {}
        _Furrows ("Furrows", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Sand); SAMPLER(sampler_Sand);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_Loam); SAMPLER(sampler_Loam);
            TEXTURE2D(_Mud); SAMPLER(sampler_Mud);
            TEXTURE2D(_Furrows); SAMPLER(sampler_Furrows);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 layers : COLOR;
                half2 shade : TEXCOORD0;
                half2 floodplain : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 layers : TEXCOORD2;
                half3 shadeFog : TEXCOORD3;
                half2 floodplain : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(input.normalOS);
                o.layers = input.layers;
                o.floodplain = input.floodplain;
                o.shadeFog = half3(input.shade, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                half3 sand = SAMPLE_TEXTURE2D(_Sand, sampler_Sand, p * 0.16).rgb;
                half3 dirt = SAMPLE_TEXTURE2D(_Dirt, sampler_Dirt, p * 0.22).rgb;
                half3 loam = SAMPLE_TEXTURE2D(_Loam, sampler_Loam, p * 0.19).rgb;
                half3 mud = SAMPLE_TEXTURE2D(_Mud, sampler_Mud, p * 0.23).rgb;
                half3 rows = SAMPLE_TEXTURE2D(_Furrows, sampler_Furrows, p.yx * 0.24).rgb;
                half variation = (sand.g - 0.16h) * 0.65h + (dirt.r - 0.18h) * 0.55h;
                half4 coverage = saturate(i.layers + variation * i.layers * (1 - i.layers) * 5);
                half3 base = half3(0.552, 0.329, 0.172) * (1 + (sand - 0.16h) * 0.21h * i.shadeFog.y);
                base = lerp(base, dirt * 0.45h + half3(0.24,0.12,0.048), coverage.x);
                half3 fertile = loam * 0.66h + half3(0.095,0.052,0.025);
                fertile *= lerp(half3(1,1,1), half3(0.68,1.14,0.61), i.floodplain.y);
                base = lerp(base, fertile, coverage.y);
                base = lerp(base, rows * 0.75h + half3(0.07,0.034,0.018), coverage.z);
                base = lerp(base, mud * 0.52h + half3(0.052,0.029,0.018), coverage.w);
                half road = saturate(i.floodplain.x + variation * 0.42h);
                half3 packed = dirt * 0.52h + half3(0.255,0.122,0.046);
                base = lerp(base, packed, road * 0.92h);
                base *= 1 - 0.18h * (1 - abs(road * 2 - 1));
                half3 n = normalize(i.normal);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 lit = SampleSH(n) + light.color * saturate(dot(n,light.direction)) * light.shadowAttenuation;
                half3 h = normalize(light.direction + GetWorldSpaceNormalizeViewDir(i.world));
                half shine = pow(saturate(dot(n,h)), 24) * 0.09h * coverage.w * (1-road) * light.shadowAttenuation;
                return half4(MixFog(base * lit * i.shadeFog.x + light.color * shine, i.shadeFog.z), 1);
            }
            ENDHLSL
        }
    }
}
