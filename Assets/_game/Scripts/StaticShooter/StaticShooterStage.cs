using UnityEngine;

// Perspective camera and world-space sprites: gameplay uses real X/Y/Z positions.
[DefaultExecutionOrder(-200)]
public sealed class StaticShooterStage : MonoBehaviour
{
    public static StaticShooterStage Instance { get; private set; }
    [SerializeField] private StaticShooterArt _art;
    [SerializeField] private bool _autoAim = true;
    [SerializeField] private Transform _bakedGround;
    private Camera _camera;
    private Shooter _shooter;
    private Transform _hero;
    public Transform CollectionTarget { get; private set; }
    private RevolverVisual _weapon;
    private Vector2 _look;
    private Vector3 _cameraRestPosition;
    private Sprite _leftForeground;
    private Sprite _rightForeground;
    public Transform GroundSurface { get; private set; }
    public bool AutoAim => _autoAim;
    public Sprite EnemySprite => _art.Enemy;
    public Vector3 ShotOrigin => _weapon.Muzzle.position;
    public RevolverVisual Weapon => _weapon;
    public ProjectileVisual ProjectilePrefab => _art.ProjectilePrefab.GetComponent<ProjectileVisual>();
    public Vector3 AimPoint => AimAtScreen(Input.mousePosition);

    public Vector3 AimAtScreen(Vector2 screenPosition)
    {
        Ray ray = _camera.ScreenPointToRay(screenPosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 150, 1 << 0, QueryTriggerInteraction.Collide))
        {
            return hit.point;
        }
        return ray.GetPoint(75);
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
        GunslingerVisual character = _hero.GetComponent<GunslingerVisual>();
        _weapon = Instantiate(_art.RevolverPrefab, character.WeaponSocket, false).GetComponent<RevolverVisual>();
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
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Courtyard ground XZ";
            ground.transform.SetParent(parent, false);
            ground.transform.position = new Vector3(0, -0.02f, 40);
            ground.transform.localScale = new Vector3(12, 1, 12);
            groundSurface = ground.transform;
            ground.GetComponent<Renderer>().sharedMaterial = _art.GroundMaterial;
            Collider collider = ground.GetComponent<Collider>();
            if (Application.isPlaying)
            {
                Destroy(collider);
            }
            else
            {
                DestroyImmediate(collider);
            }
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
        if (Input.GetKeyDown(KeyCode.F))
        {
            _autoAim = !_autoAim;
        }
        bool combat = RunDirector.Instance != null && RunDirector.Instance.CombatActive;
        Cursor.visible = !combat;
        if (!combat)
        {
            return;
        }
        Vector2 target = new Vector2(Input.mousePosition.x / Mathf.Max(1, Screen.width) - 0.5f,
            Input.mousePosition.y / Mathf.Max(1, Screen.height) - 0.5f);
        _look = Vector2.Lerp(_look, target, 1 - Mathf.Exp(-6 * Time.unscaledDeltaTime));
    }

    private void LateUpdate()
    {
        // A small real camera translation produces depth-dependent parallax naturally.
        _camera.transform.position = _cameraRestPosition + new Vector3(_look.x * 0.65f, _look.y * 0.22f, 0);
        Vector3 target = ResolveAimTarget();
        _weapon.AimAt(target, _camera.transform.up);
        _weapon.UpdatePose(Time.unscaledDeltaTime);
    }

    private Vector3 ResolveAimTarget()
    {
        Enemy nearest = _autoAim ? _shooter.GetNearestEnemy() : null;
        return nearest != null ? nearest.AimPosition : AimPoint;
    }

    public Vector3 GetShotDirection()
    {
        Vector3 target = ResolveAimTarget();
        _weapon.AimAt(target, _camera.transform.up);
        return (target - ShotOrigin).normalized;
    }

    public void Recoil()
    {
        _weapon.Fire();
    }

    private void OnGUI()
    {
        GUIStyle text = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.UpperRight };
        GUI.Label(new Rect(Screen.width - 290, 42, 270, 35), _autoAim ? "F · Автонаведение" : "F · Ручной прицел", text);
        if (RunDirector.Instance == null || !RunDirector.Instance.CombatActive)
        {
            return;
        }
        Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
        GUI.color = new Color(1, 0.91f, 0.67f);
        GUI.DrawTexture(new Rect(mouse.x - 12, mouse.y, 8, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mouse.x + 5, mouse.y, 8, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mouse.x, mouse.y - 12, 2, 8), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(mouse.x, mouse.y + 5, 2, 8), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void OnDestroy()
    {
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
