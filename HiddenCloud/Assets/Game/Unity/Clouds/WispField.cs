using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// Sparse soft wisps that stream past the camera between the clouds: the "flying through"
    /// feel. Pure decoration driven by a ParticleSystem; never pickable, no Core involvement.
    /// </summary>
    public sealed class WispField : MonoBehaviour
    {
        [SerializeField] Material _material;
        [SerializeField, Min(10)] int _count = 260;
        [SerializeField] Vector2 _sizeRange = new Vector2(0.5f, 2.2f);

        ParticleSystem _ps;

        public void Begin(SkyThemeAsset theme, float flightSpeed, float farDepth, float nearDepth, float spreadX, float spreadY)
        {
            if (_ps == null) _ps = Build();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var span = Mathf.Max(1f, farDepth - nearDepth);
            var life = span / Mathf.Max(0.1f, flightSpeed);
            var alpha = theme != null ? theme.wispAlpha : 0.15f;
            var tint = theme != null ? Color.Lerp(theme.cloudShade, theme.cloudTint, 0.75f) : Color.white;

            var main = _ps.main;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(_sizeRange.x, _sizeRange.y);
            main.startColor = new Color(tint.r, tint.g, tint.b, alpha);
            main.maxParticles = _count + 20;
            main.prewarm = true;

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0f, farDepth);
            shape.scale = new Vector3(spreadX * 2.2f, spreadY * 2.2f, span * 0.1f);

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            // All three axes must share a curve mode: keep z as a (degenerate) two-constant range.
            vel.z = new ParticleSystem.MinMaxCurve(-flightSpeed * 1.02f, -flightSpeed * 0.98f);

            var emission = _ps.emission;
            emission.enabled = true;
            emission.rateOverTime = _count / life;

            gameObject.SetActive(alpha > 0.001f);
            if (alpha > 0.001f) _ps.Play();
        }

        ParticleSystem Build()
        {
            var ps = gameObject.GetComponent<ParticleSystem>();
            if (ps == null) ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f),
                    new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f),
                });
            col.color = grad;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 1.5f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
