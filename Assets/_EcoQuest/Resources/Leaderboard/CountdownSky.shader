Shader "EcoQuest/CountdownSky"
{
    Properties
    {
        _MainTex ("Fireworks", 2D) = "black" {}
        _Clock ("Show time", Float) = 8
        _Rise ("Camera rise", Float) = 1.12
        _Aspect ("Screen aspect", Float) = 1.77778
        _View ("View height", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos: SV_POSITION; float2 uv: TEXCOORD0; };
            sampler2D _MainTex;
            float _Clock, _Rise, _Aspect, _View;

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float stars(float2 p, float freq)
            {
                float2 cell = floor(p * freq);
                float seed = hash(cell);
                float2 center = .15 + .7 * float2(hash(cell+15),hash(cell-29));
                float d = length(frac(p*freq) - center);
                float radius = .013 + .047 * seed;
                return step(.76,seed) * (1.-smoothstep(0.,radius,d)) *
                    (.66 + .27*sin(40.*seed + _Time.y*(1.+seed)));
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - .5) * float2(_Aspect,1.);
                float2 space = p + float2(0,(_Rise - 1.12)*_View);
                float3 sky = lerp(float3(.085,.115,.26), float3(.018,.027,.086),smoothstep(-.68,.43,space.y));
                sky += float3(.042,.022,.065)*exp(-6.*dot(space-float2(.28,-.22),space-float2(.28,-.22)));
                sky += (.56*stars(space,35.) + .32*stars(space,63.))*float3(.87,.93,1.);
                #ifndef UNITY_COLORSPACE_GAMMA
                sky = GammaToLinearSpace(sky);
                #endif
                float y = p.y / _View + _Rise;
                float alpha = max(smoothstep(.37,.5,y), smoothstep(.17,.93,_Rise));
                alpha *= smoothstep(0.,.18,_Clock);

                // Reveal the gold line first. Break the lights into separately fading embers.
                float artAspect = 2576./1820.;
                float2 uv = p / (float2(artAspect,1.) * min(1.,_Aspect/artAspect)) + .5;
                if (_Clock > 2.16 && _Clock < 6.75 && all(uv >= 0.) && all(uv <= 1.))
                {
                    float2 cell = floor(uv * float2(645.,455.));
                    float seed = hash(cell);
                    float center = abs(uv.x-.5);
                    float heading = smoothstep(.615,.64,uv.y);
                    float corner = smoothstep(.368,.406,center) * smoothstep(.08,.19,abs(uv.y-.505));
                    float delay = lerp(.96,.40,heading) + .41*uv.x;
                    float burst = lerp(1.03,.18,heading) + step(.5,uv.x)*.36;
                    float birth = _Clock - 2.16 - lerp(delay,burst,corner) - .22*seed;
                    float burn = smoothstep(0.,.28,birth) * (1. - smoothstep(5.05+seed*.96,5.64+seed*1.06,_Clock));
                    float3 light = tex2D(_MainTex,uv).rgb;
                    float edge = smoothstep(0.,.018,min(min(uv.x,1.-uv.x),min(uv.y,1.-uv.y)));
                    sky += light * edge * burn * (.94+.14*sin(seed*17.+_Clock*6.)+.36*exp(-14.*abs(birth-.22)));
                }
                return float4(sky,alpha);
            }
            ENDCG
        }
    }
}
