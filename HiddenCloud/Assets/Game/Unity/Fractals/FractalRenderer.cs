using System.Collections.Generic;
using Game.Core.Sky;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Unity
{
    /// <summary>
    /// Renderer for <see cref="LevelMode.Fractals"/>: one full-screen quad running the Fractal shader, a
    /// background that keeps morphing between catalog looks, and a soft "lens" for every Pattern/Decoy
    /// entity where the look turns into that entity's motif. Plain entities are invisible and never pickable.
    /// </summary>
    public sealed class FractalRenderer : MonoBehaviour, ICloudRenderer
    {
        [SerializeField] Material _material;
        [SerializeField] FractalMotifCatalog _catalog;
        [SerializeField] CloudQuality _quality = CloudQuality.Medium;
        [SerializeField, Min(1f)] float _lensWidth = 10f;
        [SerializeField, Range(0.3f, 1f)] float _pickRadius = 0.8f;
        [SerializeField, Min(0.1f)] float _foundDuration = 1.8f;
        [SerializeField, Min(2f)] float _distance = 800f;

        sealed class View
        {
            public CloudInstance Cloud;
            public FractalMotifCatalog.Entry Motif;
            public Vector3 Center;
            public float Coherence;
            public float Fade;
            public float FoundAt = -1f;
            public float WrongAt = -1f;
            public Vector2 LensCentre;   // p space
            public float LensRadius;     // p space
            public float Weight;
            public bool Visible;
        }

        readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        readonly FractalUniforms _uniforms = new FractalUniforms();
        readonly List<FractalMotifCatalog.Entry> _backgrounds = new List<FractalMotifCatalog.Entry>();
        CloudRenderContext _ctx;
        Material _runtime;
        MeshRenderer _quadRenderer;
        MeshFilter _quadFilter;
        float _blend;
        float _flow;
        float _rot;
        float _morphClock;
        float _zoomSpeed = 0.12f;
        float _morphSeconds = 18f;
        float _glow = 1f;

        /// <summary>0 = motif clearly visible, 1 = barely a tint of the neighbouring fractal.</summary>
        public float ShapeBlend
        {
            get => _blend;
            set => _blend = Mathf.Clamp01(value);
        }

        public CloudQuality Quality
        {
            get => _quality;
            set => _quality = value;
        }

        public void Begin(CloudRenderContext context)
        {
            Clear();
            _ctx = context;
            var theme = context.Theme;
            _zoomSpeed = theme != null ? theme.fractalZoomSpeed : 0.12f;
            _morphSeconds = theme != null ? Mathf.Max(2f, theme.fractalMorphSeconds) : 18f;
            _glow = theme != null ? theme.fractalGlow : 1f;

            _backgrounds.Clear();
            if (_catalog != null && theme != null)
                foreach (var id in theme.fractalBackgrounds)
                {
                    var e = _catalog.Find(id);
                    if (e != null) _backgrounds.Add(e);
                }
            if (_backgrounds.Count == 0 && _catalog != null)
                foreach (var e in _catalog.motifs)
                    if (e != null && e.background) _backgrounds.Add(e);

            if (_runtime == null && _material != null) _runtime = new Material(_material) { name = _material.name + " (runtime)" };
            EnsureQuad(context.Camera);
            _flow = 0f;
            _rot = 0f;
            _morphClock = 0f;
        }

        public void Spawn(CloudInstance cloud)
        {
            // Plain entities have no visual: only patterns and decoys become lenses.
            if (_ctx == null || !cloud.HasShape || _views.ContainsKey(cloud.Id)) return;
            var motif = _catalog != null ? _catalog.Find(cloud.ShapeId) : null;
            if (motif == null)
            {
                Debug.LogWarning($"[HiddenCloud] Fractal motif '{cloud.ShapeId}' is not in the catalog.");
                return;
            }
            _views[cloud.Id] = new View { Cloud = cloud, Motif = motif };
            Sync(cloud, 0f);
        }

        public void Sync(CloudInstance cloud, float coherence)
        {
            if (!_views.TryGetValue(cloud.Id, out var v)) return;
            var t = Time.time;
            var wrong = v.WrongAt >= 0f ? 1f - Mathf.Clamp01((t - v.WrongAt) / 0.45f) : 0f;
            var shake = wrong > 0f ? Mathf.Sin(t * 55f) * wrong * _lensWidth * 0.01f : 0f;
            v.Center = new Vector3(cloud.X + shake, cloud.Y, cloud.Depth);
            v.Cloud = cloud;
            v.Coherence = coherence;
            var far = _ctx.FarDepth;
            var fadeIn = Mathf.Clamp01((far - cloud.Depth) / (far * 0.3f));
            var fadeOut = Mathf.Clamp01((cloud.Depth - _ctx.NearDepth - 2f) / 12f);
            v.Fade = fadeIn * fadeOut;
        }

        void LateUpdate()
        {
            if (_ctx == null || _runtime == null || _quadRenderer == null) return;
            var cam = _ctx.Camera;
            var dt = Time.deltaTime;
            _flow += dt * _zoomSpeed;
            _rot += dt * 0.05f;
            _morphClock += dt;

            // Background: hold a look, then morph to the next (smoothstep), forever.
            FractalParams bgA = default, bgB = default;
            var morph = 0f;
            if (_backgrounds.Count > 0)
            {
                var n = _backgrounds.Count;
                var phase = _morphClock / _morphSeconds;
                var index = Mathf.FloorToInt(phase);
                var f = phase - index;
                bgA = _backgrounds[index % n].parameters;
                bgB = _backgrounds[(index + 1) % n].parameters;
                morph = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.45f) / 0.55f));
            }
            _uniforms.SetMotif(0, bgA);
            _uniforms.SetMorphPartner(bgB, _backgrounds.Count > 1 ? morph : 0f);

            var aspect = cam != null ? cam.aspect : 0.5625f;
            var lens = 0;
            var now = Time.time;
            foreach (var v in _views.Values)
            {
                if (lens >= FractalUniforms.LensCount) break;
                var found = v.FoundAt >= 0f ? Mathf.Clamp01((now - v.FoundAt) / _foundDuration) : 0f;
                var fade = v.Fade * (1f - Mathf.SmoothStep(0f, 1f, (found - 0.3f) / 0.7f));
                v.Visible = false;
                if (fade <= 0.003f || cam == null) continue;
                var vp = cam.WorldToViewportPoint(v.Center);
                if (vp.z <= 0.1f) continue;
                var edge = cam.WorldToViewportPoint(v.Center + cam.transform.right * (_lensWidth * 0.5f));
                var rVpX = Mathf.Abs(edge.x - vp.x);
                var radius = Mathf.Max(0.02f, rVpX * aspect) * (1f + 0.5f * found);
                var coh = Mathf.SmoothStep(0.1f, 1f, found > 0f ? 1f : v.Coherence);
                var w = coh * fade * Mathf.Lerp(0.85f, 0.3f, _blend);
                // One gentle pulse as it is found, then it spreads and fades back into the fractal.
                var pulse = Mathf.Sin(Mathf.Clamp01(found / 0.5f) * Mathf.PI) * 0.8f;
                v.LensCentre = new Vector2((vp.x - 0.5f) * aspect, vp.y - 0.5f);
                // The bell-shaped falloff is narrower than the radius, so the lens reads about half this size.
                v.LensRadius = radius * 2.2f * Mathf.Lerp(1f, 1.5f, _blend);
                v.Weight = w;
                v.Visible = w > 0.05f;
                _uniforms.SetLens(lens++, v.Motif.parameters, v.LensCentre, v.LensRadius, w, pulse);
            }
            _uniforms.ClearLensesFrom(lens);
            _uniforms.Upload(_runtime);
            _runtime.SetFloat("_Flow", _flow);
            _runtime.SetFloat("_Rot", _rot);
            _runtime.SetFloat("_Glow", _glow);
            _runtime.SetFloat("_KU", FractalUniforms.RadialFrequency);
            _runtime.SetFloat("_Iters", _quality == CloudQuality.Low ? 8f : _quality == CloudQuality.High ? 16f : 12f);
        }

        public void MarkFound(int cloudId)
        {
            if (_views.TryGetValue(cloudId, out var v) && v.FoundAt < 0f) v.FoundAt = Time.time;
        }

        public void MarkWrong(int cloudId)
        {
            if (_views.TryGetValue(cloudId, out var v)) v.WrongAt = Time.time;
        }

        public void Despawn(int cloudId) => _views.Remove(cloudId);

        public bool TryPick(Vector2 screenPosition, out int cloudId)
        {
            cloudId = 0;
            var cam = _ctx?.Camera;
            if (cam == null) return false;
            var vp = new Vector2(screenPosition.x / cam.pixelWidth, screenPosition.y / cam.pixelHeight);
            var p = new Vector2((vp.x - 0.5f) * cam.aspect, vp.y - 0.5f);
            View best = null;
            var bestScore = float.MaxValue;
            foreach (var v in _views.Values)
            {
                if (!v.Visible || v.FoundAt >= 0f) continue;
                var d = Vector2.Distance(p, v.LensCentre) / (v.LensRadius * _pickRadius);
                if (d <= 1f && d < bestScore) { bestScore = d; best = v; }
            }
            if (best == null) return false;
            cloudId = best.Cloud.Id;
            return true;
        }

        public bool TryGetCenter(int cloudId, out Vector3 world)
        {
            world = default;
            if (!_views.TryGetValue(cloudId, out var v)) return false;
            world = v.Center;
            return true;
        }

        public void Clear() => _views.Clear();

        void OnDestroy()
        {
            if (_runtime != null) Destroy(_runtime);
        }

        void EnsureQuad(Camera cam)
        {
            if (_quadRenderer == null)
            {
                var go = new GameObject("FractalQuad", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                _quadFilter = go.GetComponent<MeshFilter>();
                _quadRenderer = go.GetComponent<MeshRenderer>();
                _quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _quadRenderer.receiveShadows = false;
                _quadRenderer.lightProbeUsage = LightProbeUsage.Off;
                _quadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _quadRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                var mesh = new Mesh { name = "FractalQuad" };
                mesh.vertices = new[]
                {
                    new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(-1f, 1f, 0f), new Vector3(1f, 1f, 0f),
                };
                mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(4000f, 4000f, 4000f));
                _quadFilter.sharedMesh = mesh;
            }
            _quadRenderer.sharedMaterial = _runtime != null ? _runtime : _material;

            // Parent to the camera, centred, large enough to cover the view with margin.
            var t = _quadRenderer.transform;
            if (cam != null)
            {
                t.SetParent(cam.transform, false);
                var halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * _distance * 1.4f;
                t.localPosition = new Vector3(0f, 0f, _distance);
                t.localRotation = Quaternion.identity;
                t.localScale = new Vector3(halfH * Mathf.Max(1f, cam.aspect) * 1.2f, halfH, 1f);
            }
        }
    }
}
