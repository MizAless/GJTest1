using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    private const float HitscanRange = 150f;
    private const float CastRadius = 0.045f;

    [SerializeField] private List<ParticleSystem> _vfxs = new List<ParticleSystem>();
    [SerializeField, Min(0), Tooltip("World units per second after each ricochet.")]
    private float _ricochetSpeed = 50;
    private ShotContext _context;
    private CombatProfile _profile;
    private Rigidbody2D _body;
    private readonly HashSet<int> _visited = new HashSet<int>();
    private Collider2D[] _colliders;
    private int _pierce;
    private int _bounces;
    private float _expires;
    private bool _destroying;
    private bool _threeDimensional;
    private Vector3 _velocity;
    private ProjectileVisual _visual;
    private int _trajectoryVersion;
    public float Speed => _velocity.magnitude;

    private void Awake()
    {
        _body = GetComponent<Rigidbody2D>();
        _body.gravityScale = 0;
        _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        _colliders = GetComponents<Collider2D>();
        foreach (Collider2D collider in _colliders)
        {
            collider.isTrigger = true;
        }
    }

    public void Configure(ShotContext context, CombatProfile profile, Vector3 direction, float speed,
        HashSet<int> visited, Enemy firstTarget = null)
    {
        _context = context;
        _profile = profile;
        _visited.Clear();
        if (visited != null)
        {
            _visited.UnionWith(visited);
        }
        _destroying = false;
        _trajectoryVersion = 0;
        _pierce = profile.Properties.Pierce;
        _bounces = profile.Properties.Ricochet;
        _threeDimensional = StaticShooterStage.Instance != null;
        _body.simulated = !_threeDimensional;
        foreach (Collider2D collider in _colliders)
        {
            collider.enabled = !_threeDimensional;
        }
        _expires = Time.time + (_threeDimensional ? 2.5f : 1.2f);
        _velocity = direction.normalized * speed;
        if (_threeDimensional)
        {
            _body.simulated = false;
            SpriteRenderer sprite = GetComponent<SpriteRenderer>();
            if (sprite != null)
            {
                sprite.enabled = false;
            }
            foreach (ParticleSystem effect in _vfxs)
            {
                if (effect != null)
                {
                    effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            Vector3 start = transform.position;
            _velocity = Vector3.zero;
            ResolveFirstHitscan(start, direction.normalized, firstTarget);
            ProjectileVisual projectile = StaticShooterStage.Instance.ProjectilePrefab;
            projectile.DrawHitscan(start, transform.position, profile.Color);
            if (!_destroying && Speed > 0f)
            {
                CreateTracer();
            }
            else
            {
                Finish();
            }
        }
        else
        {
            _body.velocity = _velocity;
            SpriteRenderer sprite = GetComponent<SpriteRenderer>();
            if (sprite != null)
            {
                sprite.enabled = true;
                sprite.color = profile.Color;
            }
            foreach (ParticleSystem effect in _vfxs)
            {
                if (effect != null)
                {
                    effect.Play(true);
                }
            }
        }
    }

    private void ResolveFirstHitscan(Vector3 start, Vector3 direction, Enemy firstTarget)
    {
        if (firstTarget == null || !firstTarget.IsAlive)
        {
            Sweep(start, direction, HitscanRange, isHitscan: true);
            return;
        }

        // A fan shares out its first hits. An enemy in front must not intercept another pellet.
        Vector3 impact = firstTarget.AimPosition;
        transform.position = impact;
        float distance = Vector3.Distance(start, impact);
        HandleHit(firstTarget, direction, impact, ProjectileVisual.TravelTime(distance));
        if (!_destroying && Speed == 0f && distance < HitscanRange)
        {
            Sweep(impact, direction, HitscanRange - distance, isHitscan: true);
        }
    }

    private void CreateTracer()
    {
        _visual = GameplayPool.Spawn(StaticShooterStage.Instance.ProjectilePrefab,
            transform.position, transform.rotation, transform);
        _visual.Initialize(_profile);
    }

    public void ChangeDirection(Vector3 direction)
    {
        SetVelocity(direction, Speed);
    }

    private void SetVelocity(Vector3 direction, float speed)
    {
        _velocity = direction.normalized * speed;
        _trajectoryVersion++;
        if (!_threeDimensional)
        {
            _body.velocity = _velocity;
        }
    }

    private void Update()
    {
        if (_context == null || !_context.Active || Time.time > _expires)
        {
            Finish();
            return;
        }
        if (!_threeDimensional || _destroying)
        {
            return;
        }
        float distance = Speed * Time.deltaTime;
        if (distance > 0f)
        {
            Sweep(transform.position, _velocity.normalized, distance);
        }
    }

    private void Sweep(Vector3 from, Vector3 direction, float distance, bool isHitscan = false)
    {
        RaycastHit[] hits = Physics.SphereCastAll(from, CastRadius, direction, distance,
            ~0, QueryTriggerInteraction.Collide).OrderBy(hit => hit.distance).ToArray();
        foreach (RaycastHit hit in hits)
        {
            Enemy enemy = hit.collider.GetComponentInParent<Enemy>();
            if (enemy != null && enemy.IsAlive && !_visited.Contains(enemy.LifeId))
            {
                transform.position = hit.point;
                int trajectoryBeforeHit = _trajectoryVersion;
                float visualDelay = isHitscan ? ProjectileVisual.TravelTime(Vector3.Distance(from, hit.point)) : 0f;
                HandleHit(enemy, direction, hit.point, visualDelay);
                // Even a collinear bounce changes speed: discard the remaining sweep at the old velocity.
                if (_destroying || _trajectoryVersion != trajectoryBeforeHit)
                {
                    return;
                }
            }
        }
        transform.position = from + direction * distance;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!_threeDimensional && other.TryGetComponent(out Enemy enemy))
        {
            HandleHit(enemy, _body.velocity.normalized);
        }
    }

    private void HandleHit(Enemy enemy, Vector3 direction, Vector3? impactPoint = null, float visualDelay = 0f)
    {
        if (_destroying || _context == null || !_context.Active || !enemy.IsAlive
            || !_visited.Add(enemy.LifeId))
        {
            return;
        }
        _context.Hits++;
        if (_context.Hits > 160)
        {
            Finish();
            return;
        }
        Vector3 position = enemy.AimPosition;
        _context.HitTargets.Add(new EnemyLife(enemy));
        enemy.ReceiveHit(_profile, direction, impactPoint, visualDelay);
        Enemy[] branches = G.Enemies.Where(target => target != null && target.IsAlive
            && !_visited.Contains(target.LifeId))
            .OrderBy(target => (target.transform.position - position).sqrMagnitude)
            .Take(Mathf.Min(8, _profile.Properties.Split)).ToArray();
        foreach (Enemy next in branches)
        {
            _context.Owner.SpawnProjectile(_context, _profile, position,
                (next.AimPosition - position).normalized, _visited);
        }
        if (_pierce > 0)
        {
            _pierce--;
            return;
        }
        if (_bounces > 0)
        {
            Enemy next = Shooter.Nearest(position, _visited);
            if (next != null)
            {
                _bounces--;
                GameAudio.Play(SoundCue.Ricochet, position);
                SetVelocity(next.AimPosition - transform.position, _ricochetSpeed);
                return;
            }
        }
        Finish();
    }

    internal void Cancel()
    {
        Finish();
        GameplayPool.Release(gameObject);
    }

    private void Finish()
    {
        if (_destroying)
        {
            return;
        }
        _destroying = true;
        if (_visual != null)
        {
            _visual.Release();
        }
        _visual = null;
        _body.simulated = false;
        foreach (Collider2D collider in _colliders)
        {
            collider.enabled = false;
        }
        if (!_threeDimensional)
        {
            SpriteRenderer sprite = GetComponent<SpriteRenderer>();
            if (sprite != null)
            {
                sprite.enabled = false;
            }
            foreach (ParticleSystem effect in _vfxs)
            {
                if (effect != null)
                {
                    effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }
        CompleteShot();
        GameplayPool.Release(gameObject, _threeDimensional ? 0f : 1f);
    }

    private void OnDisable()
    {
        foreach (ParticleSystem effect in _vfxs)
        {
            if (effect != null)
            {
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        CompleteShot();
    }

    private void CompleteShot()
    {
        if (_context != null)
        {
            _context.Pending = Mathf.Max(0, _context.Pending - 1);
            _context = null;
        }
    }
}
