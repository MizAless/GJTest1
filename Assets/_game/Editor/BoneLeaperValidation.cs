using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameEconomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BoneLeaperValidation
{
    private static double _started;
    private static bool _oldEnabled;
    private static EnterPlayModeOptions _oldOptions;
    private static int _phase;
    private static BoneLeaper _actor;
    private static Enemy _enemy;
    private static ParticleSystem _telegraph;
    private static float _time;
    private static float _downStarted;
    private static Vector3 _standingBodyScale;
    private static Vector3 _pausePosition;
    private static Vector3 _frozenPosition;
    private static int _deaths;
    private static EnemyDeathInfo _lastDeath;
    private static GameObject _prefab;

    public static void RepairAndRun()
    {
        BoneLeaperAuthoring.RepairDefaultImports();
        Run();
    }

    public static void Run()
    {
        BoneLeaperAuthoring.Build();
        _prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_game/Prefabs/Enemies/BoneLeaper.prefab");
        Require(_prefab != null && _prefab.GetComponent<EnemyBehaviour>() != null, "Missing independent leaper prefab");
        BoneLeaperSettings settings = Resources.Load<BoneLeaperSettings>("Enemies/BoneLeaperSettings");
        Require(settings.Idle != null && settings.RunA != null && settings.RunB != null && settings.Prepare != null
            && settings.Fallen != null && settings.Rising != null && settings.Jump != null && settings.Land != null
            && settings.Attack != null, "Missing state sprites");
        EnemySpawnTable table = Resources.Load<EnemySpawnTable>(EnemySpawnTable.ResourcePath);
        Require(table.Resolve(1, 1, 2, 30) == null && table.Resolve(1, 2, 2, 30) == _prefab
            && table.Resolve(5, 2, 0, 200) == null, "Spawn rule must preserve ordinary opening and bosses");
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup - _started < 180, "Leaper validation timed out at phase " + _phase);
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
                return;
            }
            RunDirector run = RunDirector.Instance;
            if (!Application.isPlaying || run == null || StaticShooterStage.Instance == null)
            {
                return;
            }
            if (_phase == 0 && run.Pack == 1 && G.Enemies.Count == 2 && !G.EnemySpawner.IsSpawning)
            {
                foreach (Enemy enemy in G.Enemies.ToArray())
                {
                    enemy.TakeDamage(10000, Color.white, Vector3.zero);
                }
                _phase = 1;
            }
            else if (_phase == 1 && run.Pack == 2 && !G.EnemySpawner.IsSpawning)
            {
                _actor = Object.FindAnyObjectByType<BoneLeaper>();
                Require(_actor != null, "Leaper must spawn through the real group spawner");
                _enemy = _actor.GetComponent<Enemy>();
                _telegraph = _actor.GetComponentInChildren<ParticleSystem>(true);
                Require(_actor.GetComponent<ApproachingEnemyVisual>() == null, "Default visual must not overwrite state sprites");
                run.StopAllCoroutines();
                foreach (Enemy other in G.Enemies.Where(enemy => enemy != _enemy))
                {
                    other.enabled = false;
                    other.transform.position = new Vector3(0, 0, 1000);
                }
                run.Economy.EnemyDied += death =>
                {
                    _deaths++;
                    _lastDeath = death;
                };
                _phase = 2;
            }
            else if (_phase == 2 && _actor.State == BoneLeaperState.Preparing)
            {
                float distance = Vector3.Distance(_actor.transform.position, run.Shooter.transform.position);
                float expected = _actor.InitialDistance * (1 - _actor.Settings.TravelFraction);
                Require(Mathf.Abs(distance - expected) < 0.05f, "Must stop after covering two thirds of initial distance");
                _time = Time.time;
                _phase = 3;
            }
            else if (_phase == 3 && Time.time - _time >= 0.25f)
            {
                Require(_actor.State == BoneLeaperState.Preparing && _telegraph.isPlaying && _telegraph.particleCount > 0,
                    "Preparation needs a visible independent roar effect");
                Require(_telegraph.GetComponentsInChildren<SpriteRenderer>().Length == 2, "Persistent preparation signs missing");
                Capture("prepare");
                _pausePosition = _actor.transform.position;
                _time = Time.realtimeSinceStartup;
                Time.timeScale = 0;
                _phase = 4;
            }
            else if (_phase == 4 && Time.realtimeSinceStartup - _time >= 0.3f)
            {
                Require(_actor.State == BoneLeaperState.Preparing && _actor.transform.position == _pausePosition,
                    "Pause must freeze attack timing");
                Time.timeScale = 1;
                _standingBodyScale = _actor.GetComponentInChildren<BoxCollider>().transform.localScale;
                Shoot(run, 0.1f);
                _phase = 5;
            }
            else if (_phase == 5 && _actor.State == BoneLeaperState.Down)
            {
                Require(_enemy.Health < 30 && !_telegraph.isPlaying && _telegraph.particleCount == 0,
                    "Projectile hit must knock down and immediately clear telegraph");
                BoxCollider fallenHitbox = _actor.GetComponentInChildren<BoxCollider>();
                Require(Vector3.Distance(fallenHitbox.transform.localScale, _standingBodyScale * 1.4f) < 0.001f,
                    "Fallen pose must scale to 140 percent of the standing scale");
                Require(Vector3.Distance(_actor.AimPosition, fallenHitbox.bounds.center) < 0.01f,
                    "Aim point must follow the fallen body");
                _downStarted = Time.time;
                _phase = 6;
            }
            else if (_phase == 6 && Time.time - _downStarted >= 0.25f)
            {
                Capture("down");
                Shoot(run, 0.1f);
                _phase = 7;
            }
            else if (_phase == 7 && _actor.State == BoneLeaperState.Rising)
            {
                Require(Time.time - _downStarted < 1.18f, "Repeated hit extended knockdown");
                Require(_enemy.Health <= 28, "Fallen target must remain hittable");
                Require(Vector3.Distance(_actor.GetComponentInChildren<BoxCollider>().transform.localScale,
                    _standingBodyScale) < 0.001f, "Rising pose must restore the standing scale");
                _phase = 8;
            }
            else if (_phase == 8 && _actor.State == BoneLeaperState.Leaping)
            {
                _phase = 9;
            }
            else if (_phase == 9 && _actor.AimPosition.y > 2.2f)
            {
                Capture("leap");
                // A real cold overload freezes the actor in its current airborne pose.
                _enemy.ReceiveHit(new CombatProfile { All = 0.01f, Properties = new AmmoProperties { Chill = 3, Overload = true } }, Vector3.zero);
                Require(_enemy.Frozen && _actor.State == BoneLeaperState.Leaping, "Airborne hit must not knock down");
                _frozenPosition = _actor.AimPosition;
                _time = Time.time;
                _phase = 10;
            }
            else if (_phase == 10 && Time.time - _time > 0.25f)
            {
                Require(Vector3.Distance(_actor.AimPosition, _frozenPosition) < 0.01f, "Freeze must stop leap progression");
                _enemy.ReceiveHit(new CombatProfile { All = 0.01f }, Vector3.zero);
                Require(!_enemy.Frozen && _enemy.IsAlive, "Normal hit must resume frozen actor through existing shatter rules");
                _phase = 11;
            }
            else if (_phase == 11 && _actor.State == BoneLeaperState.Landing)
            {
                Require(Mathf.Approximately(run.PlayerHealth.Health, 80), "Leap must deal exactly 20 damage");
                _time = Time.time;
                Capture("land");
                _phase = 12;
            }
            else if (_phase == 12 && Time.time - _time > 0.95f)
            {
                Require(Mathf.Approximately(run.PlayerHealth.Health, 80), "Leap must not stack a regular contact hit before cooldown");
                _phase = 13;
            }
            else if (_phase == 13 && run.PlayerHealth.Health < 80)
            {
                Require(Mathf.Approximately(run.PlayerHealth.Health, 70), "Regular melee after landing must deal 10");
                Require(Time.time - _time >= _actor.Settings.MeleeCooldown, "Melee cooldown after landing was skipped");
                _enemy.ReceiveHit(new CombatProfile { All = 100 }, Vector3.zero);
                Require(_deaths == 1, "Death/loot must be published exactly once");
                Require(!_telegraph.isPlaying, "Dead actor must not keep roaring");
                GameObject root = Object.Instantiate(_prefab, new Vector3(3, 0, 15), Quaternion.identity);
                _actor = root.GetComponent<BoneLeaper>();
                _enemy = root.GetComponent<Enemy>();
                _enemy.Configure(30);
                G.Enemies.Add(_enemy);
                _phase = 14;
            }
            else if (_phase == 14 && _actor.State == BoneLeaperState.Leaping && _actor.AimPosition.y > 2.2f)
            {
                Shoot(run, 100);
                _phase = 15;
            }
            else if (_phase == 15 && _enemy == null)
            {
                Require(_deaths == 2 && Mathf.Approximately(_lastDeath.Position.y, 0), "Airborne death must keep loot position on XZ ground");
                Require(_lastDeath.AimPosition.y > 1.5f, "Airborne death must retain actual body aim position");
                Require(Mathf.Approximately(run.PlayerHealth.Health, 70), "Killed airborne actor must not land a delayed hit");
                Require(run.Economy.IsActive, "Leaper death must preserve run scope");
                Debug.Log("BONE_LEAPER_VALIDATION_PASSED: real spawn, two-thirds stop, telegraph, pause, projectile knockdown, fallen hitbox, no knockdown refresh, freeze, leap 20, melee cooldown/10, airborne kill, exactly-once loot at ground");
                Finish(0);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void Shoot(RunDirector run, float multiplier)
    {
        Physics.SyncTransforms();
        Vector3 origin = StaticShooterStage.Instance.ShotOrigin;
        ShotContext context = new ShotContext { Owner = run.Shooter };
        CombatProfile profile = new CombatProfile { All = multiplier };
        run.Shooter.SpawnProjectile(context, profile, origin, (_actor.AimPosition - origin).normalized, new HashSet<int>());
    }

    private static void Capture(string name)
    {
        Directory.CreateDirectory(".utmp/Artifacts/bone-leaper");
        RenderTexture target = new RenderTexture(1280, 720, 24);
        Camera camera = Camera.main;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        Texture2D pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        pixels.Apply();
        File.WriteAllBytes(".utmp/Artifacts/bone-leaper/" + name + ".png", pixels.EncodeToPNG());
        camera.targetTexture = null;
        RenderTexture.active = null;
        Object.Destroy(pixels);
        target.Release();
        Object.Destroy(target);
    }

    private static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        Time.timeScale = 1;
        EditorApplication.playModeStateChanged += ExitAfterPlay;
        EditorApplication.isPlaying = false;
        void ExitAfterPlay(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }
            EditorApplication.playModeStateChanged -= ExitAfterPlay;
            EditorSettings.enterPlayModeOptionsEnabled = _oldEnabled;
            EditorSettings.enterPlayModeOptions = _oldOptions;
            EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
