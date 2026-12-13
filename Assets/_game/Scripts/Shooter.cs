using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

public class ShotContext
{
    public Shooter Owner;
    public int Pending, Spawned, Hits;
    public bool Active = true, LimitReported;
    public readonly HashSet<EnemyLife> HitTargets = new HashSet<EnemyLife>();
    public bool Reserve()
    {
        if (!Active || Spawned >= 160)
        {
            if (!LimitReported && RunUI.Instance != null) RunUI.Instance.Note("Предел цепочки: 160 снарядов.");
            LimitReported = true; return false;
        }
        Spawned++; Pending++; return true;
    }
}

public class Shooter : MonoBehaviour
{
    [SerializeField] BulletContainer _bulletContainer;
    [SerializeField] Bullet _bulletPrefab;
    [SerializeField] ParticleSystem _shootVFX;
    [SerializeField, Min(0), Tooltip("Projectile speed in legacy 2D scenes.")]
    private float _shootForce = 150;
    [SerializeField, Min(0)] private float _shotInterval = 0.15f;
    private float _nextShotTime;
    private bool _shotBuffered;
    private int _activeShots;
    private int _launchingShots;
    private int _startedShots;
    public BulletContainer Container => _bulletContainer;
    public bool IsFiring => _activeShots > 0;
    public int CompletedShots { get; private set; }
    readonly HashSet<EnemyLife> _pastTargets = new HashSet<EnemyLife>();
    void Start() { _bulletContainer.Init(); }
    public Enemy GetNearestEnemy() => Nearest(transform.position,null);
    public static Enemy Nearest(Vector3 from, HashSet<int> excluded)
    {
        return G.Enemies.Where(e=>e!=null&&e.IsAlive&&(excluded==null||!excluded.Contains(e.LifeId))).OrderBy(e=>(e.transform.position-from).sqrMagnitude).FirstOrDefault();
    }
    public bool TryFire()
    {
        if (Time.time < _nextShotTime || (RunDirector.Instance != null && !RunDirector.Instance.CombatActive))
        {
            return false;
        }
        if (!_bulletContainer.BeginShot(out int slot))
        {
            return false;
        }

        // Cadence is measured from launch, independent of burst length and projectile lifetime.
        _nextShotTime = Time.time + _shotInterval;
        _activeShots++;
        _launchingShots++;
        _startedShots++;
        StartCoroutine(Fire(slot, _startedShots));
        return true;
    }
    private IEnumerator Fire(int slot, int shotNumber)
    {
        var context = new ShotContext { Owner=this };
        AmmoItem[] layers = _bulletContainer.Layers(slot).ToArray();
        foreach (var layer in layers)
            if (layer.Trigger == AmmoTrigger.ShotNext || layer.Trigger == AmmoTrigger.ShotPrevious || layer.Trigger == AmmoTrigger.ShotTwo)
                foreach (int target in _bulletContainer.Destinations(slot,layer.Trigger)) _bulletContainer.Grant(slot,target,layer);
        var profile = _bulletContainer.Profiles[slot].Copy();
        profile.SourceActorId = GetInstanceID();
        yield return LaunchVolley(context,profile);
        foreach (var layer in layers)
        {
            if (layer.Trigger == AmmoTrigger.ShotNextEffect)
            {
                int next = _bulletContainer.Next(slot+1);
                _bulletContainer.NotifyTransfer(slot, next);
                CombatProfile nextProfile = _bulletContainer.Profiles[next].Copy();
                nextProfile.SourceActorId = GetInstanceID();
                yield return LaunchVolley(context, nextProfile);
            }
        }
        _launchingShots--;
        // Reload after emission finishes, without waiting for projectiles to hit or expire.
        if (_launchingShots == 0 && _bulletContainer.BulletsRemaining == 0)
        {
            StartCoroutine(_bulletContainer.Reload());
        }
        float end = Time.time + 3f;
        while (context.Pending > 0 && Time.time < end) yield return null;
        // Resolve past-target effects in cartridge order, even if later shots hit sooner.
        while (CompletedShots + 1 != shotNumber)
        {
            yield return null;
        }
        foreach (var layer in layers)
            if (layer.Trigger == AmmoTrigger.ShotPastTargets)
                foreach (var enemy in _pastTargets.ToArray())
                    if (enemy.IsAlive)
                    {
                        enemy.Enemy.ReceiveHit(profile, Vector3.zero);
                        context.HitTargets.Add(enemy);
                    }
        context.Active = false;
        _pastTargets.Clear();
        foreach (var enemy in context.HitTargets) if (enemy.IsAlive) _pastTargets.Add(enemy);
        CompletedShots++;
        _activeShots--;
    }
    IEnumerator LaunchVolley(ShotContext context, CombatProfile profile)
    {
        for (int repeat = 0; repeat <= profile.Properties.Burst; repeat++)
        {
            StaticShooterStage stage = StaticShooterStage.Instance;

            Vector3 direction;
            if (stage != null)
            {
                direction = stage.GetShotDirection();
            }
            else
            {
                Enemy target = GetNearestEnemy();
                Vector3 mouse = Input.mousePosition;
                mouse.z = -Camera.main.transform.position.z;
                Vector3 aim = target != null ? target.transform.position : Camera.main.ScreenToWorldPoint(mouse);
                direction = aim - transform.position;
            }
            if (stage == null)
            {
                direction.z = 0;
            }
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = stage == null ? Vector3.right : Vector3.forward;
            }
            direction.Normalize();
            Vector3 origin = stage != null ? stage.ShotOrigin : transform.position;
            int count = 1 + profile.Properties.Fan;
            for(int n=0;n<count;n++)
            {
                float angle = (n-(count-1)*.5f)*12f;
                Vector3 axis = stage != null ? Vector3.up : Vector3.forward;
                Vector3 ray = Quaternion.AngleAxis(angle, axis) * direction;
                SpawnProjectile(context,profile,origin,ray,null);
            }
            OnShoot(direction);
            if (repeat < profile.Properties.Burst) yield return new WaitForSeconds(.09f);
        }
    }
    public void SpawnProjectile(ShotContext context, CombatProfile profile, Vector3 from, Vector3 direction, HashSet<int> visited)
    {
        if (!context.Reserve()) return;
        var bullet = GameplayPool.Spawn(_bulletPrefab, from, Quaternion.identity);
        bullet.Configure(context,profile.Copy(),direction,_shootForce,visited);
    }
    void OnShoot(Vector3 direction)
    {
        GameAudio.Play(SoundCue.Shot, transform.position);
        if (StaticShooterStage.Instance != null)
        {
            StaticShooterStage.Instance.Recoil();
            if (_shootVFX != null)
            {
                _shootVFX.transform.position = StaticShooterStage.Instance.ShotOrigin;
            }
        }
        if (Camera.main != null && StaticShooterStage.Instance == null)
        {
            Camera.main.transform.DOKill(true);
            Camera.main.transform.DOPunchPosition(Vector3.one*.055f,.13f,12,1);
        }
        if (_shootVFX != null && StaticShooterStage.Instance == null) { _shootVFX.transform.rotation=Quaternion.LookRotation(direction); _shootVFX.Play(); }
    }
    private void Update()
    {
        bool combatActive = RunDirector.Instance == null || RunDirector.Instance.CombatActive;
        bool inspectingHud = StaticShooterStage.Instance != null && StaticShooterStage.Instance.IsInspectingHud;
        if (!combatActive || inspectingHud || _bulletContainer.IsReloading || _bulletContainer.BulletsRemaining == 0)
        {
            _shotBuffered = false;
            return;
        }

        float remainingCooldown = _nextShotTime - Time.time;
        if (remainingCooldown > _shotInterval / 3f)
        {
            return;
        }

        bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool firePressed = Input.GetKeyDown(KeyCode.Space) || (Input.GetMouseButtonDown(0) && !pointerOverUi);
        if (firePressed)
        {
            _shotBuffered = true;
        }

        if (_shotBuffered && Time.time >= _nextShotTime)
        {
            _shotBuffered = false;
            TryFire();
        }
    }

    internal void StopShotsForWaveSkip()
    {
        StopAllCoroutines();
        _activeShots = 0;
        _launchingShots = 0;
        CompletedShots = _startedShots;
        _shotBuffered = false;
        _nextShotTime = 0;
        _pastTargets.Clear();
        _bulletContainer.ResetAfterWaveSkip();

        foreach (Bullet bullet in FindObjectsByType<Bullet>(FindObjectsSortMode.None))
        {
            bullet.Cancel();
        }
    }

    private void OnDisable()
    {
        _shotBuffered = false;
    }
}
