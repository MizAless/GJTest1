using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameEconomy;

[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : MonoBehaviour
{
    [SerializeField] Transform _player;
    [SerializeField] private float _speed = 4.8f;
    [SerializeField] ParticleSystem _onDeadVFX;
    [SerializeField] ParticleSystem _hitVFX;
    [SerializeField] private ParticleSystem _hitBlood3D;
    [SerializeField] private ParticleSystem _deathBlood3D;
    [SerializeField] float _maxHealth = 30;
    private static int _nextLifeId;
    private Vector3 _prefabScale;
    private bool _configured;
    public int LifeId { get; private set; }

    public float Health { get; private set; }
    public float MaxHealth => _maxHealth;
    public bool HasTakenDamage { get; private set; }
    public Vector3 AimPosition
    {
        get
        {
            if (_behaviour != null)
            {
                return _behaviour.AimPosition;
            }
            if (StaticShooterStage.Instance == null)
            {
                return transform.position;
            }
            return transform.position + Vector3.up * (1.4f * transform.localScale.y);
        }
    }
    public float MovementSpeedMultiplier
    {
        get
        {
            float coldMultiplier = Mathf.Max(0.25f, 1 - Cold * 0.15f);
            float sizeMultiplier = _maxHealth >= 80 ? 0.65f : 1;
            return coldMultiplier * sizeMultiplier;
        }
    }
    public bool IsAlive => !_dead && Health > 0;
    public int Cold { get; private set; }
    public int Punctures { get; private set; }
    public bool Frozen { get; private set; }
    public bool HasStatus => Cold > 0 || Punctures > 0 || Frozen || _dots.Count > 0;
    public string Kind { get; private set; } = "Хилый";
    readonly List<DotCharge> _dots = new List<DotCharge>();
    SpriteRenderer _sprite, _healthBar;
    Color _baseColor = Color.white;
    float _flashUntil;
    bool _dead;
    Vector3 _knockback;
    static Sprite _square;
    private PlayerHealth _playerHealth;
    private float _nextContactAttack;
    private float _nextPainReaction;
    private int _receivedHits;
    private DamageSource _lastDamageSource;
    private RunEconomyContext _economy;
    private EnemyBehaviour _behaviour;
    private EnemyStatusParticles _statusParticles;
    private float _pathPhase;
    private float _pathAmplitude;
    private float _pathFrequency;
    private float _minimumSeparation = 0.9f;
    private Vector3 _pathStart;
    public int SpawnWave { get; private set; }
    public int SpawnGroup { get; private set; }
    public bool UsesFormationPath { get; private set; }
    public const float NaturalOverloadThreshold = 5f;
    private const float DotTickInterval = 1f;

    private float _fireOverloadProgress;
    private float _poisonOverloadProgress;

    public float FireOverloadProgress => _fireOverloadProgress;
    public float PoisonOverloadProgress => _poisonOverloadProgress;

    private class DotCharge
    {
        public string Type;
        public float NextTickAt;
        public DamageSource Source;
        public float Damage;
        public int Ticks;
        public float OverloadDamage;
        public float SpreadDamage;
    }
    public int Count(string type) => _dots.Count(x => x.Type == type);
    void Awake()
    {
        _prefabScale = transform.localScale;
        LifeId = ++_nextLifeId;
        var shooter = FindAnyObjectByType<Shooter>();
        if (shooter != null) _player = shooter.transform;
        if (shooter != null)
        {
            _playerHealth = shooter.GetComponent<PlayerHealth>();
        }
        _sprite = GetComponent<SpriteRenderer>();
        Health = _maxHealth;
        BindEconomy();
        _behaviour = GetComponent<EnemyBehaviour>();
        if (_behaviour != null)
        {
            _behaviour.Initialize(this, _player);
        }
    }
    private void BindEconomy()
    {
        RunDirector run = RunDirector.Instance;
        _economy = run != null ? run.Economy : null;
        SpawnWave = run != null ? run.Round : 0;
        SpawnGroup = run != null ? run.Pack : 0;
    }

    private const float ProjectileStaggerSeconds = 0.2f;
    private float _projectileStaggerUntil;
    private Vector3? _roadEntry;

    public void SetRoadEntry(Vector3 entry)
    {
        _roadEntry = entry;
    }

    public void Configure(int health, int? spawnGroup = null, float pathPhase = 0f,
        float pathAmplitude = 0f, float pathFrequency = 0f)
    {
        BindEconomy();
        SpawnGroup = spawnGroup ?? SpawnGroup;
        if (_configured)
        {
            LifeId = ++_nextLifeId;
        }
        _dead = false;
        _statusParticles?.Clear();
        _lastDamageSource = default;
        _dots.Clear();
        Cold = 0;
        Punctures = 0;
        Frozen = false;
        _fireOverloadProgress = 0;
        _poisonOverloadProgress = 0;
        _flashUntil = 0;
        _knockback = Vector3.zero;
        _nextContactAttack = 0;
        _nextPainReaction = 0;
        _receivedHits = 0;
        _projectileStaggerUntil = 0;
        _roadEntry = null;
        UsesFormationPath = StaticShooterStage.Instance != null
            && _behaviour == null && GetComponent<ApproachingEnemyVisual>() == null;
        _pathPhase = pathPhase;
        _pathAmplitude = pathAmplitude;
        _pathFrequency = pathFrequency;
        _pathStart = transform.position;
        _minimumSeparation = Mathf.Max(0.9f, health >= 80 ? 1.65f : health >= 50 ? 1.15f : 0.9f);
        _sprite.flipX = false;
        Rigidbody2D body = GetComponent<Rigidbody2D>();
        body.velocity = Vector2.zero;
        body.angularVelocity = 0;
        _maxHealth = Health = health;
        HasTakenDamage = false;
        Kind = health >= 200 ? "Босс" : health >= 80 ? "Большой" : health >= 50 ? "Средний" : "Хилый";
        if (_behaviour != null)
        {
            Kind = _behaviour.DisplayName;
        }
        float size = health >= 200 ? 2.6f : health >= 80 ? 1.8f : health >= 50 ? 1.15f : 1f;
        transform.localScale = _prefabScale * size;
        _baseColor = health >= 200 ? new Color(1,.48f,.42f) : health >= 80 ? new Color(1,.77f,.57f) : Color.white;
        _sprite.color = _baseColor;
        if (_healthBar == null)
        {
            CreateHealthBar();
        }
        if (_configured)
        {
            _behaviour?.Initialize(this, _player);
            GetComponent<ApproachingEnemyVisual>()?.ResetImpact();
        }
        _configured = true;
        UpdateHealthBar();
    }

    private void CreateHealthBar()
    {
        if (_square == null) _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,Texture2D.whiteTexture.width,Texture2D.whiteTexture.height), new Vector2(.5f,.5f), 1);
        var back = new GameObject("Health background", typeof(SpriteRenderer));
        back.transform.SetParent(transform, false);
        back.transform.localPosition = new Vector3(0, 0.6f, 0);
        back.transform.localScale = new Vector3(0.3f, 0.035f, 1);
        var bg = back.GetComponent<SpriteRenderer>(); bg.sprite = _square; bg.sortingOrder = 55; bg.color = new Color(.13f,.1f,.1f);
        var fill = new GameObject("Health", typeof(SpriteRenderer)); fill.transform.SetParent(back.transform, false);
        _healthBar = fill.GetComponent<SpriteRenderer>(); _healthBar.sprite = _square; _healthBar.sortingOrder = 56; _healthBar.color = new Color(.95f,.35f,.26f);
    }
    void Update()
    {
        if (!IsAlive) return;
        _sprite.color = Time.time < _flashUntil ? new Color(2,2,2,1) : Frozen ? Color.cyan : _baseColor;
        UpdateHealthBar();
        if (RunDirector.Instance == null || !RunDirector.Instance.CombatActive)
        {
            return;
        }
        TickDueStatuses(Time.time);
        if (!IsAlive || _player == null)
        {
            return;
        }
        if (_behaviour != null)
        {
            _behaviour.TickBehaviour(Time.deltaTime);
            return;
        }
        if (Time.time < _projectileStaggerUntil)
        {
            _knockback = Vector3.zero;
            return;
        }

        TryContactAttack();
        float speed = Frozen ? 0 : _speed * MovementSpeedMultiplier;
        if (StaticShooterStage.Instance != null)
        {
            _knockback.y = 0;
        }
        MoveTowardsPlayer(speed * Time.deltaTime);
        transform.position += _knockback * Time.deltaTime; _knockback = Vector3.Lerp(_knockback,Vector3.zero,12*Time.deltaTime);
    }
    private void MoveTowardsPlayer(float movement)
    {
        if (_roadEntry.HasValue)
        {
            Vector3 entry = _roadEntry.Value;
            transform.position = Vector3.MoveTowards(transform.position, entry, movement);
            if ((transform.position - entry).sqrMagnitude < 0.01f)
            {
                _roadEntry = null;
            }
            return;
        }

        StaticShooterStage stage = StaticShooterStage.Instance;
        if (stage != null)
        {
            MoveAlongFormationPath(stage, movement);
            return;
        }

        if (Vector3.Distance(transform.position, _player.position) > 0.65f)
        {
            transform.position = Vector3.MoveTowards(transform.position, _player.position, movement);
        }
    }

    private void MoveAlongFormationPath(StaticShooterStage stage, float movement)
    {
        Vector3 position = transform.position;
        Vector3 attackLine = stage.AttackLinePoint(position);
        float travelDistance = _pathStart.z - attackLine.z;
        if (travelDistance <= 0.01f)
        {
            return;
        }

        float progress = Mathf.Clamp01((_pathStart.z - position.z) / travelDistance);
        float phase = progress * Mathf.PI * 2f * _pathFrequency + _pathPhase;
        float wave = Mathf.Sin(phase) * _pathAmplitude * Mathf.Sin(progress * Mathf.PI * 0.5f);
        float centerDrift = Mathf.Lerp(_pathStart.x, attackLine.x, progress);
        Vector3 pathPoint = new Vector3(centerDrift + wave, position.y,
            Mathf.Lerp(_pathStart.z, attackLine.z, progress));
        Vector3 delta = pathPoint - position;
        if (delta.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector3 direction = delta.normalized;
        float safeMovement = Mathf.Min(movement,
            GetFormationMovementLimit(position, direction, movement));
        transform.position += direction * safeMovement;
    }

    private float GetFormationMovementLimit(Vector3 position, Vector3 direction, float movement)
    {
        float allowed = movement;
        foreach (Enemy other in G.Enemies)
        {
            if (other == null || other == this || !other.IsAlive || !other.UsesFormationPath)
            {
                continue;
            }

            Vector3 offset = other.transform.position - position;
            float distance = offset.magnitude;
            if (distance < 0.001f || distance >= _minimumSeparation)
            {
                continue;
            }

            float ahead = Vector3.Dot(offset, direction);
            if (ahead <= 0f)
            {
                continue;
            }

            allowed = Mathf.Min(allowed, Mathf.Max(0f, distance - _minimumSeparation * 0.5f));
        }
        return allowed;
    }

    private void TryContactAttack()
    {
        StaticShooterStage stage = StaticShooterStage.Instance;
        bool inRange = stage != null
            ? stage.IsAtAttackLine(transform.position)
            : (_player.position - transform.position).sqrMagnitude <= 0.8f * 0.8f;
        if (Frozen || Time.time < _nextContactAttack || !inRange)
        {
            return;
        }

        if (_playerHealth == null)
        {
            _playerHealth = _player.GetComponent<PlayerHealth>();
        }

        _nextContactAttack = Time.time + 1.1f;
        if (_playerHealth != null)
        {
            _playerHealth.TryTakeDamage(10);
        }
    }

    public void ReceiveHit(CombatProfile profile, Vector3 direction, Vector3? impactPoint = null, float visualDelay = 0f)
    {
        if (!IsAlive)
        {
            return;
        }

        StaticShooterStage stage = StaticShooterStage.Instance;
        bool useProjectileImpact = stage != null && impactPoint.HasValue;
        if (!useProjectileImpact)
        {
            GameAudio.Play(SoundCue.EnemyHit, transform.position);
        }
        bool shatter = Frozen;
        Frozen = false;
        float damage = profile.Damage * (HasStatus || shatter ? profile.Afflicted : 1);
        if (shatter)
        {
            damage *= 1.5f;
        }

        if (useProjectileImpact)
        {
            bool hasElement = profile.Properties.Burn > 0 || profile.Properties.Chill > 0
                || profile.Properties.Poison > 0 || profile.Properties.Bleed > 0 || profile.Properties.Puncture > 0;
            stage.PlayProjectileImpact(this, impactPoint.Value, direction, profile.Color, hasElement, visualDelay, _hitBlood3D);
            GetComponent<EnemyHitDecals>()?.Show(impactPoint.Value, visualDelay);
        }

        TakeDamage(damage, profile.Color, direction,
            new DamageSource(DamageKind.Projectile, profile.SourceActorId), useProjectileImpact);
        _receivedHits++;
        if (shatter)
        {
            CombatEffects.Area(transform.position, 15 * profile.All * profile.Area, Color.cyan, new DamageSource(DamageKind.Area, profile.SourceActorId));
        }

        if (!IsAlive)
        {
            return;
        }

        AmmoProperties properties = profile.Properties;
        AddDots("огонь", properties.Burn, 2 * profile.All * profile.Dot, 3, profile);
        AddDots("яд", properties.Poison, 1.5f * profile.All * profile.Dot, 4, profile);
        AddDots("кровь", properties.Bleed, 2.5f * profile.All * profile.Dot, 2, profile);
        Cold += properties.Chill;
        Punctures += properties.Puncture;

        if (Punctures > 0)
        {
            TakeDamage(2 * Punctures * Punctures * profile.All, new Color(0.8f, 0.5f, 1), Vector3.zero, new DamageSource(DamageKind.Projectile, profile.SourceActorId));
        }

        if (!IsAlive || !properties.Overload)
        {
            TryPlayPainReaction();
            return;
        }

        // Forced overload needs any active fire/poison charge, even before its first tick.
        if (Count("огонь") > 0)
        {
            TriggerDotOverload("огонь", 15 * profile.All * profile.Area,
                1.5f * profile.All * profile.Dot, consumeStatus: true, source: new DamageSource(DamageKind.Area, profile.SourceActorId));
        }

        if (!IsAlive)
        {
            return;
        }

        // Cold and puncture retain their existing charge thresholds for this test.
        if (Cold >= 3)
        {
            Cold = 0;
            Frozen = true;
        }

        if (Count("яд") > 0)
        {
            TriggerDotOverload("яд", 10 * profile.All * profile.Area,
                1.5f * profile.All * profile.Dot, consumeStatus: true, source: new DamageSource(DamageKind.Area, profile.SourceActorId));
        }

        if (IsAlive && Punctures >= 2)
        {
            Punctures = 0;
            TakeDamage(40 * profile.All, new Color(0.8f, 0.5f, 1), Vector3.zero, new DamageSource(DamageKind.Projectile, profile.SourceActorId));
        }
        TryPlayPainReaction();
    }

    private void TryPlayPainReaction()
    {
        // Resolve puncture/overload first: a fatal hit should not also start a pain voice.
        if (IsAlive && _receivedHits % 3 == 1 && Time.time >= _nextPainReaction)
        {
            _nextPainReaction = Time.time + 0.8f;
            GameAudio.Play(SoundCue.EnemyPain, transform.position);
        }
    }

    public void AddDots(string type, int count, float damage, int ticks, CombatProfile source = null)
    {
        float allMultiplier = source == null ? 1 : source.All;
        float areaMultiplier = source == null ? 1 : source.Area;
        float dotMultiplier = source == null ? 1 : source.Dot;
        float explosionBase = type == "огонь" ? 15 : 10;

        for (int index = 0; index < count; index++)
        {
            _dots.Add(new DotCharge
            {
                Type = type,
                Source = new DamageSource(DamageKind.Status, source == null ? 0 : source.SourceActorId, type),
                Damage = damage,
                Ticks = ticks,
                NextTickAt = Time.time + DotTickInterval,
                OverloadDamage = explosionBase * allMultiplier * areaMultiplier,
                SpreadDamage = 1.5f * allMultiplier * dotMultiplier
            });
        }
    }

    private void TriggerDotOverload(string type, float damage, float spreadDamage, bool consumeStatus, DamageSource source = default)
    {
        if (type == "огонь")
        {
            _fireOverloadProgress = 0;
        }
        else
        {
            _poisonOverloadProgress = 0;
        }

        if (consumeStatus)
        {
            _dots.RemoveAll(charge => charge.Type == type);
        }

        Enemy[] neighbors = type == "яд"
            ? CombatEffects.InRadius(transform.position).Where(enemy => enemy != this).ToArray()
            : new Enemy[0];
        Color color = type == "огонь" ? new Color(1, 0.45f, 0.1f) : new Color(0.45f, 1, 0.15f);
        CombatEffects.Area(transform.position, damage, color, new DamageSource(DamageKind.Area, source.ActorId));

        foreach (Enemy neighbor in neighbors)
        {
            if (neighbor.IsAlive)
            {
                // Spreading poison adds a charge; it never triggers another overload immediately.
                neighbor._dots.Add(new DotCharge
                {
                    Type = "яд",
                    Damage = spreadDamage,
                    Ticks = 4,
                    NextTickAt = Time.time + DotTickInterval,
                    OverloadDamage = damage,
                    SpreadDamage = spreadDamage
                });
            }
        }
    }

    private void TickDueStatuses(float now)
    {
        foreach (DotCharge charge in _dots)
        {
            if (charge.NextTickAt <= now)
            {
                TickStatuses(_dots.Where(dot => dot.NextTickAt <= now).ToArray());
                return;
            }
        }
    }

    public static void TickAllStatuses(IEnumerable<Enemy> enemies)
    {
        Enemy[] targets = enemies.Where(enemy => enemy != null && enemy.IsAlive).ToArray();
        DotCharge[][] charges = targets.Select(enemy => enemy._dots.ToArray()).ToArray();

        // Snapshot the whole arena so poison spread cannot tick early based on enemy list order.
        for (int index = 0; index < targets.Length; index++)
        {
            targets[index].TickStatuses(charges[index]);
        }
    }

    public void TickStatuses()
    {
        TickStatuses(_dots.ToArray());
    }

    private void TickStatuses(DotCharge[] snapshot)
    {
        if (!IsAlive)
        {
            return;
        }

        foreach (string type in new[] { "огонь", "яд", "кровь" })
        {
            DotCharge[] charges = snapshot.Where(charge => charge.Type == type).ToArray();
            float damage = charges.Sum(charge => charge.Damage);
            foreach (DotCharge charge in charges)
            {
                charge.Ticks--;
                charge.NextTickAt += DotTickInterval;
            }

            _dots.RemoveAll(charge => charge.Ticks <= 0);
            float previousHealth = Health;
            Color color = type == "яд" ? Color.green : Color.red;
            if (type == "огонь")
            {
                color = new Color(1, 0.5f, 0.15f);
            }

            DamageSource source = charges.OrderByDescending(charge => charge.Damage)
                .FirstOrDefault()?.Source ?? default;
            TakeDamage(damage, color, Vector3.zero, source);
            if (!IsAlive)
            {
                return;
            }

            if (type == "огонь" || type == "яд")
            {
                ApplyNaturalOverload(type, previousHealth - Health, charges);
            }

            if (!IsAlive)
            {
                return;
            }
        }
    }

    private void ApplyNaturalOverload(string type, float damageDealt, DotCharge[] charges)
    {
        float progress = type == "огонь" ? _fireOverloadProgress : _poisonOverloadProgress;
        progress += damageDealt;

        // At most one overload per state per tick; excess charge is spent on this overload.
        if (progress >= NaturalOverloadThreshold && charges.Length > 0)
        {
            DotCharge strongest = charges.OrderByDescending(charge => charge.OverloadDamage).First();
            TriggerDotOverload(type, strongest.OverloadDamage, strongest.SpreadDamage, consumeStatus: false, source: strongest.Source);
            progress = 0;
        }

        // Expired states cannot leave stored charge for a later, unrelated application.
        if (Count(type) == 0)
        {
            progress = 0;
        }

        if (type == "огонь")
        {
            _fireOverloadProgress = progress;
        }
        else
        {
            _poisonOverloadProgress = progress;
        }
    }
    private void UpdateHealthBar()
    {
        if (_healthBar == null)
        {
            return;
        }
        _healthBar.transform.parent.gameObject.SetActive(HasTakenDamage && IsAlive);
        float fraction = Mathf.Clamp01(Health / _maxHealth);
        _healthBar.transform.localScale = new Vector3(fraction, 1, 1);
        // Compensate the centered sprite pivot so only its right edge moves as health falls.
        float centerOffset = (fraction - 1) * _square.bounds.extents.x;
        _healthBar.transform.localPosition = new Vector3(centerOffset, 0, StaticShooterStage.Instance != null ? -0.015f : 0);
    }

    public void TakeDamage() => TakeDamage(10,Color.white,Vector3.zero);
    public void TakeDamage(float amount, Color color, Vector3 direction, DamageSource source = default, bool useProjectileImpact = false)
    {
        if (!IsAlive || amount <= 0) return;
        _lastDamageSource = source;
        Health = Mathf.Max(0,Health-amount);
        HasTakenDamage = true;
        UpdateHealthBar();
        if (!useProjectileImpact)
        {
            _flashUntil = Time.time + 0.11f;
            _knockback += direction.normalized * 1.8f;
        }
        if (RunUI.Instance != null) RunUI.Instance.Damage(AimPosition,amount,color);
        ParticleSystem hitPrefab = StaticShooterStage.Instance != null && _hitBlood3D != null ? _hitBlood3D : _hitVFX;
        if (!useProjectileImpact && hitPrefab != null)
        {
            var hit = GameplayPool.Spawn(hitPrefab, AimPosition, Quaternion.identity);
            PerspectiveEffects.Prepare(hit, AimPosition, 1.7f);
            hit.Play(true);
            PhysicalBlood blood = hit.GetComponent<PhysicalBlood>();
            GameplayPool.Release(hit.gameObject, blood != null ? blood.CleanupDelay : 1);
        }
        if (Health <= 0)
        {
            Die();
        }
        else if (source.Kind == DamageKind.Projectile)
        {
            if (_behaviour != null)
            {
                _behaviour.OnProjectileHit();
            }
            else if (StaticShooterStage.Instance != null)
            {
                _projectileStaggerUntil = Time.time + ProjectileStaggerSeconds;
            }
        }
    }
    internal void FlashProjectileImpact()
    {
        _flashUntil = Time.time + 0.055f;
    }

    void Die()
    {
        if (_dead) return; _dead = true;
        if (_behaviour != null)
        {
            _behaviour.OnEnemyDied();
        }
        if (_economy != null)
        {
            EnemyKind kind = EnemyDeathInfo.KindForHealth(_maxHealth);
            _economy.PublishDeath(new EnemyDeathInfo(_economy.RunId, LifeId, kind,
                _maxHealth, transform.position, AimPosition, SpawnWave, SpawnGroup, _lastDamageSource));
        }
        GameAudio.Play(SoundCue.EnemyDeath, transform.position);
        G.Enemies.Remove(this);
        ParticleSystem deathPrefab = StaticShooterStage.Instance != null && _deathBlood3D != null ? _deathBlood3D : _onDeadVFX;
        if (deathPrefab != null)
        {
            ParticleSystem effect = GameplayPool.Spawn(deathPrefab, AimPosition, Quaternion.identity);
            PerspectiveEffects.Prepare(effect, AimPosition, 1.5f);
            effect.Play(true);
            PhysicalBlood blood = effect.GetComponent<PhysicalBlood>();
            GameplayPool.Release(effect.gameObject, blood != null ? blood.CleanupDelay : 2);
        }
        Despawn();
    }

    internal void Despawn()
    {
        _dead = true;
        G.Enemies.Remove(this);
        gameObject.SetActive(false);
        GameplayPool.Release(gameObject);
    }

    private void LateUpdate()
    {
        if (!IsAlive || Time.deltaTime <= 0f)
        {
            return;
        }
        if (_statusParticles == null && HasStatus)
        {
            _statusParticles = new EnemyStatusParticles();
        }
        _statusParticles?.Tick(this);
    }

    private void OnDisable()
    {
        _statusParticles?.Clear();
    }

    void OnDestroy() { G.Enemies.Remove(this); }
}

public static class CombatEffects
{
    public const float Radius = 2.1f;
    public static Enemy[] InRadius(Vector3 origin) => G.Enemies.Where(e=>e!=null&&e.IsAlive&&(e.transform.position-origin).sqrMagnitude<=Radius*Radius).ToArray();
    public static void Area(Vector3 origin, float damage, Color color, DamageSource source = default)
    {
        GameAudio.Play(SoundCue.Explosion, origin);
        if (G.DataBase.ExplosionPrefab != null) GameplayPool.Spawn(G.DataBase.ExplosionPrefab, origin, Quaternion.identity).Visual(Radius,color);
        foreach (var e in InRadius(origin)) e.TakeDamage(damage,color,e.transform.position-origin, source.Kind == DamageKind.Unknown ? new DamageSource(DamageKind.Area) : source);
    }
}
