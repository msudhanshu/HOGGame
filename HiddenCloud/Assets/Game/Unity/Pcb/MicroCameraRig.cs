using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// First-person "macro probe" camera for the PCB corridor. It does not decide how fast the ride goes (the rules
    /// session does); it places the camera on the corridor centre line at a given distance and adds an organic
    /// Perlin-noise sway so the glide feels hand-held, plus a speed-up ease curve for the start of a run.
    /// </summary>
    public sealed class MicroCameraRig : MonoBehaviour
    {
        [Header("Easing")]
        [Tooltip("Speed multiplier over the first seconds of a run (x = seconds / EaseSeconds, y = multiplier).")]
        public AnimationCurve EaseIn = AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1f);
        [Min(0.01f)] public float EaseSeconds = 2.5f;

        [Header("Sway")]
        [Tooltip("Sideways / vertical drift of the probe, metres.")]
        public float SwayMetres = 0.38f;
        [Tooltip("Roll and look-around, degrees.")]
        public float RollDegrees = 3.2f;
        public float LookDegrees = 2.2f;
        [Tooltip("How fast the noise wanders (Hz-ish).")]
        public float SwayRate = 0.32f;
        [Tooltip("Seconds the sway takes to catch up to the noise (damping).")]
        public float SwaySmoothing = 0.35f;

        Camera _camera;
        float _height;
        float _time;
        float _seedX, _seedY;
        Vector3 _swayVel;
        Vector3 _sway;
        Vector3 _savedPos;
        Quaternion _savedRot;
        float _savedFov, _savedFar, _savedNear;
        bool _active;

        public bool Active => _active;

        /// <summary>Takes the camera; <paramref name="height"/> is the corridor centre line (y).</summary>
        public void Begin(Camera camera, float height, float fieldOfView, float farClip, int seed)
        {
            if (_active) End();
            _camera = camera;
            if (_camera == null) return;
            _height = height;
            var t = _camera.transform;
            _savedPos = t.position;
            _savedRot = t.rotation;
            _savedFov = _camera.fieldOfView;
            _savedFar = _camera.farClipPlane;
            _savedNear = _camera.nearClipPlane;
            _camera.fieldOfView = fieldOfView;
            _camera.farClipPlane = farClip;
            _camera.nearClipPlane = 0.08f;
            var r = new System.Random(seed);
            _seedX = (float)r.NextDouble() * 100f;
            _seedY = (float)r.NextDouble() * 100f + 100f;
            _time = 0f;
            _sway = Vector3.zero;
            _swayVel = Vector3.zero;
            _active = true;
            Place(0f, 0f);
        }

        public void End()
        {
            if (!_active) return;
            _active = false;
            if (_camera == null) return;
            _camera.transform.SetPositionAndRotation(_savedPos, _savedRot);
            _camera.fieldOfView = _savedFov;
            _camera.farClipPlane = _savedFar;
            _camera.nearClipPlane = _savedNear;
        }

        /// <summary>Run-time multiplier for the ride speed (slow start, then full speed).</summary>
        public float SpeedScale(float runSeconds) => Mathf.Clamp(EaseIn.Evaluate(Mathf.Clamp01(runSeconds / EaseSeconds)), 0f, 1f);

        /// <summary>Puts the camera at <paramref name="distance"/> metres down the corridor with sway applied.</summary>
        public void Place(float distance, float dt)
        {
            if (!_active || _camera == null) return;
            _time += dt;
            var n = _time * SwayRate;
            var nx = Perlin(_seedX + n, 0.3f);
            var ny = Perlin(_seedY + n, 7.7f);
            var nr = Perlin(_seedX + n * 0.7f, 21.1f);
            var target = new Vector3(nx * SwayMetres, ny * SwayMetres * 0.8f, nr);
            _sway = Vector3.SmoothDamp(_sway, target, ref _swayVel, Mathf.Max(0.01f, SwaySmoothing), Mathf.Infinity, dt > 0f ? dt : 0.016f);

            var pos = new Vector3(_sway.x, _height + _sway.y, distance);
            var look = Quaternion.Euler(-_sway.y / Mathf.Max(0.01f, SwayMetres) * LookDegrees,
                _sway.x / Mathf.Max(0.01f, SwayMetres) * LookDegrees,
                _sway.z * RollDegrees);
            _camera.transform.SetPositionAndRotation(pos, look);
        }

        /// <summary>Smooth noise in -1..1.</summary>
        static float Perlin(float x, float y) => Mathf.PerlinNoise(x, y) * 2f - 1f;

        void OnDestroy() => End();
    }
}
