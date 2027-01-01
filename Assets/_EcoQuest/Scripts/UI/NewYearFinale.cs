using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoQuest
{
    // The level is paused after the gate. This canvas uses an independent clock.
    public sealed class NewYearFinale : MaskableGraphic
    {
        float clock, pan;
        Material skyMaterial;
        Vector2 launch;
        const float ArtworkAspect = 2576f / 1820f;

        public static Material Sky(RawImage image)
        {
            var mat = new Material(Resources.Load<Shader>("Leaderboard/CountdownSky"));
            mat.SetFloat("_Aspect", Screen.width / (float)Screen.height);
            image.material = mat;
            return mat;
        }

        public static IEnumerator Play(Camera camera, SpriteRenderer gate)
        {
            var overlay = new GameObject("Midnight", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 5000;
            var sky = Layer<RawImage>("Upper sky", overlay.transform);
            sky.texture = Resources.Load<Texture2D>("Leaderboard/bg_newyear_fireworks");
            var material = Sky(sky);
            var show = Layer<NewYearFinale>("Fireworks", overlay.transform);
            Vector3 initial = camera.transform.position;
            Vector3 origin = gate ? camera.WorldToViewportPoint(gate.bounds.center) : new Vector3(.29f,.9f);
            show.skyMaterial = material;
            show.launch = new Vector2(origin.x, origin.y);

            for (float t = 0; t < 6.85f; t += Time.unscaledDeltaTime)
            {
                show.clock = t;
                show.pan = 1.12f * Mathf.SmoothStep(0, 1, (t - .05f) / 2.32f);
                camera.transform.position = initial + Vector3.up * (2 * camera.orthographicSize * show.pan);
                material.SetFloat("_Rise", show.pan);
                material.SetFloat("_Clock", t);
                material.SetFloat("_Aspect", Screen.width / (float)Screen.height);
                material.SetFloat("_View", camera.rect.height);
                show.SetVerticesDirty();
                yield return null;
            }
            // Keep the clean star field on screen while the new scene loads.
            yield return SceneManager.LoadSceneAsync("leaderboard", LoadSceneMode.Single);
        }

        static T Layer<T>(string name, Transform root) where T : Graphic
        {
            var layer = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<T>();
            layer.transform.SetParent(root, false);
            layer.rectTransform.anchorMin = Vector2.zero;
            layer.rectTransform.anchorMax = Vector2.one;
            layer.rectTransform.offsetMin = layer.rectTransform.offsetMax = Vector2.zero;
            layer.raycastTarget = false;
            return layer;
        }

        protected override void OnDestroy()
        {
            if (skyMaterial) Destroy(skyMaterial);
            base.OnDestroy();
        }

        static readonly Color Gold = new Color(1,.79f,.34f);
        static readonly Color Pink = new Color(1,.46f,.74f);
        static readonly Color Blue = new Color(.39f,.85f,1);
        static float Noise(int i) => Mathf.Repeat(Mathf.Sin(i * 17.717f) * 1371.8f, 1);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            float unit = Mathf.Min(rect.width / ArtworkAspect, rect.height);
            Vector2 gate = (launch - Vector2.one * .5f - Vector2.up * pan) * new Vector2(ArtworkAspect, 1);
            Shell(vh, unit, gate, new Vector2(.018f,.195f), clock, .64f, Gold, .14f);
            Shell(vh, unit, gate, new Vector2(.29f,.39f), clock-.24f, .86f, Blue, .15f);
            Shell(vh, unit, gate, new Vector2(-.16f,.55f), clock-.43f, .96f, Pink, .12f);
            // Match the four bursts in the artwork.
            Bloom(vh, unit, new Vector2(-.54f,.33f), clock-2.37f, Gold, .125f);
            Bloom(vh, unit, new Vector2(.54f,.34f), clock-2.73f, Blue, .127f);
            Bloom(vh, unit, new Vector2(-.5f,-.26f), clock-3.14f, Blue, .139f);
            Bloom(vh, unit, new Vector2(.49f,-.25f), clock-3.57f, Pink, .14f);
            if (clock < 5) return;
            for (int i=0; i<230; i++)
            {
                float t = clock - 5 - Noise(i+12)*.87f;
                if (t <= 0 || t > .96f) continue;
                float x = Noise(i+773)-.5f;
                bool top = (i%3 == 0);
                Vector2 p = new Vector2(x*(top ? .65f:1.02f), (top ? .25f:.01f) + .12f*(Noise(i+17)-.5f));
                p += new Vector2(.08f*x*t,-.14f*t*t);
                Color c = top ? Gold : Color.Lerp(Pink,Blue,x+.5f);
                c.a = Mathf.Sin(t * Mathf.PI / .96f);
                Spark(vh,p*unit,unit*.0039f,c);
            }
        }

        static void Shell(VertexHelper vh, float unit, Vector2 start, Vector2 path, float t, float duration, Color color, float radius)
        {
            if (t < 0) return;
            for (int i=0; i<23; i++)
            {
                float f = (t-i*.009f)/duration;
                if (f < 0 || f > 1) continue;
                Vector2 pos = start + new Vector2(path.x*f,path.y*f*(1.4f-.4f*f));
                var c = Color.Lerp(Color.white,color,i/8f);
                c.a = 1-i/23f;
                Spark(vh,pos*unit,unit*(i==0 ? .009f:.004f),c);
            }
            Bloom(vh,unit,start+path,t-duration,color,radius);
        }

        static void Bloom(VertexHelper vh, float unit, Vector2 center, float age, Color color, float radius)
        {
            if (age < 0 || age > 1.6f) return;
            if (age < .25f)
            {
                Color flash = Color.Lerp(color, Color.white, .58f);
                flash.a = .66f * Mathf.Pow(1-age/.25f, 2);
                Glow(vh, center*unit, unit*(.046f+.18f*age), flash);
            }
            for (int i=0; i<84; ++i)
            {
                float angle = i * 2.399963f;
                Vector2 dir = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                float life = .76f + .75f * Noise(i+31);
                float speed = radius*(.46f+.61f*Noise(i+42));
                for (int j=0; j<5; ++j)
                {
                    float t = age - j*.019f;
                    if (t < 0 || t >= life) continue;
                    var c = Color.Lerp(color,Color.white,Noise(i)*.72f);
                    c.a = (1-j*.19f)*(1-Mathf.SmoothStep(0,1,t/life));
                    var p = center + dir*(speed*(1-Mathf.Exp(-3.6f*t))) - Vector2.up*(.054f*t*t);
                    Spark(vh,p*unit,unit*(j==0 ? .0054f:.0031f),c);
                }
            }
        }

        static void Glow(VertexHelper vh, Vector2 p, float r, Color c)
        {
            const int n = 28;
            int start = vh.currentVertCount;
            vh.AddVert(p,c,Vector2.zero);
            for (int i=0; i<n; ++i)
            {
                float a = i * (Mathf.PI*2/n);
                Vector2 offset = r * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var halo = c; halo.a *= .29f;
                vh.AddVert(p + offset*.37f, halo, Vector2.zero);
                halo.a = 0;
                vh.AddVert(p + offset, halo, Vector2.zero);
            }
            for (int i=0; i<n; ++i)
            {
                int a = start + 1 + 2*i, b = start + 1 + 2*((i+1)%n);
                vh.AddTriangle(start,b,a);
                vh.AddTriangle(a,b,b+1);
                vh.AddTriangle(a,b+1,a+1);
            }
        }

        static void Spark(VertexHelper vh, Vector2 p, float r, Color c)
        {
            int first = vh.currentVertCount;
            vh.AddVert(p,c,Vector2.zero);
            c.a = 0;
            vh.AddVert(p + Vector2.left*r,c,Vector2.zero);
            vh.AddVert(p + Vector2.up*r,c,Vector2.zero);
            vh.AddVert(p + Vector2.right*r,c,Vector2.zero);
            vh.AddVert(p + Vector2.down*r,c,Vector2.zero);
            for (int i=0;i<4;i++) vh.AddTriangle(first,first+1+i,first+1+(i+1)%4);
        }
    }
}
