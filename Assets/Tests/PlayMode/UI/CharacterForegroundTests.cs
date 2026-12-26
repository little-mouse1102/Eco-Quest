#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class CharacterForegroundTests
    {
        // Covers: foreground matches sprite mesh at world scale.
        [
            TestCase(false, false),
            TestCase(true, false),
            TestCase(false, true),
            TestCase(true, true),
            Category("HUD_Foreground")
        ]
        public void ForegroundMatchesSpriteMeshAtWorldScale(bool flipX, bool flipY)
        {
            GameObject cameraGo = null;
            GameObject sourceGo = null;
            GameObject canvasGo = null;
            Texture2D texture = null;
            Sprite sprite = null;
            Mesh mesh = null;
            try
            {
                var type = AppDomain
                    .CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("EcoQuest.CharacterForegroundGraphic"))
                    .First(t => t != null);
                cameraGo = new GameObject("Projection camera");
                var camera = cameraGo.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 6f;
                camera.transform.position = new Vector3(0, 0, -10);
                sourceGo = new GameObject("Source sprite");
                var source = sourceGo.AddComponent<SpriteRenderer>();
                texture = new Texture2D(100, 100);
                sprite = Sprite.Create(
                    texture,
                    new Rect(0, 0, 100, 100),
                    new Vector2(.3f, .4f),
                    100
                );
                sprite.OverrideGeometry(
                    new[] { new Vector2(-.2f, -.3f), new Vector2(.6f, -.2f), new Vector2(0, .5f) },
                    new ushort[] { 0, 1, 2 }
                );
                source.sprite = sprite;
                source.flipX = flipX;
                source.flipY = flipY;
                source.transform.position = new Vector3(1f, 2f);
                source.transform.localScale = new Vector3(.43f, .43f, 1);
                source.transform.rotation = Quaternion.Euler(0, 0, 9);
                canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
                canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var graphicGo = new GameObject("Graphic", typeof(RectTransform));
                graphicGo.transform.SetParent(canvasGo.transform, false);
                var graphic = graphicGo.AddComponent(type);
                type.GetMethod("SetSource").Invoke(graphic, new object[] { source, camera });
                Canvas.ForceUpdateCanvases();
                using (var vh = new VertexHelper())
                {
                    type.GetMethod("OnPopulateMesh", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(graphic, new object[] { vh });
                    mesh = new Mesh();
                    vh.FillMesh(mesh);
                }
                Assert.That(mesh.vertexCount, Is.EqualTo(sprite.vertices.Length));
                for (int i = 0; i < sprite.vertices.Length; i++)
                {
                    var p = sprite.vertices[i];
                    if (flipX)
                        p.x = -p.x;
                    if (flipY)
                        p.y = -p.y;
                    var expected = camera.WorldToScreenPoint(source.transform.TransformPoint(p));
                    var actual = RectTransformUtility.WorldToScreenPoint(
                        null,
                        graphicGo.transform.TransformPoint(mesh.vertices[i])
                    );
                    Assert.That(
                        Vector2.Distance(actual, expected),
                        Is.LessThan(.1f),
                        "Foreground must match the original mesh within 0.1 screen pixels"
                    );
                }
                Assert.That(((Graphic)graphic).raycastTarget, Is.False);
            }
            finally
            {
                if (canvasGo != null)
                    Object.DestroyImmediate(canvasGo);
                if (sourceGo != null)
                    Object.DestroyImmediate(sourceGo);
                if (cameraGo != null)
                    Object.DestroyImmediate(cameraGo);
                if (mesh != null)
                    Object.DestroyImmediate(mesh);
                if (sprite != null)
                    Object.DestroyImmediate(sprite);
                if (texture != null)
                    Object.DestroyImmediate(texture);
            }
        }
    }
}
#endif
