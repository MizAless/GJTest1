using DG.Tweening;
using UnityEngine;

// Camera-facing core plus a persistent swept trail keeps fast shots readable at range.
public sealed class ProjectileVisual : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _glow;
    [SerializeField] private SpriteRenderer _core;
    [SerializeField] private TrailRenderer _trail;
    [SerializeField] private ParticleSystem _sparks;
    [SerializeField, Min(0.01f)] private float _diameter = 0.10f;
    [SerializeField, Min(1)] private float _minimumPixels = 5;
    private const float TracerSpeed = 500f;
    private const float TracerLength = 1.4f;
    private Color _color;
    public TrailRenderer Trail => _trail;

    public static float TravelTime(float distance) => distance / TracerSpeed;

    public void DrawHitscan(Vector3 start, Vector3 end, Color color)
    {
        if ((end - start).sqrMagnitude < 0.001f)
        {
            return;
        }

        var trace = new GameObject("Hitscan tracer", typeof(LineRenderer));
        LineRenderer line = trace.GetComponent<LineRenderer>();
        line.sharedMaterial = _core.sharedMaterial;
        line.sortingOrder = _trail.sortingOrder;
        line.positionCount = 2;
        line.SetPosition(0, start);
        line.SetPosition(1, start);
        line.startWidth = 0.036f;
        line.endWidth = 0.012f;
        Color flash = Color.Lerp(color, Color.white, 0.45f);
        line.startColor = new Color(flash.r, flash.g, flash.b, 0.85f);
        line.endColor = new Color(color.r, color.g, color.b, 0.5f);
        float distance = Vector3.Distance(start, end);
        Vector3 direction = (end - start) / distance;
        float travel = distance + TracerLength;
        DOVirtual.Float(0f, travel, TravelTime(travel), progress =>
        {
            float head = Mathf.Min(progress, distance);
            float tail = Mathf.Clamp(progress - TracerLength, 0f, distance);
            line.SetPosition(0, start + direction * head);
            line.SetPosition(1, start + direction * tail);
        }).SetEase(Ease.Linear).SetLink(trace).OnComplete(() => Destroy(trace));
    }

    public void Initialize(CombatProfile profile)
    {
        _color = profile.Color;
        _glow.color = new Color(_color.r, _color.g, _color.b, 0.4f);
        _core.color = new Color(1, 0.98f, 0.86f, 1);
        _trail.startColor = _color;
        _trail.endColor = new Color(_color.r, _color.g, _color.b, 0);
        ParticleSystem.MainModule main = _sparks.main;
        main.startColor = _color;
        if (profile.Properties.Burn > 0 || profile.Properties.Poison > 0 || profile.Properties.Chill > 0
            || profile.Properties.Bleed > 0 || profile.Properties.Puncture > 0)
        {
            _sparks.Play();
        }
        UpdateScale();
    }

    private void LateUpdate()
    {
        UpdateScale();
    }

    private void UpdateScale()
    {
        Camera camera = Camera.main;
        if (camera == null)
        {
            return;
        }
        float depth = Vector3.Dot(transform.position - camera.transform.position, camera.transform.forward);
        float worldPerPixel = 2 * Mathf.Max(0.1f, depth) * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f)
            / Mathf.Max(1, camera.pixelHeight);
        float diameter = Mathf.Max(_diameter, worldPerPixel * _minimumPixels);
        _core.transform.rotation = camera.transform.rotation;
        _glow.transform.rotation = camera.transform.rotation;
        _core.transform.localScale = Vector3.one * diameter;
        _glow.transform.localScale = Vector3.one * diameter * 1.6f;
        _trail.widthMultiplier = diameter * 0.45f;
    }

    public void Release()
    {
        // Keep the path visible briefly after impact instead of deleting it with the projectile.
        _trail.transform.SetParent(null, true);
        _trail.emitting = false;
        Destroy(_trail.gameObject, _trail.time + 0.05f);
        _sparks.transform.SetParent(null, true);
        _sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(_sparks.gameObject, 0.5f);
    }
}
