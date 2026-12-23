// Walls, ceilings and mouldings of the life-size museum: matte, lit per vertex by the sun and the ambient light, with
// the soft contact shadows (occlusion) that the procedural meshes store in TEXCOORD3.x (0 = open, 1 = fully occluded;
// a mesh without that channel reads 0). A one-step dither hides the bands of the slow gradients. No texture, no shadow map, no keyword: cheap on Quest, nothing to strip.
Shader "Museum/Architecture"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.95, 0.91, 0.82, 1)
        _OcclusionColor ("Colour multiplier when fully occluded", Color) = (0.45, 0.36, 0.28, 1)
        _Bounce ("Extra even light (daylight bounced in the room)", Color) = (0, 0, 0, 1)
        _Glow ("Own light (skylight glass)", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Back
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _OcclusionColor, _Bounce, _Glow;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 occlusion : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 light : TEXCOORD0;
                half occlusion : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                Light sun = GetMainLight();
                o.light = _BaseColor.rgb * (SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) + _Bounce.rgb) + _Glow.rgb;
                o.occlusion = v.occlusion.x;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 c = i.light * lerp(half3(1, 1, 1), _OcclusionColor.rgb, saturate(i.occlusion));
                // about one 8-bit step, in linear space (steps widen with brightness)
                half noise = frac(52.9829189 * frac(dot(floor(i.positionCS.xy), float2(0.06711056, 0.00583715)))) - 0.5;
                return half4(c + noise * 0.0085 * sqrt(c), 1);
            }
            ENDHLSL
        }
    }
}
