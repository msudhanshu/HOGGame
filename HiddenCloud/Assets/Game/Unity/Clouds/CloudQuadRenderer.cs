using System.Collections.Generic;
using Game.Core.Sky;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Unity
{
    public enum CloudQuality
    {
        Low = 0,
        Medium = 1,
        High = 2,
    }

    /// <summary>
    /// Clouds as raymarched volumes: one camera-facing quad per cloud drawn with
    /// HiddenCloud/CloudVolume, which marches an ellipsoid of 3D noise (a pattern cloud extrudes
    /// its silhouette instead). Per-cloud values go through MaterialPropertyBlocks on one shared
    /// runtime material; the quad transform stays unscaled so the shader can use object space.
    /// </summary>
    public sealed class CloudQuadRenderer : MonoBehaviour, ICloudRenderer
    {
        [SerializeField] Material _cloudMaterial;
        [SerializeField] CloudQuality _quality = CloudQuality.Medium;
        [SerializeField, Min(1f)] float _plainWidth = 13f;
        [SerializeField, Min(1f)] float _shapeWidth = 17f;
        [Tooltip("Clouds start dissolving this far before the near plane, so they never fill the screen.")]
        [SerializeField, Min(1f)] float _nearFadeDistance = 18f;
        [SerializeField, Range(0.3f, 1f)] float _pickRadius = 0.75f;
        [SerializeField, Min(0.1f)] float _foundDuration = 1.6f;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int ShadeId = Shader.PropertyToID("_Shade");
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int ParamsId = Shader.PropertyToID("_Params");
        static readonly int SeedId = Shader.PropertyToID("_Seed");
        static readonly int RadiiId = Shader.PropertyToID("_Radii");
        static readonly int QuadId = Shader.PropertyToID("_Quad");
        static readonly int SilhouetteId = Shader.PropertyToID("_Silhouette");
        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int StepsId = Shader.PropertyToID("_Steps");
        static readonly int LightStepsId = Shader.PropertyToID("_LightSteps");

        sealed class View
        {
            public CloudInstance Cloud;
            public Transform Tr;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Block;
            public Vector3 Radii;
            public Vector3 Seed;
            public float Width;
            public float Fade;
            public float FoundAt = -1f;
            public float WrongAt = -1f;
            public bool Shaped;
        }

        readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        readonly Stack<View> _pool = new Stack<View>();
        CloudRenderContext _ctx;
        Mesh _quad;
        Material _runtimeMaterial;

        /// <summary>0 = patchy but readable shape, 1 = barely more than a cloud. Live, from the HUD slider.</summary>
        public float ShapeBlend { get; set; }

        public CloudQuality Quality
        {
            get => _quality;
            set
            {
                _quality = value;
                ApplyQuality();
            }
        }

        public void Begin(CloudRenderContext context)
        {
            Clear();
            _ctx = context;
            if (_quad == null) _quad = BuildQuad();
            if (_runtimeMaterial == null && _cloudMaterial != null)
                _runtimeMaterial = new Material(_cloudMaterial) { name = _cloudMaterial.name + " (runtime)" };
            ApplyQuality();
        }

        void ApplyQuality()
        {
            if (_runtimeMaterial == null) return;
            var (steps, light) = _quality switch
            {
                CloudQuality.Low => (8, 2),
                CloudQuality.High => (16, 3),
                _ => (12, 3),
            };
            _runtimeMaterial.SetFloat(StepsId, steps);
            _runtimeMaterial.SetFloat(LightStepsId, light);
        }

        public void Spawn(CloudInstance cloud)
        {
            if (_ctx == null || _views.ContainsKey(cloud.Id)) return;
            var rng = new System.Random(cloud.Seed);
            float R() => (float)rng.NextDouble();

            var sil = cloud.HasShape ? _ctx.Shapes?.Get(cloud.ShapeId) : null;
            var v = _pool.Count > 0 ? _pool.Pop() : NewView();
            v.Cloud = cloud;
            v.Shaped = sil != null;
            v.FoundAt = -1f;
            v.WrongAt = -1f;
            v.Width = (v.Shaped ? _shapeWidth : _plainWidth) * cloud.Scale;
            v.Seed = new Vector3(R() * 4f, R() * 4f, R() * 4f);
            var w = v.Width;
            v.Radii = v.Shaped
                ? new Vector3(w * 0.5f, w * 0.5f, w * 0.28f)
                : new Vector3(w * 0.5f, w * (0.27f + R() * 0.1f), w * (0.32f + R() * 0.12f));

            v.Tr.name = cloud.HasShape ? $"Cloud {cloud.Id} ({cloud.Kind} {cloud.ShapeId})" : $"Cloud {cloud.Id}";
            v.Block.Clear();
            if (sil != null) v.Block.SetTexture(SilhouetteId, sil);
            v.Tr.gameObject.SetActive(true);
            _views[cloud.Id] = v;
            Sync(cloud, 0f);
        }

        public void Sync(CloudInstance cloud, float coherence)
        {
            if (!_views.TryGetValue(cloud.Id, out var v)) return;
            var cam = _ctx.Camera;
            var t = Time.time;

            var wrong = v.WrongAt >= 0f ? 1f - Mathf.Clamp01((t - v.WrongAt) / 0.45f) : 0f;
            var shake = wrong > 0f ? Mathf.Sin(t * 55f) * wrong * v.Width * 0.03f : 0f;
            v.Tr.position = new Vector3(cloud.X + shake, cloud.Y, cloud.Depth);
            if (cam != null) v.Tr.rotation = cam.transform.rotation;

            var far = _ctx.FarDepth;
            var fadeIn = Mathf.Clamp01((far - cloud.Depth) / (far * 0.25f));
            var fadeOut = Mathf.Clamp01((cloud.Depth - _ctx.NearDepth - 3f) / _nearFadeDistance);
            v.Fade = fadeIn * fadeIn * fadeOut;

            var theme = _ctx.Theme;
            var tint = theme != null ? theme.cloudTint : Color.white;
            var shade = theme != null ? theme.cloudShade : new Color(0.6f, 0.66f, 0.8f);
            var alpha = (theme != null ? theme.cloudAlpha : 0.95f) * v.Fade;
            var glowColor = theme != null ? theme.foundGlow : new Color(1f, 0.86f, 0.45f);
            var density = theme != null ? theme.cloudDensity : 0.9f;
            var scatter = theme != null ? theme.cloudScatter : 1f;

            // Found: one gentle glow, then the cloud spreads out, thins and is gone. No second flash.
            var found = v.FoundAt >= 0f ? Mathf.Clamp01((t - v.FoundAt) / _foundDuration) : 0f;
            var glow = 0.4f * Mathf.SmoothStep(0f, 1f, found / 0.35f) * (1f - Mathf.SmoothStep(0f, 1f, (found - 0.45f) / 0.55f));
            alpha *= 1f - Mathf.SmoothStep(0f, 1f, (found - 0.25f) / 0.75f);
            density *= 1f - 0.7f * found;
            const float dissolve = 0f;

            var coh = v.Shaped ? Mathf.Clamp01(coherence) : 0f;
            if (v.FoundAt >= 0f) coh = 1f;
            var breathe = 1f + 0.02f * Mathf.Sin(t * 0.4f + cloud.Seed);
            var radii = v.Radii * breathe * (1f + 0.9f * found);
            var quadHalf = Mathf.Max(radii.x, radii.y) * 1.08f;

            v.Block.SetColor(TintId, tint);
            v.Block.SetColor(ShadeId, shade);
            v.Block.SetColor(GlowId, new Color(glowColor.r, glowColor.g, glowColor.b, glow));
            v.Block.SetVector(ParamsId, new Vector4(coh, alpha, v.Shaped ? 1f : 0f, dissolve));
            v.Block.SetVector(SeedId, new Vector4(v.Seed.x, v.Seed.y, v.Seed.z, density));
            v.Block.SetVector(RadiiId, new Vector4(radii.x, radii.y, radii.z, scatter));
            v.Block.SetVector(QuadId, new Vector4(quadHalf, 0f, 0f, 0f));
            v.Block.SetVector(ShapeId, new Vector4(ShapeBlend, 0f, 0f, 0f));
            v.Mr.SetPropertyBlock(v.Block);
            // Bounds must cover the enlarged quad or the renderer gets culled.
            v.Mr.localBounds = new Bounds(Vector3.zero, new Vector3(quadHalf * 2f, quadHalf * 2f, radii.z * 2f));

            if (found >= 1f) v.Tr.gameObject.SetActive(false);
        }

        public void MarkFound(int cloudId)
        {
            if (_views.TryGetValue(cloudId, out var v) && v.FoundAt < 0f) v.FoundAt = Time.time;
        }

        public void MarkWrong(int cloudId)
        {
            if (_views.TryGetValue(cloudId, out var v)) v.WrongAt = Time.time;
        }

        public void Despawn(int cloudId)
        {
            if (!_views.TryGetValue(cloudId, out var v)) return;
            _views.Remove(cloudId);
            v.Tr.gameObject.SetActive(false);
            v.Cloud = null;
            _pool.Push(v);
        }

        public bool TryPick(Vector2 screenPosition, out int cloudId)
        {
            cloudId = 0;
            var cam = _ctx?.Camera;
            if (cam == null) return false;
            var pxPerUnitAt1 = cam.pixelHeight / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));

            View bestShaped = null, bestPlain = null;
            var bestShapedScore = float.MaxValue;
            var bestPlainDepth = float.MaxValue;
            foreach (var v in _views.Values)
            {
                if (v.FoundAt >= 0f || v.Fade < 0.2f) continue;
                var sp = cam.WorldToScreenPoint(v.Tr.position);
                if (sp.z <= 0.1f) continue;
                var radiusPx = v.Width * 0.5f * _pickRadius * pxPerUnitAt1 / sp.z;
                var d = Vector2.Distance(screenPosition, sp) / radiusPx;
                if (d > 1f) continue;
                if (v.Shaped)
                {
                    if (d < bestShapedScore) { bestShapedScore = d; bestShaped = v; }
                }
                else if (sp.z < bestPlainDepth) { bestPlainDepth = sp.z; bestPlain = v; }
            }

            var hit = bestShaped ?? bestPlain;
            if (hit == null) return false;
            cloudId = hit.Cloud.Id;
            return true;
        }

        public bool TryGetCenter(int cloudId, out Vector3 world)
        {
            world = default;
            if (!_views.TryGetValue(cloudId, out var v)) return false;
            world = v.Tr.position;
            return true;
        }

        public void Clear()
        {
            var ids = new List<int>(_views.Keys);
            foreach (var id in ids) Despawn(id);
        }

        void OnDestroy()
        {
            if (_runtimeMaterial != null) Destroy(_runtimeMaterial);
        }

        View NewView()
        {
            var go = new GameObject("Cloud", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _quad;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _runtimeMaterial != null ? _runtimeMaterial : _cloudMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.allowOcclusionWhenDynamic = false;
            go.SetActive(false);
            return new View { Tr = go.transform, Mr = mr, Block = new MaterialPropertyBlock() };
        }

        /// <summary>Unit quad; the shader scales it by _Quad so the transform can stay unscaled.</summary>
        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "CloudVolumeQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
            };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.bounds = new Bounds(Vector3.zero, new Vector3(60f, 60f, 30f));
            return m;
        }
    }
}
