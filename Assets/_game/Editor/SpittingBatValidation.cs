using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class SpittingBatValidation
{
    private static GameObject _prefab;
    private static SpittingBatSettings _settings;
    private static SpittingBat _bat;
    private static Enemy _enemy;
    private static SpriteRenderer _body;
    private static SpriteRenderer _slime;
    private static PlayerHealth _hero;
    private static Vector3 _start;
    private static float _previousOffset;
    private static bool _movedLeft;
    private static bool _movedRight;
    private static float _time;
    private static int _phase;
    private static double _deadline;
    private static bool _oldEnabled;
    private static EnterPlayModeOptions _oldOptions;

    public static void Run()
    {
        EnemySpawnTable table = Resources.Load<EnemySpawnTable>(EnemySpawnTable.ResourcePath);
        _prefab = table.Resolve(2, 1, 2, 30);
        _settings = Resources.Load<SpittingBatSettings>("Enemies/SpittingBatSettings");
        Require(_prefab != null && _prefab.GetComponent<SpittingBat>() != null, "Bat rule missing");
        Require(table.Resolve(1, 1, 2, 30) == null && table.Resolve(2, 1, 2, 50) == null
            && table.Resolve(2, 2, 2, 30)?.GetComponent<BoneLeaper>() != null, "Spawn rules overlap");
        Require(_settings.Slime != null && _settings.Windup != null && _settings.Spit != null,
            "Saved settings are missing sprite references");

        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _oldEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _deadline = EditorApplication.timeSinceStartup + 110;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < _deadline, "Validation timed out in phase " + _phase);
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
            }
            EditorApplication.QueuePlayerLoopUpdate();
            RunDirector run = RunDirector.Instance;
            if (!Application.isPlaying || run == null || !run.CombatActive)
            {
                return;
            }

            switch (_phase)
            {
                case 0:
                    SpawnIsolatedBat(run);
                    break;
                case 1:
                    CheckApproachAndShoot(run);
                    break;
                case 2:
                    if (_enemy.Health < 30)
                    {
                        Require(_body.sprite != _settings.Windup && !_slime.enabled, "Projectile did not cancel windup");
                        _time = Time.time;
                        _phase = 3;
                    }
                    break;
                case 3:
                    if (_slime.enabled)
                    {
                        Require(Time.time - _time >= _settings.RecoverySeconds, "Interrupted windup skipped recovery");
                        Require(_body.sprite == _settings.Spit && Mathf.Approximately(_hero.Health, 100), "Missing spit pose or instant damage");
                        _phase = 4;
                    }
                    break;
                case 4:
                    if (!_slime.enabled)
                    {
                        Require(Mathf.Approximately(_hero.Health, 100 - _settings.SlimeDamage), "Slime did not damage hero exactly once");
                        _phase = 5;
                    }
                    break;
                case 5:
                    if (_slime.enabled)
                    {
                        _enemy.TakeDamage(1000, Color.white, Vector3.zero);
                        Require(!_slime.enabled, "Death left an active projectile");
                        Debug.Log("SPITTING_BAT_VALIDATION_PASSED");
                        Finish(0);
                    }
                    break;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void SpawnIsolatedBat(RunDirector run)
    {
        run.StopAllCoroutines();
        foreach (Enemy other in G.Enemies)
        {
            other.enabled = false;
            other.transform.position = Vector3.forward * 1000;
        }

        _hero = run.Shooter.GetComponent<PlayerHealth>();
        _start = run.Shooter.transform.position + Vector3.forward * 26f;
        _start.y = 0;
        GameObject instance = Object.Instantiate(_prefab, _start, Quaternion.identity);
        _bat = instance.GetComponent<SpittingBat>();
        _enemy = instance.GetComponent<Enemy>();
        _enemy.Configure(30);
        _body = instance.transform.Find("Airborne body").GetComponent<SpriteRenderer>();
        _slime = instance.transform.Find("Slime projectile").GetComponent<SpriteRenderer>();
        _phase = 1;
    }

    private static void CheckApproachAndShoot(RunDirector run)
    {
        float offset = _bat.transform.position.x - _start.x;
        _movedLeft |= offset < _previousOffset - 0.005f;
        _movedRight |= offset > _previousOffset + 0.005f;
        _previousOffset = offset;
        if (_body.sprite != _settings.Windup)
        {
            return;
        }

        Vector3 goal = run.Shooter.transform.position + Vector3.up;
        float distance = Vector3.Distance(_bat.AimPosition, goal);
        Require(_movedLeft && _movedRight && _bat.AimPosition.y > 1.5f && Mathf.Approximately(_bat.transform.position.y, 0),
            "Expected a turning zigzag with elevated body and ground root");
        Require(distance <= _settings.AttackRange && distance > _settings.AttackRange - 1,
            "Incorrect windup distance");
        Physics.SyncTransforms();
        Vector3 origin = StaticShooterStage.Instance.ShotOrigin;
        ShotContext context = new ShotContext { Owner = run.Shooter };
        CombatProfile profile = new CombatProfile { All = 0.1f };
        run.Shooter.SpawnProjectile(context, profile, origin, (_bat.AimPosition - origin).normalized, new HashSet<int>());
        _phase = 2;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged += ExitAfterPlay;
        EditorApplication.isPlaying = false;

        void ExitAfterPlay(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= ExitAfterPlay;
                EditorSettings.enterPlayModeOptionsEnabled = _oldEnabled;
                EditorSettings.enterPlayModeOptions = _oldOptions;
                EditorApplication.delayCall += () => EditorApplication.Exit(code);
            }
        }
    }
}
