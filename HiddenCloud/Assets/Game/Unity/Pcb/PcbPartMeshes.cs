using System.Collections.Generic;
using Game.Core.Pcb;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Procedural electronic parts. Each is about one unit across, sits on y = 0 and points up +Y; where a part has a
    /// long axis it runs along X. Parts are appended to a <see cref="PcbMeshBuilder"/> through a base transform, so the
    /// same code builds a single tappable part and a whole chunk's worth of scenery.
    /// </summary>
    public static class PcbPartMeshes
    {
        static readonly Color Metal = new Color(0.78f, 0.78f, 0.8f);
        static readonly Color Dark = new Color(0.05f, 0.05f, 0.06f);
        static readonly Matrix4x4 AlongX = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -90f));

        /// <summary>Muted body/accent colours for scenery, so tappable (vivid) parts stand out.</summary>
        public static void DecorColours(PcbPartKind kind, int variant, out Color body, out Color accent)
        {
            switch (kind)
            {
                case PcbPartKind.Chip: body = new Color(0.06f, 0.06f, 0.07f); accent = Metal * 0.8f; break;
                case PcbPartKind.Capacitor: body = Variant(variant, new Color(0.07f, 0.1f, 0.2f), new Color(0.12f, 0.12f, 0.13f)); accent = new Color(0.55f, 0.55f, 0.6f); break;
                case PcbPartKind.Resistor: body = new Color(0.35f, 0.3f, 0.22f); accent = Variant(variant, new Color(0.4f, 0.12f, 0.1f), new Color(0.1f, 0.2f, 0.4f)); break;
                case PcbPartKind.Led: body = new Color(0.25f, 0.25f, 0.28f); accent = new Color(0.4f, 0.4f, 0.42f); break;
                case PcbPartKind.Fuse: body = new Color(0.3f, 0.27f, 0.18f); accent = Metal * 0.7f; break;
                case PcbPartKind.Crystal: body = new Color(0.45f, 0.45f, 0.5f); accent = new Color(0.1f, 0.1f, 0.12f); break;
                default: body = new Color(0.08f, 0.08f, 0.09f); accent = Metal * 0.7f; break;
            }
        }

        static Color Variant(int v, Color a, Color b) => (v & 1) == 0 ? a : b;

        /// <summary>Appends <paramref name="kind"/> to the builder, placed by <paramref name="place"/> and scaled by <paramref name="scale"/>.</summary>
        public static void Append(PcbMeshBuilder b, PcbPartKind kind, Color body, Color accent, Matrix4x4 place)
        {
            switch (kind)
            {
                case PcbPartKind.Resistor: Resistor(b, body, accent, place); break;
                case PcbPartKind.Capacitor: Capacitor(b, body, accent, place); break;
                case PcbPartKind.Led: Led(b, body, accent, place); break;
                case PcbPartKind.Chip: Chip(b, body, accent, place); break;
                case PcbPartKind.Fuse: Fuse(b, body, accent, place); break;
                case PcbPartKind.Crystal: Crystal(b, body, accent, place); break;
                default: Transistor(b, body, accent, place); break;
            }
        }

        /// <summary>A standalone mesh of one part (used for tappable species).</summary>
        public static Mesh BuildSingle(PcbPartKind kind, Color body, Color accent)
        {
            var b = new PcbMeshBuilder();
            Append(b, kind, body, accent, Matrix4x4.identity);
            var m = new Mesh { name = "Pcb_" + kind };
            b.Apply(m);
            return m;
        }

        // ---- parts ------------------------------------------------------------------------------

        static void Resistor(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            // body lies along X; two thin leads, three colour bands
            b.SetTransform(p * Matrix4x4.Translate(new Vector3(-0.28f, 0.17f, 0f)) * AlongX);
            b.Cylinder(Vector3.zero, 0.15f, 0.56f, 12, body, 0.1f);
            for (var i = 0; i < 3; i++)
            {
                b.SetTransform(p * Matrix4x4.Translate(new Vector3(-0.17f + i * 0.14f, 0.17f, 0f)) * AlongX);
                b.Cylinder(Vector3.zero, 0.158f, 0.05f, 12, i == 2 ? Metal * 0.9f : accent, 0.2f);
            }
            b.SetTransform(p);
            b.Box(new Vector3(-0.42f, 0.17f, 0f), new Vector3(0.28f, 0.05f, 0.05f), Metal, 0.9f);
            b.Box(new Vector3(0.42f, 0.17f, 0f), new Vector3(0.28f, 0.05f, 0.05f), Metal, 0.9f);
            b.Box(new Vector3(-0.5f, 0.05f, 0f), new Vector3(0.05f, 0.12f, 0.05f), Metal, 0.9f);
            b.Box(new Vector3(0.5f, 0.05f, 0f), new Vector3(0.05f, 0.12f, 0.05f), Metal, 0.9f);
        }

        static void Capacitor(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            b.SetTransform(p);
            b.Cylinder(new Vector3(0f, 0.02f, 0f), 0.3f, 0.6f, 16, body, 0.35f);
            b.Cylinder(new Vector3(0f, 0.62f, 0f), 0.26f, 0.025f, 16, accent, 0.9f);   // vented top
            b.Box(new Vector3(0.26f, 0.32f, 0f), new Vector3(0.09f, 0.52f, 0.2f), accent, 0.1f); // polarity stripe
            b.Cylinder(new Vector3(0f, 0f, 0f), 0.33f, 0.04f, 16, Dark, 0f);
        }

        static void Led(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            b.SetTransform(p);
            b.Cylinder(new Vector3(0f, 0f, 0f), 0.25f, 0.06f, 14, accent, 0.5f);
            b.Cylinder(new Vector3(0f, 0.06f, 0f), 0.2f, 0.26f, 14, body, 0.8f);
            b.Cylinder(new Vector3(0f, 0.32f, 0f), 0.15f, 0.08f, 14, body * 1.15f, 0.9f);
            b.Cylinder(new Vector3(0f, 0.4f, 0f), 0.08f, 0.04f, 12, Color.Lerp(body, Color.white, 0.5f), 1f);
            b.Box(new Vector3(-0.07f, 0.01f, 0f), new Vector3(0.04f, 0.02f, 0.5f), Metal, 0.9f);
            b.Box(new Vector3(0.07f, 0.01f, 0f), new Vector3(0.04f, 0.02f, 0.5f), Metal, 0.9f);
        }

        static void Chip(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            b.SetTransform(p);
            b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.62f, 0.12f, 0.8f), body, 0.45f);
            b.Cylinder(new Vector3(-0.2f, 0.24f, -0.3f), 0.04f, 0.005f, 8, accent, 0.9f, true); // pin-1 dot
            for (var i = 0; i < 6; i++)
            {
                var z = -0.32f + i * 0.128f;
                b.Box(new Vector3(-0.36f, 0.08f, z), new Vector3(0.14f, 0.03f, 0.06f), accent, 0.9f);
                b.Box(new Vector3(0.36f, 0.08f, z), new Vector3(0.14f, 0.03f, 0.06f), accent, 0.9f);
            }
            b.Box(new Vector3(0.05f, 0.186f, 0.05f), new Vector3(0.3f, 0.005f, 0.04f), accent * 0.7f, 0.2f); // marking
        }

        static void Fuse(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            b.SetTransform(p * Matrix4x4.Translate(new Vector3(-0.32f, 0.18f, 0f)) * AlongX);
            b.Cylinder(Vector3.zero, 0.16f, 0.64f, 14, body, 0.95f);
            b.SetTransform(p * Matrix4x4.Translate(new Vector3(-0.38f, 0.18f, 0f)) * AlongX);
            b.Cylinder(Vector3.zero, 0.18f, 0.14f, 14, accent, 0.95f);
            b.SetTransform(p * Matrix4x4.Translate(new Vector3(0.24f, 0.18f, 0f)) * AlongX);
            b.Cylinder(Vector3.zero, 0.18f, 0.14f, 14, accent, 0.95f);
            b.SetTransform(p);
            b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(0.5f, 0.02f, 0.02f), Dark, 0.3f);
            b.Box(new Vector3(-0.45f, 0.06f, 0f), new Vector3(0.05f, 0.12f, 0.1f), Metal, 0.9f);
            b.Box(new Vector3(0.45f, 0.06f, 0f), new Vector3(0.05f, 0.12f, 0.1f), Metal, 0.9f);
        }

        static void Crystal(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            b.SetTransform(p);
            b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.62f, 0.2f, 0.26f), body, 1f);
            b.Box(new Vector3(0f, 0.245f, 0f), new Vector3(0.5f, 0.012f, 0.14f), accent, 0.2f);
            b.Box(new Vector3(-0.2f, 0.02f, 0f), new Vector3(0.05f, 0.04f, 0.3f), Metal, 0.9f);
            b.Box(new Vector3(0.2f, 0.02f, 0f), new Vector3(0.05f, 0.04f, 0.3f), Metal, 0.9f);
        }

        static void Transistor(PcbMeshBuilder b, Color body, Color accent, Matrix4x4 p)
        {
            b.SetTransform(p);
            b.Cylinder(new Vector3(0f, 0.16f, 0f), 0.22f, 0.4f, 14, body, 0.3f);
            b.Box(new Vector3(0f, 0.36f, 0.16f), new Vector3(0.34f, 0.4f, 0.06f), accent, 0.4f);   // flat front
            for (var i = -1; i <= 1; i++)
                b.Box(new Vector3(i * 0.11f, 0.08f, 0f), new Vector3(0.035f, 0.16f, 0.035f), Metal, 0.9f);
        }

        /// <summary>Which surface point and inward normal a (surface, lane, z) refers to.</summary>
        public static void Place(PcbSurface s, float lane, float z, float width, float height, out Vector3 pos, out Vector3 normal)
        {
            var ax = (width * 0.5f - 0.5f) * lane;
            var ay = height * 0.5f + (height * 0.5f - 0.5f) * lane;
            switch (s)
            {
                case PcbSurface.Floor: pos = new Vector3(ax, 0f, z); normal = Vector3.up; break;
                case PcbSurface.Ceiling: pos = new Vector3(ax, height, z); normal = Vector3.down; break;
                case PcbSurface.LeftWall: pos = new Vector3(-width * 0.5f, ay, z); normal = Vector3.right; break;
                default: pos = new Vector3(width * 0.5f, ay, z); normal = Vector3.left; break;
            }
        }

        /// <summary>Rotation that stands a part on a face (up = inward normal, long axis along the tunnel, then yawed).</summary>
        public static Quaternion Orient(Vector3 normal, float yawRadians) =>
            Quaternion.AngleAxis(yawRadians * Mathf.Rad2Deg, normal) * Quaternion.LookRotation(Vector3.forward, normal);
    }
}
