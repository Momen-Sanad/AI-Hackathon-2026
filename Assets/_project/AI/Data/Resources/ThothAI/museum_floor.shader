// The dark, polished floor of the museum: a picture from under the floor, a little blurred, and thin joints between the tiles.
Shader "Thoth/Museum Floor"
{
    Properties
    {
        _Mirror ("Picture from under the floor", 2D) = "black" {}
        _Tint ("Colour", Color) = (0.040, 0.040, 0.072, 1)
        _Pool ("Light around the stone", Color) = (0.10, 0.085, 0.075, 1)
        _Middle ("Middle of the light", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Mirror);
        SAMPLER(sampler_Mirror);
        CBUFFER_START(UnityPerMaterial)
            float4 _Mirror_ST;
            half4 _Tint;
            half4 _Pool;
            float4 _Middle;
        CBUFFER_END
        struct Input { float4 position : POSITION; };
        struct Point { float4 position : SV_POSITION; float3 world : TEXCOORD0; float4 screen : TEXCOORD1; };
        Point Place(Input input)
        {
            Point output;
            output.world = TransformObjectToWorld(input.position.xyz);
            output.position = TransformWorldToHClip(output.world);
            output.screen = ComputeScreenPos(output.position);
            return output;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Shade
            half4 Shade(Point input) : SV_Target
            {
                float2 at = input.screen.xy / input.screen.w;
                at.y = 1 - at.y;
                half3 mirror = 0;
                half weight = 0;
                for (int y = -3; y <= 3; y++)
                for (int x = -1; x <= 1; x++)
                {
                    half share = 1.0 / (1 + abs(x) + 0.5 * abs(y));
                    mirror += share * SAMPLE_TEXTURE2D_LOD(_Mirror, sampler_Mirror, at + float2(x * 0.0022, y * 0.0085), 0).rgb;
                    weight += share;
                }
                mirror /= weight;
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                half shine = 0.16 + 0.50 * pow(1 - saturate(view.y), 4);
                float2 from = input.world.xz - _Middle.xz;
                half pool = exp(-dot(from, from) / 7.0);
                float2 tile = abs(frac(input.world.xz / 2.4) - 0.5) * 2.4;
                half joint = smoothstep(0.012, 0.022, min(1.2 - tile.x, 1.2 - tile.y));
                half3 colour = (_Tint.rgb + _Pool.rgb * pool) * lerp(0.35, 1, joint) + mirror * shine * lerp(0.6, 1, joint);
                return half4(colour, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Depth
            half Depth(Point input) : SV_Target { return input.position.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Normal
            half4 Normal(Point input) : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
}
