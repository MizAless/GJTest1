using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class WesternBillboard : MonoBehaviour
{
    [SerializeField] private bool _faceCamera = true;
    [SerializeField] private bool _groundShadow = true;
    [SerializeField, Range(0, 1)] private float _shadowDepth = 0.2f;
    private Camera _camera;

    private void Start()
    {
        _camera = Camera.main;
        EnsureGroundShadow();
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
        if (!_faceCamera || _camera == null || gameObject.name == "Shadow")
        {
            return;
        }
        Vector3 awayFromCamera = transform.position - _camera.transform.position;
        awayFromCamera.y = 0;
        if (awayFromCamera.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(awayFromCamera, Vector3.up);
        }
    }
}
