using UnityEngine;

internal sealed class EnemyStatusParticles
{
    private const float PulseInterval = 0.18f;
    private const int ParticleBudget = 48;
    private static Material _material;
    private readonly System.Random _random = new System.Random();
    private ParticleSystem _particles;
    private float _nextPulse;
    private bool _hadStatus;

    public void Tick(Enemy enemy)
    {
        if (!enemy.HasStatus)
        {
            _hadStatus = false;
            if (_particles != null && _particles.isPlaying && _particles.particleCount == 0)
            {
                Clear();
            }
            return;
        }
        if (_hadStatus && Time.time < _nextPulse)
        {
            return;
        }

        _hadStatus = true;
        _nextPulse = Time.time + PulseInterval;
        if (_particles == null)
        {
            CreateEmitter(enemy.transform);
        }
        if (!_particles.isPlaying)
        {
            _particles.Play();
        }

        Vector3 center = enemy.AimPosition;
        float scale = Mathf.Clamp(Mathf.Abs(enemy.transform.lossyScale.y), 0.7f, 1.65f);

        if (enemy.Count("огонь") > 0)
        {
            Emit(center, scale, new Vector2(Offset(0.3f), -0.3f), new Vector2(Offset(0.2f), 1.7f),
                new Color32(255, 102, 27, 255), 0.15f, 0.32f);
            Emit(center, scale, new Vector2(Offset(0.2f), -0.18f), new Vector2(Offset(0.3f), 2.2f),
                new Color32(255, 226, 95, 255), 0.085f, 0.34f);
        }
        if (enemy.Count("яд") > 0)
        {
            Emit(center, scale, new Vector2(Offset(0.46f), -0.18f), new Vector2(Offset(0.38f), 0.32f),
                new Color32(149, 233, 51, 210), 0.2f, 0.68f);
        }
        if (enemy.Count("кровь") > 0)
        {
            Emit(center, scale, new Vector2(Offset(0.28f), 0.02f), new Vector2(Offset(0.4f), -2.2f),
                new Color32(224, 29, 66, 255), 0.11f, 0.36f);
        }
        if (enemy.Frozen)
        {
            Emit(center, scale, new Vector2(-0.4f, Offset(0.33f)), new Vector2(-0.3f, 0.15f),
                new Color32(224, 252, 255, 255), 0.23f, 0.35f, 45f);
            Emit(center, scale, new Vector2(0.4f, Offset(0.33f)), new Vector2(0.3f, 0.15f),
                new Color32(118, 206, 255, 255), 0.17f, 0.4f, 45f);
        }
        else if (enemy.Cold > 0)
        {
            Emit(center, scale, new Vector2(Offset(0.46f), 0.35f), new Vector2(Offset(0.2f), -0.65f),
                new Color32(112, 221, 255, 245), 0.1f, 0.53f, 45f);
        }
        if (enemy.Punctures > 0)
        {
            float side = _random.Next(2) == 0 ? -1f : 1f;
            Emit(center, scale, new Vector2(side * 0.68f, Offset(0.25f)), new Vector2(-side * 2.7f, 0f),
                new Color32(231, 154, 255, 255), 0.14f, 0.21f, 45f);
        }
    }

    public void Clear()
    {
        _hadStatus = false;
        if (_particles != null)
        {
            _particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void CreateEmitter(Transform owner)
    {
        var emitter = new GameObject("Enemy status particles");
        emitter.layer = owner.gameObject.layer;
        emitter.transform.SetParent(owner, false);
        _particles = emitter.AddComponent<ParticleSystem>();
        _particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _particles.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = ParticleBudget;
        var emission = _particles.emission;
        emission.enabled = false;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        var color = _particles.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        if (_material == null)
        {
            _material = Resources.Load<Material>("Enemies/StatusParticles");
        }
        var renderer = _particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = _material;
        renderer.sortingOrder = 105;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private void Emit(Vector3 center, float scale, Vector2 offset, Vector2 velocity, Color32 color,
        float size, float lifetime, float rotation = 0f)
    {
        _particles.Emit(new ParticleSystem.EmitParams
        {
            position = center + new Vector3(offset.x, offset.y, -0.18f) * scale,
            velocity = (Vector3)velocity * scale,
            startSize = size * scale,
            startLifetime = lifetime,
            startColor = color,
            rotation = rotation
        }, 1);
    }

    private float Offset(float range) => (2f * (float)_random.NextDouble() - 1f) * range;
}
