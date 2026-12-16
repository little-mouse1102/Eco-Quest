// Sprite shader for the loading screen: shows the picture only on one side of a soft, wavy line.
// _Side = 1 shows the part left of the line, _Side = -1 shows the part right of it.
Shader "EcoQuest/Wipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WipeX ("Line X (world)", Float) = 0
        _Soft ("Soft edge width", Float) = 1
        _Side ("Side", Float) = 1
        _Wave ("Wave", Float) = 0.3
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Color;
            float _WipeX, _Soft, _Side, _Wave;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 wp : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                o.wp = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float edge = _WipeX + sin(i.wp.y * 1.7) * _Wave;
                float d = (edge - i.wp.x) * _Side;
                c.a *= saturate(d / max(_Soft, 0.001) + 0.5);
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
