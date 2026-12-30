// The trees grow back: the green town appears leaf by leaf over the picture with bare trees.
// The grow map says when every spot appears (red), where something changes (green), and what is not a plant,
// such as water, stone and sky (blue). Used by CleanStory.cs.
Shader "EcoQuest/StoryTownGrow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Green town", 2D) = "white" {}
        _GrowTex ("Grow map", 2D) = "white" {}
        _Grow ("How far", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            sampler2D _MainTex, _GrowTex;
            float _Grow;

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float3 g = tex2D(_GrowTex, i.uv).rgb;
                float e = _Grow - g.r;
                float open = smoothstep(0, lerp(0.035, 0.08, g.b), e);
                float young = 1 - smoothstep(0, 0.16, e);              // new leaves are a little lighter
                float3 col = lerp(c.rgb, 1 - (1 - c.rgb) * (1 - lerp(float3(0.42, 0.46, 0.12), float3(0.12, 0.16, 0.18), g.b)), young);
                return fixed4(col, open * g.g);
            }
            ENDCG
        }
    }
    Fallback Off
}
