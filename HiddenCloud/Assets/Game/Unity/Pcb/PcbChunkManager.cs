using System;
using System.Collections.Generic;
using Game.Core.Pcb;
using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Endless PCB corridor from a small pool of chunks. Each chunk is four board faces (floor, ceiling, two walls) drawn
    /// by the procedural <c>HiddenCloud/PcbBoard</c> shader plus one merged mesh of scenery parts. When the camera has
    /// passed the rearmost chunk it leap-frogs to the front and gets a fresh scenery layout - no allocation churn,
    /// no instantiate/destroy at runtime.
    ///
    /// Tuning (set via <see cref="Configure"/> from the theme): <see cref="ChunkLength"/>, <see cref="PoolSize"/>,
    /// decor density. Hook: <see cref="ChunkRecycled"/>.
    /// </summary>
    public sealed class PcbChunkManager : MonoBehaviour
    {
        sealed class Chunk
        {
            public int Index;
            public Transform Root;
            public readonly MeshRenderer[] Faces = new MeshRenderer[4];
            public readonly MaterialPropertyBlock[] FaceBlocks = new MaterialPropertyBlock[4];
            public MeshFilter DecorFilter;
            public Mesh DecorMesh;
        }

        static readonly int ZBaseId = Shader.PropertyToID("_ZBase");
        static readonly int SaltId = Shader.PropertyToID("_Salt");
        const float WrapMetres = 4096f;

        /// <summary>Raised when a chunk jumps to the front: (chunk index now at the front, chunk start z).</summary>
        public event Action<int, float> ChunkRecycled;

        public float ChunkLength { get; private set; } = 32f;
        public int PoolSize { get; private set; } = 6;
        /// <summary>Index of the chunk at the front (furthest ahead).</summary>
        public int FrontIndex { get; private set; }
        public int RearIndex => _chunks.Count > 0 ? _chunks[0].Index : 0;
        public IReadOnlyList<int> ActiveIndices
        {
            get { _indices.Clear(); foreach (var c in _chunks) _indices.Add(c.Index); return _indices; }
        }

        readonly List<Chunk> _chunks = new List<Chunk>();
        readonly List<int> _indices = new List<int>();
        readonly List<PcbDecor> _layout = new List<PcbDecor>(128);
        readonly PcbMeshBuilder _builder = new PcbMeshBuilder();
        readonly Mesh[] _faceMeshes = new Mesh[2]; // [0] horizontal faces, [1] vertical faces
        Material _boardMat;
        Material _partsMat;
        float _width, _height, _density;
        int _seed;
        float _recycleBehind = 8f;

        /// <summary>Builds the pool with chunk <c>-1</c> behind the camera and the rest ahead.</summary>
        public void Begin(Material board, Material parts, float chunkLength, int poolSize, float width, float height,
            float decorDensity, int seed)
        {
            Clear();
            _boardMat = board;
            _partsMat = parts;
            ChunkLength = Mathf.Max(8f, chunkLength);
            PoolSize = Mathf.Clamp(poolSize, 3, 12);
            _width = width;
            _height = height;
            _density = decorDensity;
            _seed = seed;

            _faceMeshes[0] = FaceQuad(_width, ChunkLength);
            _faceMeshes[1] = FaceQuad(_height, ChunkLength);

            for (var i = 0; i < PoolSize; i++)
            {
                var chunk = CreateChunk();
                Fill(chunk, i - 1);
                _chunks.Add(chunk);
            }
            FrontIndex = PoolSize - 2;
        }

        public void Clear()
        {
            foreach (var c in _chunks)
            {
                if (c.Root != null) Destroy(c.Root.gameObject);
                if (c.DecorMesh != null) Destroy(c.DecorMesh);
            }
            _chunks.Clear();
            for (var i = 0; i < _faceMeshes.Length; i++)
                if (_faceMeshes[i] != null) { Destroy(_faceMeshes[i]); _faceMeshes[i] = null; }
        }

        void OnDestroy() => Clear();

        /// <summary>Call every frame with the camera's z. Recycles any chunk that is fully behind it.</summary>
        public void Tick(float cameraZ)
        {
            if (_chunks.Count == 0) return;
            while (_chunks.Count > 0)
            {
                var rear = _chunks[0];
                if ((rear.Index + 1) * ChunkLength >= cameraZ - _recycleBehind) break;
                _chunks.RemoveAt(0);
                FrontIndex++;
                Fill(rear, FrontIndex);
                _chunks.Add(rear);
                ChunkRecycled?.Invoke(FrontIndex, FrontIndex * ChunkLength);
            }
        }

        // ---- chunk construction -----------------------------------------------------------------

        Chunk CreateChunk()
        {
            var c = new Chunk { Root = new GameObject("PcbChunk").transform };
            c.Root.SetParent(transform, false);
            for (var f = 0; f < 4; f++)
            {
                var go = new GameObject("Face" + f, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(c.Root, false);
                go.GetComponent<MeshFilter>().sharedMesh = _faceMeshes[f < 2 ? 0 : 1];
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _boardMat;
                Quiet(mr);
                c.Faces[f] = mr;
                c.FaceBlocks[f] = new MaterialPropertyBlock();
            }
            var decor = new GameObject("Decor", typeof(MeshFilter), typeof(MeshRenderer));
            decor.transform.SetParent(c.Root, false);
            c.DecorMesh = new Mesh { name = "PcbDecor" };
            c.DecorMesh.MarkDynamic();
            c.DecorFilter = decor.GetComponent<MeshFilter>();
            c.DecorFilter.sharedMesh = c.DecorMesh;
            var dr = decor.GetComponent<MeshRenderer>();
            dr.sharedMaterial = _partsMat;
            Quiet(dr);
            return c;
        }

        void Fill(Chunk c, int index)
        {
            c.Index = index;
            var z0 = index * ChunkLength;
            c.Root.localPosition = Vector3.zero;

            // faces: the quad's front side (local -Z) points into the corridor, local +Y runs along the tunnel
            PlaceFace(c, (int)PcbSurface.Floor, new Vector3(0f, 0f, z0), Vector3.up);
            PlaceFace(c, (int)PcbSurface.Ceiling, new Vector3(0f, _height, z0), Vector3.down);
            PlaceFace(c, (int)PcbSurface.LeftWall, new Vector3(-_width * 0.5f, _height * 0.5f, z0), Vector3.right);
            PlaceFace(c, (int)PcbSurface.RightWall, new Vector3(_width * 0.5f, _height * 0.5f, z0), Vector3.left);

            var zBase = Mod(z0, WrapMetres);
            for (var f = 0; f < 4; f++)
            {
                var mpb = c.FaceBlocks[f];
                mpb.SetFloat(ZBaseId, zBase);
                mpb.SetFloat(SaltId, (_seed % 97) * 0.173f + f * 7.31f);
                c.Faces[f].SetPropertyBlock(mpb);
            }

            // scenery
            PcbChunkLayout.Generate(_seed, index, ChunkLength, _density, _layout);
            _builder.Clear();
            foreach (var d in _layout)
            {
                PcbPartMeshes.Place(d.Surface, d.Lane, z0 + d.Z, _width, _height, out var pos, out var n);
                PcbPartMeshes.DecorColours(d.Kind, d.Variant, out var body, out var accent);
                var xf = Matrix4x4.TRS(pos, PcbPartMeshes.Orient(n, d.Yaw), Vector3.one * d.Scale);
                PcbPartMeshes.Append(_builder, d.Kind, body, accent, xf);
            }
            _builder.Apply(c.DecorMesh);
        }

        void PlaceFace(Chunk c, int face, Vector3 position, Vector3 normal)
        {
            var t = c.Faces[face].transform;
            t.localPosition = position;
            t.localRotation = Quaternion.LookRotation(-normal, Vector3.forward); // quad front side is local -Z
        }

        /// <summary>A quad spanning x in [-w/2, w/2] and y in [0, len]; uv is in metres; tangent runs along u (w = -1 so cross(n,t) gives +v).</summary>
        static Mesh FaceQuad(float w, float len)
        {
            var m = new Mesh { name = "PcbFace" };
            var hw = w * 0.5f;
            m.SetVertices(new[] { new Vector3(-hw, 0f, 0f), new Vector3(-hw, len, 0f), new Vector3(hw, len, 0f), new Vector3(hw, 0f, 0f) });
            m.SetUVs(0, new[] { new Vector2(-hw, 0f), new Vector2(-hw, len), new Vector2(hw, len), new Vector2(hw, 0f) });
            m.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            m.SetTangents(new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.bounds = new Bounds(new Vector3(0f, len * 0.5f, 0f), new Vector3(w, len, 0.1f));
            return m;
        }

        static float Mod(float v, float m) { var r = v % m; return r < 0f ? r + m : r; }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
    }
}
