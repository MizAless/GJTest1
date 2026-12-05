using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public sealed class PhysicalBlood : MonoBehaviour
{
    [SerializeField, Min(0.001f)] private float _surfaceOffset = 0.008f;
    private const float ContactCheckInterval = 1f / 30f;
    private ParticleSystem _particles;
    private ParticleSystem.Particle[] _buffer;
    private readonly HashSet<uint> _settled = new HashSet<uint>();
    private float _floorHeight;
    private float _nextContactCheck;
    private ParticleSystem.MinMaxCurve _initialGravity;
    private bool _initialCollision;
    private bool _initialRotation;
    private bool _sleeping;

    public float CleanupDelay => _particles.main.duration + _particles.main.startLifetime.constantMax + 0.2f;
    public int SettledCount => _settled.Count;

    private void Awake()
    {
        _particles = GetComponent<ParticleSystem>();
        _buffer = new ParticleSystem.Particle[_particles.main.maxParticles];
        _initialGravity = _particles.main.gravityModifier;
        _initialCollision = _particles.collision.enabled;
        _initialRotation = _particles.rotationOverLifetime.enabled;
        StaticShooterStage stage = StaticShooterStage.Instance;
        if (stage != null && stage.GroundSurface != null)
        {
            _floorHeight = stage.GroundSurface.position.y;
            var collision = _particles.collision;
            collision.SetPlane(0, stage.GroundSurface);
        }
    }

    private void OnEnable()
    {
        _sleeping = false;
        _settled.Clear();
        _nextContactCheck = 0f;
    }

    private void OnDisable()
    {
        if (_particles == null)
        {
            return;
        }

        _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _particles.main;
        main.gravityModifier = _initialGravity;
        var collision = _particles.collision;
        collision.enabled = _initialCollision;
        var rotation = _particles.rotationOverLifetime;
        rotation.enabled = _initialRotation;
    }

    private void LateUpdate()
    {
        if (_sleeping || Time.time < _nextContactCheck || Time.deltaTime <= 0f)
        {
            return;
        }
        _nextContactCheck = Time.time + ContactCheckInterval;

        int count = _particles.GetParticles(_buffer);
        int landed = 0;
        for (int index = 0; index < count; index++)
        {
            ParticleSystem.Particle particle = _buffer[index];
            if (!_settled.Contains(particle.randomSeed))
            {
                if (particle.velocity.y > 0.2f)
                {
                    continue;
                }
                float contactHeight = _floorHeight + particle.GetCurrentSize(_particles) * 0.4f + _surfaceOffset;
                if (particle.position.y > contactHeight)
                {
                    continue;
                }
                _settled.Add(particle.randomSeed);
            }

            Vector3 position = particle.position;
            position.y = _floorHeight + _surfaceOffset;
            particle.position = position;
            particle.velocity = Vector3.zero;
            particle.angularVelocity3D = Vector3.zero;
            particle.rotation3D = new Vector3(90f, particle.randomSeed % 360, 0f);
            _buffer[index] = particle;
            landed++;
        }

        if (landed > 0)
        {
            _particles.SetParticles(_buffer, count);
        }
        if (count > 0 && landed == count && !_particles.isEmitting && !_particles.main.loop)
        {
            // These bursts emit once. Landed particles only need their lifetime and color fade.
            var main = _particles.main;
            main.gravityModifier = 0f;
            var collision = _particles.collision;
            collision.enabled = false;
            var rotation = _particles.rotationOverLifetime;
            rotation.enabled = false;
            _sleeping = true;
        }
    }
}
