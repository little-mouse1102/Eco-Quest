using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    // A side-view cutout rig. The vertices sample the original standing picture, so the
    // head, clothing and backpack never change between steps. Coordinates are source pixels
    // measured from the upper left of each Member*_Step4 sprite.
    internal sealed class CreditWalkRig : MonoBehaviour
    {
        enum Part { FarArm, FarLeg, NearLeg, Body, NearArm }
        readonly struct Row
        {
            public readonly float y, left, right, edge;
            // edge extends the fabric under the arm where it was hidden in the drawing.
            public Row(float y, float left, float right, float edge = -1)
            {
                this.y = y;
                this.left = left;
                this.right = right;
                this.edge = edge < 0 ? left : edge;
            }
        }

        sealed class Pattern
        {
            public Vector2 hip, ankle, shoulder, hand;
            public Row[] arm, leg, torso, hair;
            public Row[] farArm;
            public Vector2 farShoulder, farHand;
        }

        Mesh mesh;
        Pattern pattern;
        Vector2[] rest;
        Vector3[] vertices;
        Part[] parts;
        Vector2 centre;
        float unitsPerPixel;
        float direction;

        public static CreditWalkRig Create(SpriteRenderer owner, Sprite pose)
        {
            Pattern cut = pose == null ? null : CutFor(pose.name);
            if (cut == null) return null;

            var child = new GameObject("Walk");
            child.transform.SetParent(owner.transform, false);
            var rig = child.AddComponent<CreditWalkRig>();
            rig.pattern = cut;
            rig.direction = owner.flipX ? -1f : 1f;
            rig.unitsPerPixel = 1f / pose.pixelsPerUnit;
            rig.centre = pose.rect.size * .5f;
            rig.Build(pose);

            child.AddComponent<MeshFilter>().sharedMesh = rig.mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = owner.sharedMaterial;
            renderer.sortingLayerID = owner.sortingLayerID;
            renderer.sortingOrder = owner.sortingOrder;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_MainTex", pose.texture);
            renderer.SetPropertyBlock(properties);
            owner.enabled = false;
            return rig;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        void Build(Sprite sprite)
        {
            var positions = new List<Vector2>();
            var bones = new List<Part>();
            var uv = new List<Vector2>();
            var colors = new List<Color32>();
            var indices = new List<int>();
            Rect rect = sprite.rect;
            Vector2 texel = sprite.texture.texelSize;
            void Add(Part part, Row[] rows, bool outline = false)
            {
                if (rows == null) return;
                Color32 tint = part == Part.FarLeg || part == Part.FarArm
                    ? new Color32(222, 212, 214, 255) : new Color32(255, 255, 255, 255);
                if (outline) tint = new Color32(81, 67, 71, 255);
                for (int i = 0; i < rows.Length; i++)
                {
                    Row r = rows[i];
                    int v = positions.Count;
                    if (outline && r.edge == r.left) break;
                    positions.Add(new Vector2(outline ? r.edge - 7 : r.edge, r.y));
                    positions.Add(new Vector2(outline ? r.edge + 1 : r.right, r.y));
                    uv.Add(Vector2.Scale(new Vector2(rect.x + r.left, rect.yMax - r.y), texel));
                    uv.Add(Vector2.Scale(new Vector2(rect.x + (outline ? r.left : r.right), rect.yMax - r.y), texel));
                    bones.Add(part);
                    bones.Add(part);
                    colors.Add(tint);
                    colors.Add(tint);
                    if (i == 0) continue;
                    indices.Add(v - 2); indices.Add(v - 1); indices.Add(v);
                    indices.Add(v); indices.Add(v - 1); indices.Add(v + 1);
                }
            }

            Add(Part.FarArm, pattern.farArm ?? pattern.arm);
            Add(Part.FarLeg, pattern.leg, true);
            Add(Part.FarLeg, pattern.leg);
            Add(Part.NearLeg, pattern.leg, true);
            Add(Part.NearLeg, pattern.leg);
            Add(Part.Body, pattern.torso, true);
            Add(Part.Body, pattern.torso);
            Add(Part.Body, pattern.hair);
            float neck = pattern.torso[0].y;
            Add(Part.Body, new[] { R(0, 0, rect.width), R(neck, 0, rect.width) });
            Add(Part.NearArm, pattern.arm);
            rest = positions.ToArray();
            parts = bones.ToArray();
            vertices = new Vector3[rest.Length];
            mesh = new Mesh { name = "Credit walk" };
            mesh.MarkDynamic();
            Pose(0, 0, 0);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(rect.height, rect.height * 1.25f, 1) * unitsPerPixel);
        }

        // One step is half a cycle. The planted foot moves back exactly as far as
        // the character advances. The swinging foot eases between two contact points.
        readonly struct Leg
        {
            readonly Vector2 hip, knee, ankle, foot;
            readonly float pitch;
            readonly Pattern cut;

            public Leg(Pattern p, float phase, float stride, float drop, float weight, float offset)
            {
                cut = p;
                float t = Mathf.Repeat(phase, 2f);
                float swing = Mathf.Clamp01(t - 1f);
                float lift = Mathf.Sin(swing * Mathf.PI);
                float reach = (.5f - t + 2 * Mathf.SmoothStep(0, 1, swing)) * stride;
                float bend = weight * lift * lift;
                pitch = weight * (-.10f * Mathf.Cos(t * Mathf.PI) + .24f * lift * Mathf.Cos(swing * Mathf.PI));
                hip = p.hip + Vector2.up * drop;
                float length = p.ankle.y - p.hip.y;
                float roll = Mathf.Max(63 * pitch, -32 * pitch);
                ankle = new Vector2(p.hip.x + reach + offset,
                    p.ankle.y - length * .19f * bend - roll);
                Vector2 axis = ankle - hip;
                Vector2 forward = new Vector2(axis.y, -axis.x).normalized;
                knee = (hip + ankle) * .5f + forward * (length * (.045f * weight + .20f * bend));
                foot = new Vector2(Mathf.Cos(pitch), Mathf.Sin(pitch));
            }

            public Vector2 Skin(Vector2 point)
            {
                float u = (point.y - cut.hip.y) / (cut.ankle.y - cut.hip.y);
                float width = point.x - Mathf.Lerp(cut.hip.x, cut.ankle.x, u);
                Vector2 joint = u < .5f ? Vector2.LerpUnclamped(hip, knee, 2 * u)
                                        : Vector2.LerpUnclamped(knee, ankle, 2 * u - 1);
                Vector2 axis = Vector2.Lerp(knee - hip, ankle - knee, Mathf.InverseLerp(.32f, .68f, u)).normalized;
                Vector2 leg = joint + width * new Vector2(axis.y, -axis.x);
                Vector2 shoe = ankle + foot * (point.x - cut.ankle.x)
                    + new Vector2(-foot.y, foot.x) * (point.y - cut.ankle.y);
                Vector2 moving = Vector2.Lerp(leg, shoe, Mathf.InverseLerp(.83f, 1f, u));
                return Vector2.Lerp(point + hip - cut.hip, moving, Mathf.InverseLerp(0, .31f, u));
            }
        }

        // The curve is evaluated at render time, independent of the display frame rate.
        public void Pose(float phase, float stepPixels, float weight)
        {
            float stride = stepPixels * weight;
            float beat = phase * Mathf.PI;
            float drop = weight * (9 + 10 * Mathf.Cos(2 * beat - .45f));
            Leg near = new Leg(pattern, phase, stride, drop, weight, -9);
            Leg far = new Leg(pattern, phase + 1, stride, drop, weight, 10);
            float wave = Mathf.Cos(beat - .14f) * weight;
            bool separateArm = pattern.farArm != null;
            Vector2 farPivot = separateArm ? pattern.farShoulder : pattern.shoulder;
            Vector2 farHand = separateArm ? pattern.farHand : pattern.hand;
            Quaternion nearSwing = Swing(pattern.hand - pattern.shoulder, wave);
            Quaternion farSwing = Swing(farHand - farPivot, -wave);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 p = rest[i];
                switch (parts[i])
                {
                    case Part.NearLeg: p = near.Skin(p); break;
                    case Part.FarLeg: p = far.Skin(p); break;
                    case Part.NearArm:
                    case Part.FarArm:
                        bool back = parts[i] == Part.FarArm;
                        Quaternion rotation = back ? farSwing : nearSwing;
                        Vector2 pivot = back ? farPivot : pattern.shoulder;
                        p = pivot + (Vector2)(rotation * (p - pivot));
                        if (back && !separateArm) p.x += 55;
                        p.y += drop;
                        break;
                    default: p.y += drop; break;
                }
                vertices[i] = new Vector3((p.x - centre.x) * direction, centre.y - p.y, 0) * unitsPerPixel;
            }
            mesh.vertices = vertices;
        }

        static Quaternion Swing(Vector2 arm, float wave)
        {
            float restAngle = Mathf.Atan2(-arm.x, arm.y);
            return Quaternion.Euler(0, 0, (.66f * wave - restAngle - .025f) * Mathf.Rad2Deg);
        }

        static Row R(float y, float left, float right, float edge = -1) => new Row(y, left, right, edge);

        static Pattern CutFor(string spriteName)
        {
            switch (spriteName)
            {

                case "Member1_Step4":
                    return new Pattern
                    {
                        shoulder = new Vector2(185, 414), hand = new Vector2(119, 552),
                        hip = new Vector2(222, 566), ankle = new Vector2(217, 751),
                        arm = new[] {
                            R(380, 179, 196), R(391, 162, 210), R(410, 153, 218), R(436, 140, 216),
                            R(471, 115, 202), R(500, 115, 192), R(523, 95, 170), R(544, 77, 155),
                            R(565, 76, 149), R(578, 88, 140), R(585, 103, 124) },
                        leg = new[] {
                            R(593, 185, 265), R(631, 194, 284), R(658, 192, 280), R(690, 184, 280),
                            R(720, 182, 277), R(747, 186, 282), R(770, 179, 310), R(828, 175, 318) },
                        hair = new[] { R(379, 0, 185), R(430, 0, 146), R(474, 0, 119), R(502, 0, 117), R(513, 0, 109) },
                        torso = new[] {
                            R(379, 189, 343, 170), R(392, 210, 344, 163),
                            R(440, 216, 339, 139), R(451, 216, 312, 131), R(468, 204, 304, 120), R(504, 192, 303, 122),
                            R(527, 168, 297, 127), R(554, 155, 300, 129), R(580, 140, 322, 116),
                            R(590, 123, 330, 112), R(613, 109, 344, 106), R(632, 112, 344) }
                    };
                case "Member2_Step4":
                    return new Pattern
                    {
                        shoulder = new Vector2(191, 401), hand = new Vector2(155, 550),
                        hip = new Vector2(219, 555), ankle = new Vector2(203, 751),
                        arm = new[] {
                            R(363, 178, 201), R(378, 162, 216), R(400, 150, 221), R(430, 135, 222),
                            R(460, 123, 217), R(480, 113, 219), R(501, 128, 213), R(515, 122, 201),
                            R(538, 111, 193), R(558, 111, 192), R(574, 122, 181), R(584, 148, 165) },
                        leg = new[] {
                            R(557, 180, 268), R(590, 149, 269), R(638, 145, 267), R(667, 134, 260),
                            R(688, 133, 259), R(714, 144, 261), R(740, 142, 255), R(754, 151, 264),
                            R(769, 152, 282), R(802, 152, 286), R(809, 152, 296) },
                        torso = new[] {
                            R(363, 194, 321, 185), R(374, 212, 302, 174),
                            R(418, 222, 302, 159), R(465, 218, 296, 154), R(499, 215, 295, 154),
                            R(523, 200, 294, 148), R(550, 194, 294, 145), R(576, 183, 289, 146),
                            R(584, 163, 287) }
                    };
                case "Member3_Step4":
                    return new Pattern
                    {
                        shoulder = new Vector2(232, 432), hand = new Vector2(205, 583),
                        hip = new Vector2(246, 559), ankle = new Vector2(228, 794),
                        arm = new[] {
                            R(395, 222, 245), R(408, 205, 263), R(434, 193, 270), R(477, 175, 271),
                            R(488, 186, 270), R(502, 198, 259), R(551, 186, 241), R(566, 169, 247),
                            R(585, 163, 247), R(607, 172, 238), R(620, 195, 214) },
                        leg = new[] {
                            R(559, 251, 308, 185), R(593, 249, 320, 177), R(618, 232, 321, 178),
                            R(626, 165, 320), R(664, 162, 318), R(683, 162, 314), R(728, 163, 313),
                            R(759, 151, 320), R(780, 162, 320), R(802, 192, 340), R(843, 184, 351),
                            R(869, 186, 350) },
                        hair = new[] {
                            R(395, 0, 231), R(442, 0, 188), R(478, 0, 179), R(496, 0, 198),
                            R(550, 0, 190), R(566, 0, 173), R(588, 0, 168), R(615, 0, 175) },
                        torso = new[] {
                            R(395, 240, 334, 218), R(414, 266, 336, 187),
                            R(469, 272, 331, 179), R(498, 269, 320, 178), R(533, 255, 319, 176),
                            R(562, 246, 326, 183), R(581, 248, 325, 179) }
                    };
                case "Member4_Step4":
                    return new Pattern
                    {
                        shoulder = new Vector2(211, 450), hand = new Vector2(150, 572),
                        farShoulder = new Vector2(254, 445), farHand = new Vector2(348, 546),
                        farArm = new[] {
                            R(454, 285, 287, 230), R(478, 288, 315, 231), R(500, 281, 342, 245),
                            R(523, 279, 380), R(540, 287, 392), R(565, 303, 390), R(586, 315, 390) },
                        hip = new Vector2(212, 549), ankle = new Vector2(197, 772),
                        arm = new[] {
                            R(419, 203, 218), R(427, 188, 232), R(441, 178, 241), R(462, 166, 239),
                            R(488, 151, 221), R(532, 131, 197), R(548, 110, 189), R(568, 103, 190),
                            R(588, 104, 187), R(603, 122, 173), R(609, 139, 157) },
                        leg = new[] {
                            R(551, 191, 280, 164), R(581, 190, 289, 150), R(603, 172, 280, 152),
                            R(612, 141, 280), R(657, 139, 280), R(695, 130, 279), R(732, 121, 278),
                            R(757, 128, 256), R(770, 130, 248), R(784, 134, 261), R(804, 129, 271),
                            R(842, 130, 272) },
                        torso = new[] {
                            R(419, 211, 303, 196), R(443, 243, 303, 172),
                            R(471, 233, 290, 165), R(490, 221, 282, 162), R(523, 203, 280, 159),
                            R(549, 190, 293, 151), R(576, 191, 291, 149) }
                    };
                case "Member5_Step4":
                    return new Pattern
                    {
                        shoulder = new Vector2(213, 371), hand = new Vector2(155, 553),
                        farShoulder = new Vector2(257, 379), farHand = new Vector2(329, 521),
                        farArm = new[] {
                            R(438, 296, 299, 243), R(460, 298, 316, 249), R(484, 290, 341, 264),
                            R(508, 288, 368), R(532, 294, 368), R(558, 299, 369) },
                        hip = new Vector2(224, 515), ankle = new Vector2(207, 787),
                        arm = new[] {
                            R(337, 205, 220), R(348, 191, 233), R(370, 181, 239), R(394, 175, 235),
                            R(451, 157, 215), R(505, 142, 198), R(515, 135, 196), R(526, 131, 197),
                            R(545, 114, 191), R(563, 113, 188), R(578, 127, 177), R(587, 150, 164) },
                        leg = new[] {
                            R(504, 200, 292, 161), R(541, 194, 301, 159), R(570, 187, 299, 157),
                            R(588, 147, 296), R(639, 146, 292), R(685, 134, 281), R(720, 135, 278),
                            R(745, 128, 293), R(765, 129, 274), R(783, 133, 279), R(805, 142, 283),
                            R(831, 140, 286) },
                        hair = new[] {
                            R(337, 0, 213), R(378, 0, 181), R(442, 0, 164), R(492, 0, 149),
                            R(511, 0, 139), R(523, 0, 129) },
                        torso = new[] {
                            R(337, 216, 332, 197), R(357, 236, 329, 183),
                            R(381, 240, 330, 176), R(412, 231, 323, 163), R(443, 222, 299, 154),
                            R(477, 210, 294, 146), R(497, 202, 285, 143), R(523, 198, 288, 157) }
                    };
                default: return null;
            }
        }
    }
}
