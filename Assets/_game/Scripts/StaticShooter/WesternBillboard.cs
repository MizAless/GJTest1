using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class WesternBillboard : MonoBehaviour
{
    [SerializeField] private bool _faceCamera = true;
    [SerializeField] private bool _groundShadow = true;
    [SerializeField, Range(0, 1)] private float _shadowDepth = 0.2f;
    private const float RefreshDistanceSquared = 0.0025f;
    private Transform _camera;
    private Transform _prop;
    private Vector3 _lastCameraPosition;
    private Vector3 _lastPropPosition;
    private bool _hasFacing;

    private void Start()
    {
        EnsureGroundShadow();
        Camera camera = Camera.main;
        if (!_faceCamera || camera == null || gameObject.name == "Shadow")
        {
            enabled = false;
            return;
        }

        _prop = transform;
        _camera = camera.transform;
    }

    public void EnsureGroundShadow()
    {
        if (!_groundShadow || gameObject.name == "Shadow")
        {
            return;
        }

        SpriteRenderer prop = GetComponent<SpriteRenderer>();
        if (prop.sprite == null)
        {
            return;
        }

        Transform softShadow = transform.Find("Soft ground shadow");
        if (softShadow != null)
        {
            softShadow.gameObject.SetActive(false);
        }

        if (transform.Find("Shadow") != null)
        {
            return;
        }

        var shadow = new GameObject("Shadow", typeof(SpriteRenderer));
        shadow.layer = gameObject.layer;
        shadow.transform.SetParent(transform, false);
        shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 20f);
        shadow.transform.localScale = new Vector3(1f, Mathf.Clamp(_shadowDepth * 3f, 0.35f, 0.8f), 1f);

        // The ground mesh varies by a few centimeters. Keep the silhouette above it.
        float groundY = StaticShooterStage.Instance != null && StaticShooterStage.Instance.GroundSurface != null
            ? StaticShooterStage.Instance.GroundSurface.position.y
            : 0f;
        Vector3 position = shadow.transform.position;
        position.y = groundY + 0.04f;
        shadow.transform.position = position;

        SpriteRenderer silhouette = shadow.GetComponent<SpriteRenderer>();
        silhouette.sprite = prop.sprite;
        silhouette.sharedMaterial = prop.sharedMaterial;
        silhouette.flipX = prop.flipX;
        silhouette.flipY = prop.flipY;
        silhouette.color = new Color(0f, 0f, 0f, 0.45f);
        silhouette.sortingLayerID = prop.sortingLayerID;
        silhouette.sortingOrder = -250;
    }

    private void LateUpdate()
    {
        if (_camera == null)
        {
            return;
        }

        Vector3 cameraPosition = _camera.position;
        Vector3 propPosition = _prop.position;
        if (_hasFacing && (cameraPosition - _lastCameraPosition).sqrMagnitude < RefreshDistanceSquared
            && (propPosition - _lastPropPosition).sqrMagnitude < RefreshDistanceSquared)
        {
            return;
        }

        _hasFacing = true;
        _lastCameraPosition = cameraPosition;
        _lastPropPosition = propPosition;
        Vector3 awayFromCamera = propPosition - cameraPosition;
        awayFromCamera.y = 0;
        if (awayFromCamera.sqrMagnitude > 0.01f)
        {
            _prop.rotation = Quaternion.LookRotation(awayFromCamera, Vector3.up);
        }
    }
}
