using System.Collections;
using UnityEngine;

public sealed class ProjectileImpact : MonoBehaviour
{
    private const int ChipCount = 21;
    private const int BoneChipCount = 15;
    private const int ElementChipCount = 6;
    private static readonly Color Bone = new Color(1f, 0.88f, 0.68f);
    private static readonly Color Cloth = new Color(0.31f, 0.17f, 0.15f);
    private readonly System.Random _random = new System.Random();
    private ParticleSystem _chips;

    internal void Play(Enemy enemy, Vector3 point, Vector3 direction, Color tint,
        bool hasElement, float delay, ParticleSystem materialSource)
    {
        if (_chips == null && materialSource != null)
        {
            CreateEmitter(materialSource.GetComponent<ParticleSystemRenderer>().sharedMaterial);
        }

        if (delay > 0f)
        {
            StartCoroutine(PlayOnArrival(new EnemyLife(enemy), point, direction, tint, hasElement, delay));
        }
        else
        {
            Show(enemy, point, direction, tint, hasElement);
        }
    }

    private IEnumerator PlayOnArrival(EnemyLife enemy, Vector3 point, Vector3 direction, Color tint,
        bool hasElement, float delay)
    {
        yield return new WaitForSeconds(delay);
        Show(enemy.IsAlive ? enemy.Enemy : null, point, direction, tint, hasElement);
    }

    private void Show(Enemy enemy, Vector3 point, Vector3 direction, Color tint, bool hasElement)
    {
        GameAudio.Play(SoundCue.EnemyHit, point);
        if (enemy != null && enemy.IsAlive)
        {
            enemy.FlashProjectileImpact();
            if (enemy.TryGetComponent(out ApproachingEnemyVisual visual))
            {
                visual.Jolt(direction);
            }
        }

        if (_chips == null)
        {
            return;
        }

        Emit(point, Vector3.zero, new Color(1f, 0.97f, 0.84f), 0.36f, 0.055f);
        for (int i = 0; i < ChipCount; i++)
        {
            Color color = i < BoneChipCount ? Bone : Cloth;
            if (hasElement && i >= ChipCount - ElementChipCount)
            {
                color = tint;
            }

            var scatter = new Vector3(Range(-1f, 1f), Range(0.15f, 1f), Range(-1f, 1f));
            Vector3 velocity = -direction * Range(0.8f, 2f) + scatter * Range(3f, 6f);
            Emit(point, velocity, color, Range(0.055f, 0.12f), Range(0.095f, 0.19f));
        }
    }

    private void Emit(Vector3 point, Vector3 velocity, Color color, float size, float lifetime)
    {
        _chips.Emit(new ParticleSystem.EmitParams
        {
            position = point,
            velocity = velocity,
            startColor = color,
            startSize = size,
            startLifetime = lifetime,
            rotation = Range(0f, 90f)
        }, 1);
    }

    private void CreateEmitter(Material material)
    {
        var emitter = new GameObject("Projectile impact chips");
        emitter.transform.SetParent(transform, false);
        _chips = emitter.AddComponent<ParticleSystem>();
        _chips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = _chips.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.35f;
        main.maxParticles = 256;
        var emission = _chips.emission;
        emission.enabled = false;
        var renderer = _chips.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 155;
        _chips.Play();
    }

    private float Range(float min, float max)
    {
        return min + (max - min) * (float)_random.NextDouble();
    }
}
