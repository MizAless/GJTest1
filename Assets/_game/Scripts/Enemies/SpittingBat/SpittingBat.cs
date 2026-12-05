using UnityEngine;

public sealed class SpittingBat : EnemyBehaviour
{
    private enum FlightState { Approach, Windup, Recovery, Dead }
    private const float SpitPoseSeconds = 0.16f;

    [SerializeField] private SpittingBatSettings _settings;
    [SerializeField] private Transform _body;
    [SerializeField] private SpriteRenderer _visual;
    [SerializeField] private SpriteRenderer _slime;

    private Enemy _owner;
    private Transform _target;
    private PlayerHealth _playerHealth;
    private SpriteRenderer _tint;
    private SpriteRenderer _shadow;
    private Transform _healthBar;
    private SpriteRenderer _healthBackground;
    private SpriteRenderer _healthFill;
    private Vector3 _flightCenter;
    private FlightState _state;
    private float _flightTime;
    private float _stateTime;
    private float _swayPhase;
    private float _bobPhase;
    private float _swayWidth;
    private float _swayPeriod;
    private bool _releasedSlime;
    private Vector3 _slimePosition;

    public override Vector3 AimPosition => _body.position;
    public override string DisplayName => "Летучая мышь";

    public override void Initialize(Enemy owner, Transform target)
    {
        _flightTime = 0f;
        _releasedSlime = false;
        _slime.enabled = false;
        _visual.flipX = false;
        SetState(FlightState.Approach);
        _owner = owner;
        _target = target;
        _playerHealth = target != null ? target.GetComponent<PlayerHealth>() : null;
        _flightCenter = transform.position;
        _swayPhase = Random.Range(0f, 2f * Mathf.PI);
        _bobPhase = Random.Range(0f, 2f * Mathf.PI);
        _swayWidth = _settings.SwayWidth * Random.Range(0.8f, 1.15f);
        _swayPeriod = _settings.SwayPeriod * Random.Range(0.85f, 1.1f);
        UpdateFlightHeight();
        _tint = GetComponent<SpriteRenderer>();
        _tint.enabled = false;
        GetComponent<Rigidbody2D>().simulated = false;
        foreach (Collider2D collider in GetComponents<Collider2D>())
        {
            collider.enabled = false;
        }
        if (TryGetComponent(out PrototypeSpriteAnimation animation))
        {
            animation.enabled = false;
        }
        if (_shadow == null)
        {
            _shadow = SoftGroundShadow.Create(transform, Vector3.up * 0.025f, new Vector2(1.45f, 0.85f), 0);
            _shadow.transform.rotation = Quaternion.Euler(90, 0, 0);
        }
        UpdatePose();
    }

    public override void TickBehaviour(float deltaTime)
    {
        if (_target == null || _state == FlightState.Dead || deltaTime <= 0f)
        {
            return;
        }

        AdvanceSlime(deltaTime);
        if (_owner.Frozen || _playerHealth == null || _playerHealth.IsDead)
        {
            return;
        }

        _stateTime += deltaTime;
        switch (_state)
        {
            case FlightState.Approach:
                FlyTowardsTarget(deltaTime);
                break;
            case FlightState.Windup:
                if (_stateTime >= _settings.WindupSeconds)
                {
                    ReleaseSlime();
                }
                break;
            case FlightState.Recovery:
                if (!_slime.enabled && _stateTime >= _settings.RecoverySeconds)
                {
                    SetState(InAttackRange() ? FlightState.Windup : FlightState.Approach);
                }
                break;
        }
        UpdatePose();
    }

    private bool InAttackRange()
    {
        return (AimPosition - TargetCenter()).sqrMagnitude <= _settings.AttackRange * _settings.AttackRange;
    }

    private Vector3 TargetCenter()
    {
        return _target.position + Vector3.up;
    }

    private void FlyTowardsTarget(float deltaTime)
    {
        float movementTime = deltaTime * _owner.MovementSpeedMultiplier;
        _flightTime += movementTime;
        Vector3 destination = _target.position;
        destination.y = _flightCenter.y;
        _flightCenter = Vector3.MoveTowards(_flightCenter, destination, _settings.ApproachSpeed * movementTime);
        float ramp = Mathf.SmoothStep(0f, 1f, _flightTime / (_swayPeriod * 0.2f));
        float lateralOffset = Sine(_flightTime, _swayPeriod, _swayPhase) * _swayWidth * ramp;
        transform.position = _flightCenter + Vector3.right * lateralOffset;
        UpdateFlightHeight();
        if (InAttackRange())
        {
            SetState(FlightState.Windup);
        }
    }

    private void UpdateFlightHeight()
    {
        float bobOffset = Sine(_flightTime, _settings.BobPeriod, _bobPhase) * _settings.BobHeight;
        _body.localPosition = Vector3.up * (_settings.FlightHeight + bobOffset);
    }

    private static float Sine(float time, float period, float phase)
    {
        return Mathf.Sin(time * 2f * Mathf.PI / period + phase);
    }

    private void ReleaseSlime()
    {
        SetState(FlightState.Recovery);
        _releasedSlime = true;
        _slimePosition = AimPosition;
        _slime.transform.position = _slimePosition;
        _slime.enabled = true;
    }

    private void AdvanceSlime(float deltaTime)
    {
        if (!_slime.enabled)
        {
            return;
        }

        Vector3 destination = TargetCenter();
        _slimePosition = Vector3.MoveTowards(_slimePosition, destination, _settings.SlimeSpeed * deltaTime);
        _slime.transform.position = _slimePosition;
        if (_slimePosition == destination)
        {
            _slime.enabled = false;
            _playerHealth?.TryTakeDamage(_settings.SlimeDamage);
        }
    }

    public override void OnProjectileHit()
    {
        if (_state == FlightState.Windup)
        {
            SetState(FlightState.Recovery);
            UpdatePose();
        }
    }

    public override void OnEnemyDied()
    {
        SetState(FlightState.Dead);
        _slime.enabled = false;
    }

    private void SetState(FlightState state)
    {
        _state = state;
        _stateTime = 0f;
        _releasedSlime = false;
    }

    private void UpdatePose()
    {
        if (_state == FlightState.Windup)
        {
            _visual.sprite = _settings.Windup;
        }
        else if (_releasedSlime && _stateTime < SpitPoseSeconds)
        {
            _visual.sprite = _settings.Spit;
        }
        else
        {
            int frame = Mathf.FloorToInt((_flightTime + _stateTime) * _settings.FlapFramesPerSecond) % 4;
            switch (frame)
            {
                case 0: _visual.sprite = _settings.FlapUp; break;
                case 2: _visual.sprite = _settings.FlapDown; break;
                default: _visual.sprite = _settings.Reference; break;
            }
        }
    }

    private void LateUpdate()
    {
        if (_owner == null || _state == FlightState.Dead)
        {
            return;
        }

        int order = 80 - Mathf.RoundToInt(transform.position.z);
        _visual.sortingOrder = order;
        _visual.color = _tint.color;
        _shadow.sortingOrder = order - 1;
        _slime.sortingOrder = 81 - Mathf.RoundToInt(_slimePosition.z);
        Camera camera = Camera.main;
        if (camera != null)
        {
            _visual.transform.rotation = camera.transform.rotation;
            _slime.transform.rotation = camera.transform.rotation;
        }
        UpdateHealthBar(order, camera);
    }

    private void UpdateHealthBar(int bodyOrder, Camera camera)
    {
        if (_healthBar == null)
        {
            _healthBar = transform.Find("Health background");
            if (_healthBar == null)
            {
                return;
            }
            _healthBackground = _healthBar.GetComponent<SpriteRenderer>();
            _healthFill = _healthBar.Find("Health").GetComponent<SpriteRenderer>();
        }

        _healthBar.position = AimPosition + Vector3.up * 0.68f;
        if (camera != null)
        {
            _healthBar.rotation = camera.transform.rotation;
        }
        _healthBackground.sortingOrder = bodyOrder + 2;
        _healthFill.sortingOrder = bodyOrder + 3;
    }
}
