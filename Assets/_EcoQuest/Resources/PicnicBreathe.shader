// Sprite shader for the Home picnic picture (girl reading + dog lying beside her).
// Small, soft UV warps add a little life: breathing of the girl and the dog,
// a tiny head nod while she reads and a tail wag while the happy picture is showing.
// PicnicAnim drives the _BreathAmp and _Happy properties.
Shader "EcoQuest/PicnicBreathe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BreathAmp ("Breathing amount", Range(0, 2)) = 1
        _Happy ("Tail wag (0..1)", Range(0, 1)) = 0
        _Freeze ("Freeze motion (0..1)", Range(0, 1)) = 0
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
            float _BreathAmp, _Happy, _Freeze;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            // 1 in the middle of the circle, 0 at its edge (smooth falloff)
            float SoftMask(float2 uv, float2 c, float r)
            {
                float d = length(uv - c);
                float m = saturate(1.0 - d / r);
                return m * m;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y;
                float motion = 1.0 - saturate(_Freeze);

                // girl: chest gently rising and falling
                float2 gc = float2(0.33, 0.42);
                uv.y += sin(t * 1.6) * 0.0040 * _BreathAmp * motion * SoftMask(uv, gc, 0.22);

                // girl: tiny nod of the head while reading
                float2 hc = float2(0.33, 0.72);
                uv.y += sin(t * 1.25 + 0.5) * 0.0022 * motion * SoftMask(uv, hc, 0.16);

                // dog: breathing, a little out of step with the girl
                float2 dc = float2(0.69, 0.33);
                float dm = SoftMask(uv, dc, 0.20);
                uv.y += sin(t * 1.6 + 1.1) * 0.0045 * _BreathAmp * motion * dm;
                uv.x += sin(t * 1.6 + 1.1) * 0.0012 * _BreathAmp * motion * dm;

                // dog: the tail swings around its base (a hinge at the body) while the happy picture is showing.
                // The apple and the juice box in front of it are masked out so only the tail really moves.
                // tail wag is now a separate tail picture moved by PicnicAnim (the warp here bent the apple/juice and looked odd)
                if (false)
                {
                    float2 tc = float2(0.8846, 0.3097);   // tail crescent centre (uv)
                    float2 tr = float2(0.0554, 0.0638);   // its radii (uv)
                    float2 ac = float2(0.9138, 0.2401);   // apple, must stay still
                    float2 ar = float2(0.0385, 0.0638);
                    float2 jc = float2(0.8754, 0.2077);   // juice box, must stay still
                    float2 jr = float2(0.0254, 0.0603);
                    float2 bp = float2(0.8346, 0.2483);   // tail base = hinge point

                    float tw = 1.0 - smoothstep(0.70, 1.00, length((uv - tc) / tr));
                    float aw = 1.0 - smoothstep(0.55, 0.95, length((uv - ac) / ar));
                    float jw = 1.0 - smoothstep(0.55, 0.95, length((uv - jc) / jr));
                    float w = tw * (1.0 - aw) * (1.0 - jw);

                    float ang = sin(t * 8.5) * 0.17 * _Happy * w;
                    float2 rel = uv - bp;
                    float cs = cos(ang), sn = sin(ang);
                    uv = bp + float2(rel.x * cs - rel.y * sn, rel.x * sn + rel.y * cs);
                }

                fixed4 c = tex2D(_MainTex, uv) * i.color;
                c.rgb *= c.a;                       // premultiplied, same as the Wipe shader
                return c;
            }
            ENDCG
        }
    }
}
