// The colour comes back to the grey town: the coloured picture opens in a soft circle around Tayin,
// with a golden edge. Used by TownStoryDirector.cs. All sizes are pixels of the town picture.
Shader "EcoQuest/StoryTownReveal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Town in colour", 2D) = "white" {}
        _Page ("Picture size", Vector) = (1920, 1012, 0, 0)
        _Centre ("Centre (from the bottom left)", Vector) = (915, 200, 0, 0)
        _Radius ("Radius", Float) = 0
        _Edge ("Golden edge", Range(0, 1)) = 0
        _SwayTex ("Sway map: the sea of Level 3", 2D) = "black" {}
        _Wind ("Waves", Float) = 0
        _WindTime ("Time of the waves", Float) = 0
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
            sampler2D _MainTex, _SwayTex;
            float4 _Page, _Centre;
            float _Radius, _Edge, _Wind, _WindTime;

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv * _Page.xy;
                float2 d = (p - _Centre.xy) * float2(0.92, 1.12);
                float wavy = 38 * sin(p.x * 0.011 + p.y * 0.007) + 26 * sin(p.x * 0.019 - p.y * 0.023) + 14 * sin(p.x * 0.047 + p.y * 0.041);
                float e = _Radius - length(d) + wavy;
                float open = smoothstep(0, 110, e);
                float k = (e - 40) / 70;
                float rim = exp(-k * k) * 0.65 * _Edge;
                // the sea goes slowly to the beach and back (the same as in StoryTownGrow.shader)
                float2 sea = float2(6 * sin(_WindTime * 1.1 + p.x * 0.003 + p.y * 0.015), 12 * sin(_WindTime * 1.5 + p.x * 0.004 + p.y * 0.022));
                fixed4 c = tex2D(_MainTex, i.uv + tex2D(_SwayTex, i.uv).r * _Wind * sea / _Page.xy);
                float a = max(open, rim);
                float3 gold = float3(1, 0.88, 0.47);
                float3 col = 1 - (1 - c.rgb) * (1 - rim * gold);
                col = lerp(gold, col, a > 0 ? open / a : 1);
                return fixed4(col, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
