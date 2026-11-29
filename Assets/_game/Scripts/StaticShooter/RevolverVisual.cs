using UnityEngine;

public sealed class RevolverVisual : MonoBehaviour
{
    [SerializeField] private Transform _muzzle;
    [SerializeField] private Transform _visual;
    [SerializeField] private ParticleSystem _muzzleFlash;
    [SerializeField, Min(0)] private float _kickDistance = 0.07f;
    [SerializeField] private Vector2 _spriteMuzzleOffset = new Vector2(0.61f, 0.225f);
    private const float MaxSpriteTilt = 28f;

    private float _recoil;
    private Vector3 _target;
    private Vector3 _aimUp;
    private Camera _camera;
    private SpriteRenderer _sprite;
    public Transform Muzzle => _muzzle;

    public void AimAt(Vector3 target, Vector3 up)
    {
        _target = target;
        _aimUp = up;
        Vector3 direction = target - transform.position;
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direction, up);
        }

        PlaceSpriteAndMuzzle();
    }

    public void UpdatePose(float deltaTime)
    {
        _recoil = Mathf.MoveTowards(_recoil, 0, deltaTime * 10);
        PlaceSpriteAndMuzzle();
    }

    private void PlaceSpriteAndMuzzle()
    {
        if (_camera == null)
        {
            _camera = Camera.main;
        }
        if (_camera == null)
        {
            return;
        }

        Vector3 hand = _camera.WorldToViewportPoint(transform.position);
        Vector3 target = _camera.WorldToViewportPoint(_target);
        if (_sprite == null)
        {
            _sprite = _visual.GetComponentInChildren<SpriteRenderer>();
        }

        float horizontal = (target.x - hand.x) * _camera.aspect;
        float facing = horizontal < -0.04f ? -1f : 1f;
        if (_sprite != null)
        {
            _sprite.flipX = facing < 0f;
        }

        float rise = target.y - hand.y;
        float run = Mathf.Max(0.1f, Mathf.Abs(horizontal));
        float tilt = Mathf.Clamp(Mathf.Atan2(rise, run) * Mathf.Rad2Deg, -MaxSpriteTilt, MaxSpriteTilt);

        _visual.position = transform.position - _camera.transform.right * (facing * _recoil * _kickDistance);
        _visual.rotation = _camera.transform.rotation * Quaternion.Euler(0, 0, facing * (tilt + _recoil * 8f));
        Vector3 muzzleOffset = new Vector3(_spriteMuzzleOffset.x * facing, _spriteMuzzleOffset.y, 0f);
        _muzzle.position = _visual.TransformPoint(muzzleOffset);
        Vector3 barrelDirection = _target - _muzzle.position;
        if (barrelDirection.sqrMagnitude > 0.001f)
        {
            _muzzle.rotation = Quaternion.LookRotation(barrelDirection, _aimUp);
        }
    }

    public void Fire()
    {
        _recoil = 1;
        if (_muzzleFlash != null)
        {
            _muzzleFlash.Play(true);
        }
    }
}
