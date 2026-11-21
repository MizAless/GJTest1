using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ProjectileSpeedValidation
{
    private static readonly MethodInfo BulletUpdate = typeof(Bullet).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
    private static bool _oldOptionsEnabled;
    private static EnterPlayModeOptions _oldOptions;
    private static double _started;
    private static int _phase;
    private static Enemy[] _targets;
    private static Bullet _bullet;
    private static ShotContext _context;
    private static bool _sawSecondBounce;

    public static void Run()
    {
        Enemy prefab = AssetDatabase.LoadAssetAtPath<Enemy>("Assets/_game/Prefabs/Enemy.prefab");
        Require(prefab != null, "Enemy prefab missing");
        Bullet projectile = AssetDatabase.LoadAssetAtPath<Bullet>("Assets/_game/Prefabs/Bullet.prefab");
        Require(Mathf.Approximately(new SerializedObject(projectile).FindProperty("_ricochetSpeed").floatValue, 50),
            "Ricochet speed must be serialized in the prefab");
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _oldOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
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
            Require(EditorApplication.timeSinceStartup - _started < 120, "Projectile validation timed out in phase " + _phase);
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
            if (_phase == 0)
            {
                if (G.Enemies.Count != 2 || G.EnemySpawner.IsSpawning
                    || G.Enemies.Any(enemy => enemy.GetComponentInChildren<BoxCollider>() == null))
                {
                    return;
                }
                run.StopAllCoroutines();
                // The opening now has two enemies; add a third only to this ricochet fixture.
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_game/Prefabs/Enemy.prefab");
                GameObject fixture = Object.Instantiate(prefab, new Vector3(0, 0, 16), Quaternion.identity);
                Enemy thirdTarget = fixture.GetComponent<Enemy>();
                thirdTarget.Configure(30);
                thirdTarget.GetComponent<Rigidbody2D>().simulated = false;
                GameObject hitboxRoot = new GameObject("Fixture 3D hitbox");
                hitboxRoot.transform.SetParent(thirdTarget.transform, false);
                BoxCollider fixtureHitbox = hitboxRoot.AddComponent<BoxCollider>();
                fixtureHitbox.isTrigger = true;
                G.Enemies.Add(thirdTarget);
                _targets = G.Enemies.ToArray();
                for (int index = 0; index < _targets.Length; index++)
                {
                    Enemy target = _targets[index];
                    target.enabled = false;
                    target.transform.position = new Vector3(0, 0, 10 + index * 3);
                    BoxCollider hitbox = target.GetComponentInChildren<BoxCollider>();
                    hitbox.center = new Vector3(0, 1.4f, 0);
                    hitbox.size = new Vector3(1, 1, 0.3f);
                }
                Physics.SyncTransforms();
                Launch(run, new AmmoProperties { Pierce = 2 }, new Vector3(0, 1.4f, 0));
                Require(Mathf.Approximately(_bullet.Speed, 150), "Saved scene must launch at exactly 150 units/s");
                _phase = 1;
            }
            else if (_phase == 1)
            {
                if (_context.Hits < 3)
                {
                    Require(_bullet != null && Mathf.Approximately(_bullet.Speed, 150), "Piercing must preserve launch speed");
                    return;
                }
                Require(_targets.All(enemy => Mathf.Approximately(enemy.Health, 20)),
                    "Fast projectile must hit all three aligned enemies without tunneling");
                for (int index = 0; index < _targets.Length; index++)
                {
                    _targets[index].transform.position = new Vector3(0, 0, 10 + index * 0.6f);
                }
                Physics.SyncTransforms();
                Launch(run, new AmmoProperties { Ricochet = 2 }, new Vector3(0, 1.4f, 9.75f));
                // A single long initial sweep overlaps several targets. Only its first hit belongs to 150 m/s.
                BulletUpdate.Invoke(_bullet, null);
                Require(_context.Hits == 1, "Collinear bounce reused the old 150 m/s sweep");
                Require(Mathf.Approximately(_bullet.Speed, 50), "First bounce must immediately use 50 units/s");
                _phase = 2;
            }
            else if (_phase == 2)
            {
                if (_context.Hits == 2)
                {
                    _sawSecondBounce = true;
                    Require(_bullet != null && Mathf.Approximately(_bullet.Speed, 50), "Second bounce must remain at 50, not multiply speed");
                }
                if (_context.Hits == 3)
                {
                    Require(_sawSecondBounce, "Second bounce was not observed");
                    Require(_targets.All(enemy => Mathf.Approximately(enemy.Health, 10)), "Ricochet damage or visited targets changed");
                    Debug.Log("PROJECTILE_SPEED_VALIDATION_PASSED: saved launch 150, swept piercing, first/second ricochet 50, collinear sweep invalidation, exactly one hit per target");
                    Finish(0);
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void Launch(RunDirector run, AmmoProperties properties, Vector3 origin)
    {
        _context = new ShotContext { Owner = run.Shooter };
        HashSet<Bullet> previous = new HashSet<Bullet>(Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None));
        run.Shooter.SpawnProjectile(_context, new CombatProfile { Properties = properties }, origin, Vector3.forward,
            new HashSet<int>());
        _bullet = Object.FindObjectsByType<Bullet>(FindObjectsSortMode.None).Single(bullet => !previous.Contains(bullet));
    }

    private static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged += ExitAfterPlay;
        EditorApplication.isPlaying = false;
        void ExitAfterPlay(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }
            EditorApplication.playModeStateChanged -= ExitAfterPlay;
            EditorSettings.enterPlayModeOptionsEnabled = _oldOptionsEnabled;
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
