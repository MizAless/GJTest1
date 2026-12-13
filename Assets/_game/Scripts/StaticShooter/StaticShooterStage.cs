using UnityEngine;

// Perspective camera and world-space sprites: gameplay uses real X/Y/Z positions.
[DefaultExecutionOrder(-200)]
public sealed class StaticShooterStage : MonoBehaviour
{
    public static StaticShooterStage Instance { get; private set; }
    [SerializeField] private StaticShooterArt _art;
    [SerializeField] private bool _autoAim = true;
    [SerializeField] private Transform _bakedGround;
    [Header("Shoulder aim")]
    [SerializeField, Min(0.01f)] private float _mouseLookSensitivity = 2f;
    [SerializeField, Range(0f, 35f)] private float _yawLimit = 19f;
    [SerializeField, Range(0f, 25f)] private float _pitchLimit = 12f;

    [Header("Enemy attack line")]
    [SerializeField, Min(0.1f)] private float _attackLineDistance = 1.35f;
    [SerializeField, Min(0.1f)] private float _attackLineHalfWidth = 2.2f;
    private const float AttackLineTolerance = 0.06f;

    private Camera _camera;
    private Quaternion _cameraRestRotation;
    private float _cameraRestFov;
    private GunslingerVisual _character;
    private Vector2 _shoulderLook;
    private bool _shoulderAim;
    private bool _ownsCursorLock;
    internal bool IsInspectingHud => _shoulderAim && Input.GetKey(KeyCode.LeftAlt);
    private int? _coveredCameraMask;
    private Shooter _shooter;
    private Transform _hero;
    public Transform CollectionTarget { get; private set; }
    private RevolverVisual _weapon;
    private ProjectileImpact _projectileImpact;
    private Vector2 _look;
    private Vector2? _autoReticlePosition;
    private Vector3 _cameraRestPosition;
    private Sprite _leftForeground;
    private Sprite _rightForeground;
    public Transform GroundSurface { get; private set; }
    public bool AutoAim => _autoAim;
    public Sprite EnemySprite => _art.Enemy;
    public Vector3 ShotOrigin => _weapon.Muzzle.position;
    public RevolverVisual Weapon => _weapon;
    public ProjectileVisual ProjectilePrefab => _art.ProjectilePrefab.GetComponent<ProjectileVisual>();
    public Vector3 AimPoint => _shoulderAim
        ? AimAlongRay(_camera.ViewportPointToRay(new Vector3(0.5f, 0.5f)))
        : AimAtScreen(Input.mousePosition);

    public Vector3 AimAtScreen(Vector2 screenPosition)
    {
        return AimAlongRay(_camera.ScreenPointToRay(screenPosition));
    }

    private static Vector3 AimAlongRay(Ray ray)
    {
        if (Physics.Raycast(ray, out RaycastHit hit, 150, 1 << 0, QueryTriggerInteraction.Collide))
        {
            return hit.point;
        }
        return ray.GetPoint(75);
    }

    internal void SetArenaCovered(bool covered)
    {
        if (covered && !_coveredCameraMask.HasValue)
        {
            _coveredCameraMask = _camera.cullingMask;
            _camera.cullingMask = 0;
        }
        else if (!covered && _coveredCameraMask.HasValue)
        {
            _camera.cullingMask = _coveredCameraMask.Value;
            _coveredCameraMask = null;
        }
    }

    public void SetAutoAim(bool enabled)
    {
        _autoAim = enabled;
    }

    private void Awake()
    {
        Instance = this;
        _camera = Camera.main;
        GroundSurface = _bakedGround;
        if (GroundSurface == null)
        {
            ConfigureCamera(_camera);
            DisableLegacyRenderers();
            Transform scenery = new GameObject("Western scenery").transform;
            scenery.SetParent(transform, false);
            GroundSurface = CreateDefaultScenery(scenery);
        }
        _cameraRestPosition = _camera.transform.position;
        _cameraRestRotation = _camera.transform.rotation;
        _cameraRestFov = _camera.fieldOfView;
        _shooter = FindAnyObjectByType<Shooter>();
        _shooter.transform.position = new Vector3(0, 0, -5);
        foreach (Collider2D collider in _shooter.GetComponents<Collider2D>())
        {
            collider.enabled = false;
        }
        _hero = Instantiate(_art.HeroPrefab, transform).transform;
        _hero.SetPositionAndRotation(
            _camera.ViewportToWorldPoint(new Vector3(0.20f, 0.23f, 4.8f)),
            _camera.transform.rotation);
        CollectionTarget = new GameObject("Loot collection target").transform;
        CollectionTarget.SetParent(_hero, false);
        CollectionTarget.localPosition = new Vector3(0.3f, 0.6f, 0);
        _character = _hero.GetComponent<GunslingerVisual>();
        _weapon = Instantiate(_art.RevolverPrefab, _character.WeaponSocket, false).GetComponent<RevolverVisual>();
        SetShoulderAim(true);
    }

    private void Start()
    {
        CreateAttackLine();
    }

    internal Vector3 AttackLinePoint(Vector3 enemyPosition)
    {
        Vector3 player = _shooter.transform.position;
        float x = Mathf.Clamp(enemyPosition.x, player.x - _attackLineHalfWidth, player.x + _attackLineHalfWidth);
        return new Vector3(x, enemyPosition.y, player.z + _attackLineDistance);
    }

    internal bool IsAtAttackLine(Vector3 enemyPosition)
    {
        return (AttackLinePoint(enemyPosition) - enemyPosition).sqrMagnitude <= AttackLineTolerance * AttackLineTolerance;
    }

    private void CreateAttackLine()
    {
        const int pointCount = 25;
        var marker = new GameObject("Enemy attack line", typeof(LineRenderer));
        marker.transform.SetParent(transform, false);
        LineRenderer line = marker.GetComponent<LineRenderer>();
        line.sharedMaterial = _hero.GetComponentInChildren<SpriteRenderer>().sharedMaterial;
        line.positionCount = pointCount;
        line.startWidth = 0.045f;
        line.endWidth = 0.045f;
        line.startColor = new Color(1f, 0.59f, 0.25f, 0.78f);
        line.endColor = line.startColor;
        line.sortingOrder = -280;
        Collider ground = GroundSurface.GetComponent<Collider>();

        Vector3 center = AttackLinePoint(_shooter.transform.position);
        for (int i = 0; i < pointCount; i++)
        {
            float x = Mathf.Lerp(-_attackLineHalfWidth, _attackLineHalfWidth, i / (pointCount - 1f));
            Vector3 point = center + Vector3.right * x;
            if (ground != null && ground.Raycast(new Ray(point + Vector3.up * 3f, Vector3.down), out RaycastHit hit, 6f))
            {
                point.y = hit.point.y;
            }

            line.SetPosition(i, point + Vector3.up * 0.045f);
        }
    }

    public static void ConfigureCamera(Camera camera)
    {
        camera.orthographic = false;
        camera.fieldOfView = 50;
        camera.farClipPlane = 180;
        camera.transform.SetPositionAndRotation(new Vector3(0, 4, -10),
            Quaternion.LookRotation(new Vector3(0, -2.4f, 32)));
        camera.backgroundColor = new Color(0.55f, 0.29f, 0.23f);
    }

    public static void DisableLegacyRenderers()
    {
        foreach (Renderer oldRenderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (oldRenderer is SpriteRenderer || oldRenderer is MeshRenderer)
            {
                oldRenderer.enabled = false;
            }
        }
    }

    public Transform CreateDefaultScenery(Transform parent,
        System.Func<GameObject, Transform, GameObject> instantiatePrefab = null)
    {
        Transform groundSurface;
        CreateSprite(parent, "Sunset fortress", _art.Backdrop, new Vector3(0, 38, 100), new Vector2(210, 118), -300);
        if (_art.GroundMaterial != null)
        {
            var ground = new GameObject("Courtyard ground XZ");
            ground.layer = Physics.IgnoreRaycastLayer;
            ground.transform.SetParent(parent, false);
            ground.transform.position = new Vector3(0, -0.02f, 40);
            ground.AddComponent<ProceduralGround>();
            ground.GetComponent<MeshRenderer>().sharedMaterial = _art.GroundMaterial;
            groundSurface = ground.transform;
        }
        else
        {
            SpriteRenderer ground = CreateSprite(parent, "Courtyard ground", _art.Ground,
                new Vector3(0, -0.05f, 40), new Vector2(100, 120), -290);
            ground.transform.rotation = Quaternion.Euler(90, 0, 0);
            groundSurface = new GameObject("Blood collision plane").transform;
            groundSurface.SetParent(parent, false);
            groundSurface.position = ground.transform.position;
        }
        CreateSprite(parent, "Side ruins", _art.SideRuins, new Vector3(0, 12.1f, 23), new Vector2(43, 24.2f), -200);
        CreateForeground(parent);
        if (_art.WesternSceneryPrefab != null)
        {
            if (instantiatePrefab == null)
            {
                Instantiate(_art.WesternSceneryPrefab, parent, false);
            }
            else
            {
                instantiatePrefab(_art.WesternSceneryPrefab, parent);
            }
        }
        AddSceneryShadow(parent, new Vector3(-10, 0, 16), new Vector2(9, 5));
        AddSceneryShadow(parent, new Vector3(10, 0, 16), new Vector2(9, 5));
        AddSceneryShadow(parent, new Vector3(-7, 0, 2), new Vector2(7, 4));
        AddSceneryShadow(parent, new Vector3(8.51f, 0, 2), new Vector2(7, 4) * _art.RightForegroundScale);
        AddSceneryShadow(parent, new Vector3(-2, 0, -4), new Vector2(3, 2));
        return groundSurface;
    }

    private void CreateForeground(Transform parent)
    {
        // The source artwork contains both sides in one texture. Split its UVs so
        // the oversized right barrel can shrink without moving the left framing.
        Sprite source = _art.Foreground;
        Rect left = source.rect;
        left.width *= 0.5f;
        Rect right = left;
        right.x += left.width;
        _leftForeground = Sprite.Create(source.texture, left, Vector2.one * 0.5f,
            source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        _rightForeground = Sprite.Create(source.texture, right, new Vector2(0.74f, 0),
            source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        _leftForeground.name = "Foreground left framing";
        _rightForeground.name = "Foreground right barrel and fence";
        CreateSprite(parent, "Near crates and stones", _leftForeground, new Vector3(-5.75f, 6.47f, 2),
            new Vector2(11.5f, 12.94f), 190);
        // Anchor at the barrel's base, preserving its ground contact as size changes.
        CreateSprite(parent, "Near barrel and fence", _rightForeground, new Vector3(8.51f, 0, 2),
            new Vector2(11.5f, 12.94f) * _art.RightForegroundScale, 190);
    }

    private void AddSceneryShadow(Transform parent, Vector3 position, Vector2 size)
    {
        SpriteRenderer shadow = SoftGroundShadow.Create(parent, position + Vector3.up * 0.01f, size, -250);
        shadow.transform.rotation = Quaternion.Euler(90, 0, 0);
    }

    private static SpriteRenderer CreateSprite(Transform parent, string label, Sprite sprite, Vector3 position, Vector2 size, int order)
    {
        GameObject layer = new GameObject(label, typeof(SpriteRenderer));
        layer.transform.SetParent(parent, false);
        layer.transform.position = position;
        SpriteRenderer renderer = layer.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        layer.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1);
        return renderer;
    }

    private void Update()
    {
        bool combat = RunDirector.Instance != null && RunDirector.Instance.CombatActive;
        if (combat && Input.GetKeyDown(KeyCode.V))
        {
            SetShoulderAim(!_shoulderAim);
        }

        if (Input.GetKeyDown(KeyCode.F))
        {
            SetAutoAim(!_autoAim);
        }

        bool captureMouse = combat && _shoulderAim && !IsInspectingHud && Application.isFocused;
        bool wasLocked = _ownsCursorLock && Cursor.lockState == CursorLockMode.Locked;
        if (captureMouse && !wasLocked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            _ownsCursorLock = true;
        }
        else if (!captureMouse)
        {
            ReleaseCursorLock();
        }

        Cursor.visible = !combat || IsInspectingHud || !Application.isFocused;

        if (captureMouse && wasLocked && FindAutoTarget() == null)
        {
            ReadShoulderInput();
        }
    }

    private void SetShoulderAim(bool enabled)
    {
        if (_shoulderAim == enabled)
        {
            return;
        }

        _shoulderAim = enabled;
        // The extra vertical coverage keeps the nearby ground line in view.
        _camera.fieldOfView = enabled ? Mathf.Max(_cameraRestFov, 66f) : _cameraRestFov;
        _shoulderLook = Vector2.zero;
        _look = Vector2.zero;
        _autoReticlePosition = null;
        _camera.transform.SetPositionAndRotation(_cameraRestPosition, _cameraRestRotation);
        _character.SetShoulderPose(enabled, Vector2.zero);
    }

    private void ReadShoulderInput()
    {
        _shoulderLook.x = Mathf.Clamp(_shoulderLook.x + Input.GetAxisRaw("Mouse X") * _mouseLookSensitivity,
            -_yawLimit, _yawLimit);
        _shoulderLook.y = Mathf.Clamp(_shoulderLook.y - Input.GetAxisRaw("Mouse Y") * _mouseLookSensitivity,
            -_pitchLimit, _pitchLimit);
        ApplyShoulderLook();
    }

    private void ApplyShoulderLook()
    {
        // Orbit around the stationary hero so the shoulder keeps its place in the frame.
        Quaternion turn = Quaternion.Euler(_shoulderLook.y, _shoulderLook.x, 0f);
        Vector3 offset = _cameraRestPosition - _hero.position;
        _camera.transform.SetPositionAndRotation(_hero.position + turn * offset, turn * _cameraRestRotation);

        _character.SetShoulderPose(true, _shoulderLook);
    }

    private void ReleaseCursorLock()
    {
        if (_ownsCursorLock)
        {
            Cursor.lockState = CursorLockMode.None;
            _ownsCursorLock = false;
        }
    }

    private void LateUpdate()
    {
        bool combat = RunDirector.Instance != null && RunDirector.Instance.CombatActive;
        if (_coveredCameraMask.HasValue)
        {
            return;
        }

        if (_shoulderAim)
        {
            Enemy shoulderTarget = combat ? FindAutoTarget() : null;
            Vector3 aimPoint;
            if (shoulderTarget != null)
            {
                aimPoint = shoulderTarget.AimPosition;
                CenterShoulderCamera(aimPoint);
            }
            else
            {
                aimPoint = AimPoint;
            }

            _weapon.AimAt(aimPoint, _camera.transform.up);
            _weapon.UpdatePose(Time.unscaledDeltaTime);
            return;
        }

        Enemy enemy = combat ? FindAutoTarget() : null;
        Vector2 mouse = Input.mousePosition;
        Vector2 lookTarget = _look;
        if (enemy != null)
        {
            // Project from the rest pose so moving the camera does not feed back into its own target.
            Vector3 cameraOffset = _camera.transform.position - _cameraRestPosition;
            Vector3 viewport = _camera.WorldToViewportPoint(enemy.AimPosition + cameraOffset);
            lookTarget = viewport.z > 0f
                ? new Vector2(Mathf.Clamp01(viewport.x) - 0.5f, Mathf.Clamp01(viewport.y) - 0.5f)
                : Vector2.zero;
        }
        else if (combat)
        {
            Vector3 viewport = _camera.ScreenToViewportPoint(mouse);
            lookTarget = new Vector2(viewport.x - 0.5f, viewport.y - 0.5f);
        }

        float deltaTime = Time.unscaledDeltaTime;
        _look = Vector2.Lerp(_look, lookTarget, 1f - Mathf.Exp(-6f * deltaTime));
        // A small real camera translation produces depth-dependent parallax naturally.
        Vector3 position = _cameraRestPosition + new Vector3(_look.x * 0.65f, _look.y * 0.22f, 0);
        if (_camera.transform.position != position)
        {
            _camera.transform.position = position;
        }

        Vector3 aim = enemy != null ? enemy.AimPosition : AimPoint;
        _weapon.AimAt(aim, _camera.transform.up);
        _weapon.UpdatePose(deltaTime);
        if (enemy != null)
        {
            Vector3 screenPoint = _camera.WorldToScreenPoint(aim);
            _autoReticlePosition = screenPoint.z > 0f
                ? new Vector2(Mathf.Clamp(screenPoint.x, 12f, Screen.width - 12f),
                    Mathf.Clamp(screenPoint.y, 12f, Screen.height - 12f))
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }
        else
        {
            _autoReticlePosition = null;
        }
    }

    private void CenterShoulderCamera(Vector3 target)
    {
        Vector3 restDirection = Quaternion.Inverse(_cameraRestRotation) * (target - _cameraRestPosition);
        _shoulderLook.x = Mathf.Clamp(Mathf.Atan2(restDirection.x, restDirection.z) * Mathf.Rad2Deg,
            -_yawLimit, _yawLimit);
        float horizontal = new Vector2(restDirection.x, restDirection.z).magnitude;
        _shoulderLook.y = Mathf.Clamp(-Mathf.Atan2(restDirection.y, horizontal) * Mathf.Rad2Deg,
            -_pitchLimit, _pitchLimit);
        ApplyShoulderLook();
        _camera.transform.rotation = Quaternion.LookRotation(target - _camera.transform.position, Vector3.up);
    }

    private Enemy FindAutoTarget()
    {
        return AutoAim ? _shooter.GetNearestEnemy() : null;
    }

    public Vector3 GetShotDirection()
    {
        Enemy enemy = FindAutoTarget();
        Vector3 target = enemy != null ? enemy.AimPosition : AimPoint;
        _weapon.AimAt(target, _camera.transform.up);
        return (target - ShotOrigin).normalized;
    }

    internal void PlayProjectileImpact(Enemy enemy, Vector3 point, Vector3 direction, Color tint,
        bool hasElement, float delay, ParticleSystem materialSource)
    {
        if (_projectileImpact == null)
        {
            _projectileImpact = gameObject.AddComponent<ProjectileImpact>();
        }

        _projectileImpact.Play(enemy, point, direction, tint, hasElement, delay, materialSource);
    }

    public void Recoil()
    {
        _weapon.Fire();
    }

    private void OnGUI()
    {
        GUIStyle text = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.UpperRight };
        if (RunDirector.Instance == null || !RunDirector.Instance.CombatActive)
        {
            return;
        }

        string aimLabel = _autoAim ? "F ? ?????????????" : "F ? ?????? ??????";
        if (_shoulderAim)
        {
            aimLabel += "   V ? ???   Alt ? ??????";
        }
        else
        {
            aimLabel += "   V ? ??-?? ?????";
        }

        GUI.Label(new Rect(Screen.width - 480, 42, 460, 35), aimLabel, text);
        Vector2 screenPosition = _shoulderAim
            ? _camera.pixelRect.center
            : _autoReticlePosition ?? (Vector2)Input.mousePosition;
        Vector2 mouse = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        GUI.color = new Color(1, 0.91f, 0.67f);
        GUI.DrawTexture(new Rect(mouse.x - 12, mouse.y, 8, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mouse.x + 5, mouse.y, 8, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mouse.x, mouse.y - 12, 2, 8), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mouse.x, mouse.y + 5, 2, 8), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void OnDestroy()
    {
        if (_camera != null)
        {
            SetArenaCovered(false);
        }
        ReleaseCursorLock();
        Cursor.visible = true;
        if (Application.isPlaying && _leftForeground != null)
        {
            Destroy(_leftForeground);
        }
        if (Application.isPlaying && _rightForeground != null)
        {
            Destroy(_rightForeground);
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
