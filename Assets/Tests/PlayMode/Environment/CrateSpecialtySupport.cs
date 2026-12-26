#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    internal sealed class CrateSpecialtyProfile
    {
        private const string Scene = "Assets/_EcoQuest/Scenes/Level4_Stoneworks.unity";
        public Vector2 Start;
        public Vector2 Size;
        public Vector2 WallPosition;
        public Vector2 WallSize;
        public float Left;
        public float Clear;
        public float Mass;
        public float Drag;
        public float Gravity;
        public float Right => WallPosition.x - WallSize.x / 2f - (Start.x + Size.x / 2f) - .01f;

        private static string Val(string d, string k)
        {
            var m = Regex.Match(d, @"^  " + Regex.Escape(k) + @": *(.*)$", RegexOptions.Multiline);
            Assert.That(m.Success, Is.True, k);
            return m.Groups[1].Value.Trim();
        }

        private static string Ref(string d, string k) =>
            Regex.Match(Val(d, k), @"fileID: (-?\d+)").Groups[1].Value;

        private static string Id(string d) =>
            Regex.Match(d, @"^--- !u!\d+ &(-?\d+)").Groups[1].Value;

        private static string Doc(string[] ds, string id) =>
            ds.Single(d => Id(d) == id && id != "");

        private static string Component(string[] ds, string go, int type) =>
            ds.Single(d => d.StartsWith("--- !u!" + type + " ") && Ref(d, "m_GameObject") == go);

        private static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static Vector2 XY(string d, string k)
        {
            var m = Regex.Match(Val(d, k), @"x: ([^,]+), y: ([^,}]+)");
            Assert.That(m.Success, Is.True, k);
            return new Vector2(Num(m.Groups[1].Value), Num(m.Groups[2].Value));
        }

        private static string Script(string[] ds, string name)
        {
            string guid = AssetDatabase.AssetPathToGUID(
                "Assets/_EcoQuest/Scripts/Level4/" + name + ".cs"
            );
            Assert.That(guid, Is.Not.Empty);
            return ds.Single(d => d.StartsWith("--- !u!114 ") && d.Contains("guid: " + guid));
        }

        private static void Identity(string t)
        {
            Assert.That(XY(t, "m_LocalScale"), Is.EqualTo(Vector2.one));
            Assert.That(Val(t, "m_LocalRotation"), Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
        }

        private static void Solid(string d)
        {
            Assert.That(Val(d, "m_IsTrigger"), Is.EqualTo("0"));
            Assert.That(Val(d, "m_Enabled"), Is.EqualTo("1"));
            Assert.That(XY(d, "m_Offset"), Is.EqualTo(Vector2.zero));
        }

        public static CrateSpecialtyProfile Read()
        {
            var ds = Regex.Split(File.ReadAllText(Scene), @"(?=^--- !u!)", RegexOptions.Multiline);
            var run = Script(ds, "CrateRunway");
            var cover = Script(ds, "CrateCoveredTrash");
            string root = Ref(run, "m_GameObject");
            Assert.That(Ref(cover, "m_GameObject"), Is.EqualTo(root));
            Assert.That(Val(run, "m_Enabled"), Is.EqualTo("1"));
            Assert.That(Val(cover, "m_Enabled"), Is.EqualTo("1"));
            var tr = Component(ds, root, 4);
            var rb = Component(ds, root, 50);
            Identity(tr);
            Assert.That(Ref(tr, "m_Father"), Is.EqualTo("0"));
            Assert.That(Val(rb, "m_BodyType"), Is.EqualTo("0"));
            Assert.That(Val(rb, "m_Constraints"), Is.EqualTo("4"));
            string solidId = Ref(run, "crateShape");
            Assert.That(Ref(cover, "crate"), Is.EqualTo(solidId));
            var solid = Doc(ds, solidId);
            var st = Component(ds, Ref(solid, "m_GameObject"), 4);
            Identity(st);
            Solid(solid);
            Assert.That(Ref(st, "m_Father"), Is.EqualTo(Id(tr)));
            Assert.That(XY(st, "m_LocalPosition"), Is.EqualTo(Vector2.zero));
            var wall = Doc(ds, Ref(run, "rightWall"));
            var wt = Component(ds, Ref(wall, "m_GameObject"), 4);
            Identity(wt);
            Solid(wall);
            Assert.That(Ref(wt, "m_Father"), Is.EqualTo("0"));
            var trash = Doc(ds, Ref(cover, "trash"));
            Assert.That(Val(trash, "m_Name"), Is.EqualTo("Blue T-shirt"));
            Assert.That(Val(trash, "m_IsActive"), Is.EqualTo("0"));
            var p = new CrateSpecialtyProfile
            {
                Start = XY(tr, "m_LocalPosition"),
                Size = XY(solid, "m_Size"),
                WallPosition = XY(wt, "m_LocalPosition"),
                WallSize = XY(wall, "m_Size"),
                Left = Num(Val(run, "leftTravel")),
                Clear = Num(Val(cover, "clearDistance")),
                Mass = Num(Val(rb, "m_Mass")),
                Drag = Num(Val(rb, "m_LinearDrag")),
                Gravity = Num(Val(rb, "m_GravityScale")),
            };
            Assert.That(p.Left, Is.GreaterThan(0f));
            Assert.That(p.Right, Is.GreaterThan(0f));
            Assert.That(p.Clear, Is.EqualTo(.88f), "Confirmed reveal threshold");
            return p;
        }
    }

    internal static class CrateSpecialtyFixture
    {
        private const BindingFlags Flags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static MonoBehaviour Add(GameObject root, string name)
        {
            var t = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, name);
            return (MonoBehaviour)root.AddComponent(t);
        }

        public static void Set(MonoBehaviour c, string name, object value)
        {
            var f = c.GetType().GetField(name, Flags);
            Assert.That(f, Is.Not.Null, name);
            f.SetValue(c, value);
        }

        public static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static BoxCollider2D Box(GameObject go, Vector2 size)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            return box;
        }
    }
}
#endif
