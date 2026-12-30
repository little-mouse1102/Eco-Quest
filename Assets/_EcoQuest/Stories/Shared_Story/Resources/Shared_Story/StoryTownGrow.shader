// The trees grow back: the green town appears leaf by leaf over the picture with bare trees.
// The grow map says when every spot appears (red), where something changes (green), and what is not a plant,
// such as water, stone and sky (blue). The sway map says which trees move in the wind. Used by CleanStory.cs.
Shader "EcoQuest/StoryTownGrow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Green town", 2D) = "white" {}
        _GrowTex ("Grow map", 2D) = "white" {}
        _Grow ("How far", Float) = 0
        _SwayTex ("Sway map: white moves in the wind", 2D) = "black" {}
        _Wind ("Wind", Float) = 0
        _WindTime ("Wind time", Float) = 0
        _Sea ("0 = trees, 1 = the sea", Float) = 0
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
            sampler2D _MainTex, _GrowTex, _SwayTex;
            float _Grow, _Wind, _WindTime, _Sea;

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // the trees move softly in the wind (only stories with a sway map; it can be the sea too). 1920 x 1012 = the size of the picture
                float2 p = i.uv * float2(1920, 1012);
                float2 move = float2(8 * sin(_WindTime * 1.7 + p.x * 0.005) + 2.5 * sin(_WindTime * 3.7 + p.x * 0.021 + p.y * 0.017),
                                     2.5 * sin(_WindTime * 2.3 + p.x * 0.012 + p.y * 0.006));
                // the sea goes slowly to the beach and back
                float2 sea = float2(6 * sin(_WindTime * 1.1 + p.x * 0.003 + p.y * 0.015), 12 * sin(_WindTime * 1.5 + p.x * 0.004 + p.y * 0.022));
                move = lerp(move, sea, _Sea);
                float2 uv = i.uv + tex2D(_SwayTex, i.uv).r * _Wind * move / float2(1920, 1012);
                fixed4 c = tex2D(_MainTex, uv);
                float3 g = tex2D(_GrowTex, uv).rgb;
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
