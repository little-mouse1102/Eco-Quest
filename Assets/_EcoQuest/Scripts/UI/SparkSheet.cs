using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EcoQuest
{
    // Draws many small round lights in one go (fireworks, sparks and snow).
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SparkSheet : MaskableGraphic
    {
        public struct Dot
        {
            public Vector2 at;
            public float radius, turn;      // turn in radians, for the snowflakes
            public Color color;

            public Dot(Vector2 at, float radius, Color color, float turn = 0f)
            {
                this.at = at;
                this.radius = radius;
                this.color = color;
                this.turn = turn;
            }
        }

        public Texture spark;                // empty = the round light of FireworkLook
        readonly List<Dot> dots = new List<Dot>();

        public override Texture mainTexture { get { return spark ? spark : FireworkLook.Light; } }

        public List<Dot> Begin()
        {
            dots.Clear();
            return dots;
        }

        public void End()
        {
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            int count = Mathf.Min(dots.Count, 16000);
            for (int i = 0; i < count; i++)
            {
                Dot d = dots[i];
                if (d.color.a <= .004f) continue;
                Color32 c = d.color;
                float x = d.radius, y = 0f;
                if (d.turn != 0f)
                {
                    y = x * Mathf.Sin(d.turn);
                    x *= Mathf.Cos(d.turn);
                }
                int v = vh.currentVertCount;
                vh.AddVert(new Vector3(d.at.x - x + y, d.at.y - y - x), c, new Vector2(0f, 0f));
                vh.AddVert(new Vector3(d.at.x - x - y, d.at.y - y + x), c, new Vector2(0f, 1f));
                vh.AddVert(new Vector3(d.at.x + x - y, d.at.y + y + x), c, new Vector2(1f, 1f));
                vh.AddVert(new Vector3(d.at.x + x + y, d.at.y + y - x), c, new Vector2(1f, 0f));
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v, v + 2, v + 3);
            }
        }
    }
}
