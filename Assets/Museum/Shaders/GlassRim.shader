// Clear glass seen by its silhouette only (the octonaut's helmet): white where the surface turns away from the viewer,
// nothing in the middle. _BaseColor so that Tint can colour it. Single-pass instanced stereo ready (Quest).
Shader "Museum/GlassRim"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 0.9)
        _Falloff ("Falloff", Range(0.5, 8)) = 3
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Back
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _BaseColor;
            half _Falloff;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 view : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half rim = 1 - saturate(dot(normalize(i.normal), normalize(i.view)));
                return fixed4(_BaseColor.rgb, _BaseColor.a * pow(rim, _Falloff));
            }
            ENDCG
        }
    }
}
