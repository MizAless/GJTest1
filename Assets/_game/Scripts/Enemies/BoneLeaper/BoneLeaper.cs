using UnityEngine;

public enum BoneLeaperState
{
    Running, Preparing, Falling, Down, Rising, Leaping, Landing, MeleeIdle, MeleeAttack, Dead, ProvokedRoar
}

public sealed class BoneLeaper : EnemyBehaviour
{
    private const float FallenPoseScale = 1.4f;
    private const float ProvokedRoarSeconds = 0.2f;

    private bool IsRoaring => State == BoneLeaperState.Preparing || State == BoneLeaperState.ProvokedRoar;
    [SerializeField] private BoneLeaperSettings _settings;
    [SerializeField] private Transform _body;
    [SerializeField] private SpriteRenderer _visual;
    [SerializeField] private BoxCollider _hitbox;
    [SerializeField] private ParticleSystem _telegraph;
    private Enemy _owner;
    private Transform _target;
    private PlayerHealth _health;
    private SpriteRenderer _tint;
    private SpriteRenderer _shadow;
    private SpriteRenderer _runBlend;
    private float _runBlendWeight;
    private Transform _healthBar;
    private float _initialDistance;
    private float _elapsed;
    private float _clock;
    private float _nextMelee;
    private Vector3 _jumpStart;
    private Vector3 _jumpEnd;
    private Sprite _currentSprite;
    private Vector3 _standingVisualScale;

    public BoneLeaperState State { get; private set; }
    public BoneLeaperSettings Settings => _settings;
    public float InitialDistance => _initialDistance;
    public override Vector3 AimPosition => _visual != null ? _visual.bounds.center : transform.position + Vector3.up;
    public override string DisplayName => "Костяной прыгун";

    public override void Initialize(Enemy owner, Transform target)
    {
        if (_shadow == null)
        {
            _standingVisualScale = _visual.transform.localScale;
        }
        _clock = 0f;
        _nextMelee = 0f;
        _currentSprite = null;
        _body.localPosition = Vector3.zero;
        _visual.flipX = false;
        _owner = owner;
        _target = target;
        _health = target != null ? target.GetComponent<PlayerHealth>() : null;
        _tint = GetComponent<SpriteRenderer>();
        _tint.enabled = false;
        _initialDistance = target != null ? GroundDistance(target.position) : 0;
        Rigidbody2D body = GetComponent<Rigidbody2D>();
        body.simulated = false;
        foreach (Collider2D collider in GetComponents<Collider2D>())
        {
            collider.enabled = false;
        }
        PrototypeSpriteAnimation oldAnimation = GetComponent<PrototypeSpriteAnimation>();
        if (oldAnimation != null)
        {
            oldAnimation.enabled = false;
        }
        if (_shadow == null)
        {
            _shadow = SoftGroundShadow.Create(transform, Vector3.up * 0.025f, new Vector2(2.1f, 1.4f), 0);
            _shadow.transform.rotation = Quaternion.Euler(90, 0, 0);
        }
        SetState(BoneLeaperState.Running);
    }

    public override void TickBehaviour(float deltaTime)
    {
        if (_settings == null || _target == null || State == BoneLeaperState.Dead || deltaTime <= 0)
        {
            return;
        }
        if (_owner.Frozen)
        {
            if (_telegraph != null && _telegraph.isPlaying)
            {
                _telegraph.Pause(true);
            }
            return;
        }
        if (IsRoaring && _telegraph != null && _telegraph.isPaused)
        {
            _telegraph.Play(true);
        }
        _elapsed += deltaTime;
        _clock += deltaTime;
        switch (State)
        {
            case BoneLeaperState.Running:
                RunTowardsTarget(deltaTime);
                break;
            case BoneLeaperState.Preparing:
                if (_elapsed >= _settings.PrepareSeconds)
                {
                    BeginLeap();
                }
                break;
            case BoneLeaperState.ProvokedRoar:
                if (_elapsed >= ProvokedRoarSeconds)
                {
                    BeginLeap();
                }
                break;
            case BoneLeaperState.Falling:
                AdvanceAfter(_settings.FallSeconds, BoneLeaperState.Down);
                break;
            case BoneLeaperState.Down:
                AdvanceAfter(_settings.DownSeconds, BoneLeaperState.Rising);
                break;
            case BoneLeaperState.Rising:
                AdvanceAfter(_settings.RiseSeconds, BoneLeaperState.Preparing);
                break;
            case BoneLeaperState.Leaping:
                AdvanceLeap();
                break;
            case BoneLeaperState.Landing:
                AdvanceAfter(_settings.LandingRecovery, BoneLeaperState.MeleeIdle);
                break;
            case BoneLeaperState.MeleeIdle:
                AdvanceMelee(deltaTime);
                break;
            case BoneLeaperState.MeleeAttack:
                if (_elapsed >= _settings.MeleeWindup)
                {
                    DealContactDamage(_settings.MeleeDamage);
                    _nextMelee = _clock + _settings.MeleeCooldown;
                    SetState(BoneLeaperState.MeleeIdle);
                }
                break;
        }
        UpdatePose();
    }

    private void RunTowardsTarget(float deltaTime)
    {
        float remaining = Mathf.Max(_settings.ApproachStopDistance, _initialDistance * (1 - _settings.TravelFraction));
        Vector3 destination = _target.position;
        destination.y = transform.position.y;
        Vector3 direction = (destination - transform.position).normalized;
        Vector3 stop = destination - direction * remaining;
        transform.position = Vector3.MoveTowards(transform.position, stop,
            _settings.RunSpeed * _owner.MovementSpeedMultiplier * deltaTime);
        if (GroundDistance(destination) <= remaining + 0.01f)
        {
            SetState(BoneLeaperState.Preparing);
        }
    }

    private void BeginLeap()
    {
        _jumpStart = transform.position;
        Vector3 direction = (_target.position - _jumpStart).normalized;
        direction.y = 0;
        _jumpEnd = _target.position - direction.normalized * _settings.ApproachStopDistance;
        _jumpEnd.y = _jumpStart.y;
        if (StaticShooterStage.Instance != null)
        {
            _jumpEnd = StaticShooterStage.Instance.AttackLinePoint(_jumpStart);
        }
        SetState(BoneLeaperState.Leaping);
    }

    private void AdvanceLeap()
    {
        float progress = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _settings.LeapSeconds));
        transform.position = Vector3.Lerp(_jumpStart, _jumpEnd, progress);
        _body.localPosition = Vector3.up * (Mathf.Sin(progress * Mathf.PI) * _settings.LeapHeight);
        if (progress >= 1)
        {
            _body.localPosition = Vector3.zero;
            // Leave Leaping before dealing damage: defeat may stop all gameplay reentrantly.
            SetState(BoneLeaperState.Landing);
            _nextMelee = _clock + _settings.MeleeCooldown;
            DealContactDamage(_settings.LeapDamage);
        }
    }

    private void AdvanceMelee(float deltaTime)
    {
        if (!IsInContactRange())
        {
            Vector3 destination = _target.position;
            destination.y = transform.position.y;
            if (StaticShooterStage.Instance != null)
            {
                destination = StaticShooterStage.Instance.AttackLinePoint(transform.position);
            }
            transform.position = Vector3.MoveTowards(transform.position, destination,
                _settings.RunSpeed * _owner.MovementSpeedMultiplier * deltaTime);
            return;
        }
        if (_clock >= _nextMelee)
        {
            SetState(BoneLeaperState.MeleeAttack);
        }
    }

    private void DealContactDamage(float damage)
    {
        if (_health == null)
        {
            _health = _target.GetComponent<PlayerHealth>();
        }
        if (_health != null && IsInContactRange())
        {
            _health.TryTakeDamage(damage);
        }
    }

    private bool IsInContactRange()
    {
        StaticShooterStage stage = StaticShooterStage.Instance;
        return stage != null
            ? stage.IsAtAttackLine(transform.position)
            : GroundDistance(_target.position) <= _settings.ContactDistance;
    }

    private float GroundDistance(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0;
        return offset.magnitude;
    }

    private void AdvanceAfter(float duration, BoneLeaperState next)
    {
        if (_elapsed >= duration)
        {
            SetState(next);
        }
    }

    public override void OnProjectileHit()
    {
        if (State == BoneLeaperState.Running)
        {
            SetState(BoneLeaperState.ProvokedRoar);
        }
        else if (State == BoneLeaperState.Preparing)
        {
            SetState(BoneLeaperState.Falling);
        }
    }

    public override void OnEnemyDied()
    {
        State = BoneLeaperState.Dead;
        UpdateRunBlend(null, 0f);
        StopTelegraph();
    }

    private void SetState(BoneLeaperState state)
    {
        State = state;
        _elapsed = 0;
        StopTelegraph();
        if (IsRoaring && _telegraph != null)
        {
            _telegraph.gameObject.SetActive(true);
            _telegraph.Play(true);
        }
        UpdatePose();
    }

    private void StopTelegraph()
    {
        if (_telegraph != null)
        {
            _telegraph.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _telegraph.gameObject.SetActive(false);
        }
    }

    private void UpdatePose()
    {
        Sprite pose = _settings.Idle;
        Sprite nextRunPose = null;
        float runBlendWeight = 0f;
        switch (State)
        {
            case BoneLeaperState.Running:
                float framePosition = _elapsed * _settings.RunFramesPerSecond;
                int frame = Mathf.FloorToInt(framePosition);
                bool alternate = frame % 2 == 1;
                pose = alternate ? _settings.RunB : _settings.RunA;
                if (_settings.BlendRunFrames && pose != null)
                {
                    nextRunPose = alternate ? _settings.RunA : _settings.RunB;
                    runBlendWeight = Mathf.SmoothStep(0f, 1f, framePosition - frame);
                }
                break;
            case BoneLeaperState.Preparing:
            case BoneLeaperState.ProvokedRoar:
                pose = _settings.Prepare;
                break;
            case BoneLeaperState.Falling:
            case BoneLeaperState.Down:
                pose = _settings.Fallen;
                break;
            case BoneLeaperState.Rising:
                pose = _settings.Rising;
                break;
            case BoneLeaperState.Leaping:
                pose = _settings.Jump;
                break;
            case BoneLeaperState.Landing:
                pose = _settings.Land;
                break;
            case BoneLeaperState.MeleeAttack:
                pose = _settings.Attack;
                break;
        }
        bool isFallen = State == BoneLeaperState.Falling || State == BoneLeaperState.Down;
        _visual.transform.localScale = _standingVisualScale * (isFallen ? FallenPoseScale : 1f);
        UpdateRunBlend(nextRunPose, runBlendWeight);

        if (pose == null || pose == _currentSprite)
        {
            return;
        }
        _currentSprite = pose;
        _visual.sprite = pose;
        Bounds bounds = pose.bounds;
        _hitbox.center = bounds.center;
        Vector3 size = bounds.size;
        _hitbox.size = new Vector3(size.x * 0.7f, size.y * 0.8f, 0.8f);
    }

    private void UpdateRunBlend(Sprite nextPose, float weight)
    {
        _runBlendWeight = nextPose != null ? weight : 0f;
        if (nextPose != null && _runBlend == null)
        {
            GameObject layer = new GameObject("Run frame blend");
            layer.layer = _visual.gameObject.layer;
            layer.transform.SetParent(_visual.transform, false);
            _runBlend = layer.AddComponent<SpriteRenderer>();
            _runBlend.sharedMaterial = _visual.sharedMaterial;
            _runBlend.sortingLayerID = _visual.sortingLayerID;
        }
        if (_runBlend != null)
        {
            _runBlend.sprite = nextPose;
            _runBlend.enabled = _runBlendWeight > 0f;
        }
    }

    private void LateUpdate()
    {
        if (_owner == null)
        {
            return;
        }
        int order = 80 - Mathf.RoundToInt(transform.position.z);
        _visual.sortingOrder = order;
        Color tint = _tint.color;
        _visual.color = new Color(tint.r, tint.g, tint.b, tint.a * (1f - _runBlendWeight));
        if (_runBlend != null && _runBlend.enabled)
        {
            _runBlend.sortingOrder = order + 1;
            _runBlend.flipX = _visual.flipX;
            _runBlend.flipY = _visual.flipY;
            _runBlend.color = new Color(tint.r, tint.g, tint.b, tint.a * _runBlendWeight);
        }
        _shadow.sortingOrder = order - 1;
        if (_healthBar == null)
        {
            _healthBar = transform.Find("Health background");
        }
        if (_healthBar != null)
        {
            _healthBar.position = AimPosition + Vector3.up * (_visual.bounds.extents.y + 0.2f);
            _healthBar.localScale = new Vector3(0.65f / 1.5f, 0.035f, 1);
            if (Camera.main != null)
            {
                _healthBar.rotation = Camera.main.transform.rotation;
            }
            foreach (SpriteRenderer bar in _healthBar.GetComponentsInChildren<SpriteRenderer>())
            {
                bar.sortingOrder = order + (bar.transform == _healthBar ? 2 : 3);
            }
        }
        if (_telegraph != null)
        {
            _telegraph.transform.position = AimPosition + Vector3.up * _visual.bounds.extents.y;
            ParticleSystemRenderer renderer = _telegraph.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = order + 4;
            foreach (SpriteRenderer mark in _telegraph.GetComponentsInChildren<SpriteRenderer>(true))
            {
                mark.sortingOrder = order + 4;
            }
        }
    }

    private void OnDisable()
    {
        StopTelegraph();
    }
}
