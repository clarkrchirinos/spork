using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.Cell
{
    /// The corners and faces of something before it is a mesh. Unlike a mesh, this can be worked out on any of the computer's
    /// cores, so it can be ready before it is needed.
    public class Shape
    {
        public string name;
        public Vector3[] verts, normals;
        public int[] tris;
        /// Only when it was sculpted (see Sculpt): its colours, how it shines, and the place on the thing itself.
        public Color[] colors;
        public Vector4[] skins, rests;

        public Shape(string name, Vector3[] verts, int[] tris)
        {
            this.name = name;
            this.verts = verts;
            this.tris = tris;
        }

        /// Works out which way every corner faces: the way of all the faces round it, the big ones counting for more. (What
        /// Mesh.RecalculateNormals does.)
        public Shape Smooth()
        {
            normals = new Vector3[verts.Length];
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                normals[a] += n;
                normals[b] += n;
                normals[c] += n;
            }
            for (int i = 0; i < normals.Length; i++)
            {
                float m = normals[i].magnitude;
                normals[i] = m > 1e-12f ? normals[i] / m : Vector3.zero;
            }
            return this;
        }

        /// The mesh of it. (Not on another core.)
        public Mesh Make(Vector2[] uv = null)
        {
            var m = new Mesh { name = name };
            if (verts.Length > 65000) m.indexFormat = IndexFormat.UInt32;
            m.vertices = verts;
            if (normals != null) m.normals = normals;
            if (uv != null) m.uv = uv;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct Four
        {
            public ushort x, y, z, w;
            public Four(float x, float y, float z, float w)
            {
                this.x = Mathf.FloatToHalf(x);
                this.y = Mathf.FloatToHalf(y);
                this.z = Mathf.FloatToHalf(z);
                this.w = Mathf.FloatToHalf(w);
            }
        }

        /// The colours and the rest in half the room, as they go to the graphics card.
        internal Four[] smallColors, smallSkins, smallRests;

        public Shape Shrink()
        {
            smallColors = new Four[verts.Length];
            smallSkins = new Four[verts.Length];
            smallRests = new Four[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var (c, s, r) = (colors[i], skins[i], rests[i]);
                smallColors[i] = new Four(c.r, c.g, c.b, c.a);
                smallSkins[i] = new Four(s.x, s.y, s.z, s.w);
                smallRests[i] = new Four(r.x, r.y, r.z, r.w);
            }
            return this;
        }
    }

    /// Many sculpted shapes, each put down in many places, joined into one mesh. All but the last step can be done on any core.
    public class Joined
    {
        public readonly string name;
        /// Only colours: leaves need nothing else (see SeaPlant.shader).
        readonly bool plain;
        readonly List<(Shape shape, Matrix4x4 at)> parts = new List<(Shape, Matrix4x4)>();

        [StructLayout(LayoutKind.Sequential)]
        struct Plain { public Vector3 at, normal; public Shape.Four color; }
        [StructLayout(LayoutKind.Sequential)]
        struct Full { public Vector3 at, normal; public Shape.Four color, skin, rest; }

        static readonly VertexAttributeDescriptor[] PlainRow =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float16, 4)
        };
        static readonly VertexAttributeDescriptor[] FullRow =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4)
        };

        // (Not in C#'s own memory: these are tens of megabytes, and making room for them there would halt the game.)
        NativeArray<Plain> plains;
        NativeArray<Full> fulls;
        NativeArray<int> tris;
        Vector3 low, high;
        public int Corners { get; private set; }
        /// The room it takes up.
        public Bounds Room { get { var b = new Bounds(); if (Corners > 0) b.SetMinMax(low, high); return b; } }

        public Joined(string name, bool plain)
        {
            this.name = name;
            this.plain = plain;
        }

        public void Add(Shape shape, Matrix4x4 at) => parts.Add((shape, at));

        /// Puts all of them together. (The shapes have to be smooth and shrunk.)
        public Joined Work()
        {
            int corners = 0, sides = 0;
            foreach (var (shape, _) in parts) { corners += shape.verts.Length; sides += shape.tris.Length; }
            Corners = corners;
            if (plain) plains = new NativeArray<Plain>(corners, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            else fulls = new NativeArray<Full>(corners, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            tris = new NativeArray<int>(sides, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            low = Vector3.positiveInfinity;
            high = Vector3.negativeInfinity;
            int v = 0, t = 0;
            foreach (var (shape, at) in parts)
            {
                for (int i = 0; i < shape.tris.Length; i++) tris[t++] = v + shape.tris[i];
                for (int i = 0; i < shape.verts.Length; i++, v++)
                {
                    var p = at.MultiplyPoint3x4(shape.verts[i]);
                    var n = at.MultiplyVector(shape.normals[i]).normalized;
                    low = Vector3.Min(low, p);
                    high = Vector3.Max(high, p);
                    if (plain) plains[v] = new Plain { at = p, normal = n, color = shape.smallColors[i] };
                    else fulls[v] = new Full { at = p, normal = n, color = shape.smallColors[i], skin = shape.smallSkins[i], rest = shape.smallRests[i] };
                }
            }
            parts.Clear();
            return this;
        }

        /// Hands it to the graphics card. (Not on another core, and only once: nothing of it is kept here.)
        public Mesh Make()
        {
            const MeshUpdateFlags quick = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
            var m = new Mesh { name = name };
            m.SetVertexBufferParams(Corners, plain ? PlainRow : FullRow);
            if (plain) m.SetVertexBufferData(plains, 0, 0, Corners, 0, quick); else m.SetVertexBufferData(fulls, 0, 0, Corners, 0, quick);
            m.SetIndexBufferParams(tris.Length, IndexFormat.UInt32);
            m.SetIndexBufferData(tris, 0, 0, tris.Length, quick);
            var bounds = Room;
            m.subMeshCount = 1;
            m.SetSubMesh(0, new SubMeshDescriptor(0, tris.Length) { bounds = bounds, firstVertex = 0, vertexCount = Corners }, quick);
            m.bounds = bounds;
            Free();
            m.UploadMeshData(true);
            return m;
        }

        void Free()
        {
            if (plains.IsCreated) plains.Dispose();
            if (fulls.IsCreated) fulls.Dispose();
            if (tris.IsCreated) tris.Dispose();
        }

        /// (When it was worked out but never needed.)
        ~Joined() => Free();
    }
}
