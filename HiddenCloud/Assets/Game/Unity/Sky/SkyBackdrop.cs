using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Unity
{
    /// <summary>
    /// World-fixed theme backdrop (the camera only sways at the origin): a far gradient/nebula plane,
    /// bright twinkling stars, a sun with god rays, and a rainbow. Also publishes the sun's screen
    /// position to the cloud shader every frame.
    /// </summary>
    public sealed class SkyBackdrop : MonoBehaviour
    {
        [SerializeField] Material _backdropMaterial;
        [SerializeField] Material _starMaterial;
        [SerializeField] Material _raysMaterial;
        [SerializeField] Material _rainbowMaterial;
        [SerializeField] Material _planetMaterial;
        [SerializeField] Material[] _galaxyMaterials;
        [SerializeField, Min(10f)] float _distance = 900f;

        static readonly int SunDirId = Shader.PropertyToID("_HC_SunDir");
        static readonly int SunScreenId = Shader.PropertyToID("_HC_SunScreen");
        static readonly int SunColorId = Shader.PropertyToID("_HC_SunColor");
        static readonly int SunWorldDirId = Shader.PropertyToID("_HC_SunWorldDir");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        SkyThemeAsset _theme;
        Camera _cam;
        MeshFilter _plane;
        MeshRenderer _planeMr;
        Material _planeMat;
        ParticleSystem _stars;
        ParticleSystem.Particle[] _starBuf;
        float[] _starPhase;
        Color _starColor;
        int _starCount;
        Transform _sun;
        MeshRenderer _sunGlow;
        MeshRenderer _sunCore;
        MeshRenderer _rays;
        Material _raysMat;
        MeshRenderer _rainbow;
        Material _rainbowMat;
        readonly System.Collections.Generic.List<MeshRenderer> _planets = new System.Collections.Generic.List<MeshRenderer>();
        readonly System.Collections.Generic.List<Material> _planetMats = new System.Collections.Generic.List<Material>();
        readonly System.Collections.Generic.List<MeshRenderer> _galaxies = new System.Collections.Generic.List<MeshRenderer>();
        Mesh _quad;

        public void Apply(SkyThemeAsset theme, Camera cam)
        {
            if (theme == null || cam == null) return;
            _theme = theme;
            _cam = cam;
            transform.SetParent(null, false);
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.skyHorizon;
            if (cam.farClipPlane < _distance + 100f) cam.farClipPlane = _distance + 100f;
            if (_quad == null) _quad = Quad();

            BuildPlane(theme, cam);
            BuildStars(theme);
            BuildSun(theme);
            BuildRainbow(theme);
            BuildPlanets(theme);
            BuildGalaxies(theme);
            PublishSun();
        }

        void Update()
        {
            if (_theme == null) return;
            PublishSun();
            if (_stars != null && _starCount > 0)
            {
                var t = Time.time;
                for (var i = 0; i < _starCount; i++)
                {
                    var c = _starColor;
                    c.a *= 0.5f + 0.5f * Mathf.Sin(t * (0.5f + _starPhase[i] * 0.2f) + _starPhase[i]);
                    _starBuf[i].startColor = c;
                }
                _stars.SetParticles(_starBuf, _starCount);
            }
            if (_rays != null && _rays.gameObject.activeSelf)
                _rays.transform.Rotate(0f, 0f, Time.deltaTime * 0.6f, Space.Self);
            for (var i = 0; i < _galaxies.Count; i++)
                if (_galaxies[i].gameObject.activeSelf)
                    _galaxies[i].transform.Rotate(0f, 0f, Time.deltaTime * (i % 2 == 0 ? 0.25f : -0.18f), Space.Self);
        }

        void PublishSun()
        {
            var has = _theme.HasSun ? 1f : 0f;
            var dir = _theme.sunDirection.sqrMagnitude > 1e-4f ? _theme.sunDirection.normalized : Vector3.forward;
            var vp = _cam.WorldToViewportPoint(_cam.transform.position + dir * 500f);
            var inFront = vp.z > 0f ? 1f : 0f;
            var sdir = new Vector2((vp.x - 0.5f) * _cam.aspect, vp.y - 0.5f);
            if (sdir.sqrMagnitude < 1e-4f) sdir = Vector2.up;
            sdir.Normalize();
            if (inFront < 0.5f) sdir = -sdir;
            Shader.SetGlobalVector(SunDirId, new Vector4(sdir.x, sdir.y, has, 0f));
            Shader.SetGlobalVector(SunScreenId, new Vector4(vp.x, vp.y, _cam.aspect, inFront));
            var c = _theme.sunColor * _theme.sunStrength;
            Shader.SetGlobalVector(SunColorId, new Vector4(c.r, c.g, c.b, 1f));
            Shader.SetGlobalVector(SunWorldDirId, new Vector4(dir.x, dir.y, dir.z, 0f));
        }

        // ---- pieces -----------------------------------------------------------------------------

        void BuildPlane(SkyThemeAsset theme, Camera cam)
        {
            if (_plane == null)
            {
                var go = new GameObject("SkyPlane", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                _plane = go.GetComponent<MeshFilter>();
                _planeMr = go.GetComponent<MeshRenderer>();
                Quiet(_planeMr);
                _planeMat = new Material(_backdropMaterial) { name = "SkyPlane (instance)" };
                _planeMr.sharedMaterial = _planeMat;
            }

            var halfH = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * _distance * 1.45f;
            var halfW = halfH * 1.3f;
            var mesh = _plane.sharedMesh != null ? _plane.sharedMesh : new Mesh { name = "SkyPlane" };
            mesh.Clear();
            mesh.vertices = new[]
            {
                new Vector3(-halfW, -halfH, _distance), new Vector3(halfW, -halfH, _distance),
                new Vector3(-halfW, 0f, _distance), new Vector3(halfW, 0f, _distance),
                new Vector3(-halfW, halfH, _distance), new Vector3(halfW, halfH, _distance),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0.5f),
                new Vector2(1f, 0.5f), new Vector2(0f, 1f), new Vector2(1f, 1f),
            };
            var bottom = Color.Lerp(theme.skyHorizon, theme.skyTop, 0.3f);
            mesh.colors = new[] { bottom, bottom, theme.skyHorizon, theme.skyHorizon, theme.skyTop, theme.skyTop };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5 };
            mesh.RecalculateBounds();
            _plane.sharedMesh = mesh;

            _planeMat.SetColor("_ColorA", theme.nebulaA);
            _planeMat.SetColor("_ColorB", theme.nebulaB);
            _planeMat.SetColor("_ColorC", theme.nebulaC);
            _planeMat.SetFloat("_Strength", theme.nebulaStrength);
            _planeMat.SetFloat("_Scale", theme.nebulaScale);
            _planeMat.SetFloat("_Stars", theme.fineStars);
        }

        void BuildStars(SkyThemeAsset theme)
        {
            _starCount = theme.starCount;
            _starColor = theme.starColor;
            if (_stars == null)
            {
                var go = new GameObject("Stars");
                go.transform.SetParent(transform, false);
                _stars = go.AddComponent<ParticleSystem>();
                _stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _stars.main;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = 1000f;
                main.startSpeed = 0f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var emission = _stars.emission;
                emission.enabled = false;
                var shape = _stars.shape;
                shape.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = _starMaterial;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.maxParticleSize = 1f;
                Quiet(r);
            }
            _stars.gameObject.SetActive(_starCount > 0);
            if (_starCount == 0) return;
            var m = _stars.main;
            m.maxParticles = Mathf.Max(m.maxParticles, _starCount);
            _stars.Play();

            var rng = new System.Random((int)theme.id * 7919 + 17);
            _starBuf = new ParticleSystem.Particle[_starCount];
            _starPhase = new float[_starCount];
            var dist = _distance * 0.85f;
            for (var i = 0; i < _starCount; i++)
            {
                var dir = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f,
                    0.55f + (float)rng.NextDouble()).normalized;
                var big = rng.NextDouble() < 0.07;
                _starBuf[i].position = dir * dist;
                _starBuf[i].startSize = theme.starSize * dist * 0.004f * (big ? 2.4f : 0.5f + (float)rng.NextDouble());
                _starBuf[i].startColor = theme.starColor;
                _starBuf[i].remainingLifetime = 1000f;
                _starBuf[i].startLifetime = 1000f;
                _starPhase[i] = (float)rng.NextDouble() * 6.28f;
            }
            _stars.SetParticles(_starBuf, _starCount);
        }

        void BuildSun(SkyThemeAsset theme)
        {
            if (_sun == null)
            {
                _sun = new GameObject("Sun").transform;
                _sun.SetParent(transform, false);
                _rays = QuadRenderer("Rays", _sun, _raysMaterial);
                _raysMat = new Material(_raysMaterial) { name = "Rays (instance)" };
                _rays.sharedMaterial = _raysMat;
                _sunGlow = QuadRenderer("Glow", _sun, _starMaterial);
                _sunCore = QuadRenderer("Core", _sun, _starMaterial);
            }
            _sun.gameObject.SetActive(theme.HasSun);
            if (!theme.HasSun) return;

            var dir = theme.sunDirection.sqrMagnitude > 1e-4f ? theme.sunDirection.normalized : Vector3.forward;
            var d = _distance * 0.75f;
            _sun.position = dir * d;
            _sun.rotation = Quaternion.LookRotation(dir);

            var size = d * 1.9f;
            _rays.transform.localPosition = new Vector3(0f, 0f, 2f);
            _rays.transform.localScale = new Vector3(size, size, 1f);
            _raysMat.SetColor("_Color", theme.sunColor * theme.sunStrength);
            _raysMat.SetFloat("_Intensity", theme.rayStrength);
            _raysMat.SetFloat("_Core", 0.9f * theme.sunStrength);

            var block = new MaterialPropertyBlock();
            _sunGlow.transform.localPosition = new Vector3(0f, 0f, 1f);
            _sunGlow.transform.localScale = Vector3.one * d * 0.3f;
            block.SetColor(BaseColorId, theme.sunColor * (0.9f * theme.sunStrength));
            _sunGlow.SetPropertyBlock(block);

            _sunCore.transform.localScale = Vector3.one * d * 0.08f;
            block.SetColor(BaseColorId, Color.Lerp(theme.sunColor, Color.white, 0.6f) * (3f * theme.sunStrength));
            _sunCore.SetPropertyBlock(block);
        }

        void BuildRainbow(SkyThemeAsset theme)
        {
            if (_rainbow == null)
            {
                _rainbow = QuadRenderer("Rainbow", transform, _rainbowMaterial);
                _rainbowMat = new Material(_rainbowMaterial) { name = "Rainbow (instance)" };
                _rainbow.sharedMaterial = _rainbowMat;
            }
            var show = theme.rainbowAlpha > 0.001f;
            _rainbow.gameObject.SetActive(show);
            if (!show) return;

            // Opposite side from the sun, low in the view, arc rising from the horizon.
            var sunX = theme.sunDirection.x;
            var d = _distance * 0.8f;
            var w = d * 1.5f;
            _rainbow.transform.position = new Vector3(-Mathf.Sign(sunX) * d * 0.22f, -d * 0.62f + w * 0.5f * 0f, d);
            _rainbow.transform.rotation = Quaternion.identity;
            _rainbow.transform.localScale = new Vector3(w, w * 0.6f, 1f);
            _rainbowMat.SetFloat("_Alpha", theme.rainbowAlpha);
        }

        void BuildPlanets(SkyThemeAsset theme)
        {
            var rng = new System.Random((int)theme.id * 31 + 5);
            for (var i = 0; i < 3; i++)
            {
                if (_planets.Count <= i)
                {
                    var mr = QuadRenderer("Planet " + i, transform, _planetMaterial);
                    var mat = _planetMaterial != null ? new Material(_planetMaterial) { name = "Planet (instance)" } : null;
                    if (mat != null) mr.sharedMaterial = mat;
                    _planets.Add(mr);
                    _planetMats.Add(mat);
                }
                var show = i < theme.planetCount && _planetMats[i] != null;
                _planets[i].gameObject.SetActive(show);
                if (!show) continue;
                var d = _distance * (0.55f + 0.15f * i);
                // Fixed slots well apart (upper-left, lower-left, upper-centre), with a little jitter;
                // the right side is the target strip.
                var slot = i == 0 ? new Vector2(-0.2f, 0.42f) : i == 1 ? new Vector2(-0.12f, -0.48f) : new Vector2(0.05f, 0.6f);
                slot += new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.08f;
                var pos = new Vector3(slot.x, slot.y, 1f).normalized * d;
                _planets[i].transform.position = pos;
                _planets[i].transform.rotation = Quaternion.LookRotation(pos);
                var size = d * (0.045f + 0.06f * (float)rng.NextDouble());
                _planets[i].transform.localScale = new Vector3(size, size, 1f);
                var hueShift = (float)rng.NextDouble();
                _planetMats[i].SetColor("_ColorA", Color.Lerp(theme.planetA, theme.planetAtmosphere, hueShift * 0.4f));
                _planetMats[i].SetColor("_ColorB", theme.planetB);
                _planetMats[i].SetColor("_Atmo", theme.planetAtmosphere);
                _planetMats[i].SetFloat("_Bands", 4f + 6f * (float)rng.NextDouble());
            }
        }

        void BuildGalaxies(SkyThemeAsset theme)
        {
            var rng = new System.Random((int)theme.id * 47 + 9);
            var n = _galaxyMaterials != null ? _galaxyMaterials.Length : 0;
            for (var i = 0; i < 3; i++)
            {
                if (_galaxies.Count <= i)
                    _galaxies.Add(QuadRenderer("Galaxy " + i, transform, n > 0 ? _galaxyMaterials[i % n] : null));
                var show = i < theme.galaxyCount && n > 0;
                _galaxies[i].gameObject.SetActive(show);
                if (!show) continue;
                var d = _distance * 0.9f;
                var ang = (float)rng.NextDouble() * 6.28f;
                var off = 0.25f + 0.45f * (float)rng.NextDouble();
                var pos = new Vector3(Mathf.Cos(ang) * off, Mathf.Sin(ang) * off * 1.4f, 1f).normalized * d;
                _galaxies[i].transform.position = pos;
                _galaxies[i].transform.rotation = Quaternion.LookRotation(pos) * Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
                var size = d * (0.12f + 0.16f * (float)rng.NextDouble());
                _galaxies[i].transform.localScale = new Vector3(size, size * (0.45f + 0.45f * (float)rng.NextDouble()), 1f);
            }
        }

        // ---- helpers ----------------------------------------------------------------------------

        MeshRenderer QuadRenderer(string name, Transform parent, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = _quad;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            Quiet(mr);
            return mr;
        }

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        static Mesh Quad()
        {
            var m = new Mesh { name = "BackdropQuad" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
            };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateBounds();
            return m;
        }
    }
}
