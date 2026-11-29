using UnityEngine;

public sealed class RevolverVisual : MonoBehaviour
{
    [SerializeField] private Transform _muzzle;
    [SerializeField] private Transform _visual;
    [SerializeField] private ParticleSystem _muzzleFlash;
    [SerializeField, Min(0)] private float _kickDistance = 0.07f;
    [SerializeField] private Vector2 _spriteMuzzleOffset = new Vector2(0.61f, 0.225f);
    private static readonly Quaternion SpriteSideView = Quaternion.Euler(0f, -90f, 0f);

    private float _recoil;
    private Vector3 _target;
    private Vector3 _aimUp;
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
        _visual.localPosition = Vector3.back * (_recoil * _kickDistance);
        _visual.localRotation = Quaternion.Euler(-_recoil * 8f, 0f, 0f) * SpriteSideView;
        _muzzle.position = _visual.TransformPoint(_spriteMuzzleOffset);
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
            _muzzleFlash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            _muzzleFlash.Play(true);
        }
    }
}
