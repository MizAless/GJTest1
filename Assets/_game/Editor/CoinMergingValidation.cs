using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GameEconomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CoinMergingValidation
{
    private static CoinCollectionService _service;
    private static CoinDropSettings _settings;
    private static RunEconomyContext _run;
    private static IEnumerator _collection;
    private static IEnumerator _joined;
    private static CoinVisual _first;
    private static Vector3 _origin;
    private static float _strikeTime;
    private static int _strikes;
    private static int _struckValue;
    private static bool _tossSeen;
    private static bool _flightSeen;
    private static bool _mergeSeen;
    private static Exception _eventFailure;
    private static int _phase;
    private static int _id;
    private static float _time;
    private static float _realTime;
    private static Vector3[] _pausedPositions;
    private static int _used;
    private static int _shots;
    private static double _started;
    private static bool _optionsEnabled;
    private static EnterPlayModeOptions _options;
    private static int _exitCode;
    private static string _artifacts;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _optionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _options = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _started = EditorApplication.timeSinceStartup;
        _artifacts = ".utmp/Artifacts/coin-merging-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            if (_eventFailure != null)
            {
                throw _eventFailure;
            }
            Require(EditorApplication.timeSinceStartup - _started < 150, "Coin merge timeout at phase " + _phase);
            EditorApplication.QueuePlayerLoopUpdate();
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
            }
            if (!Application.isPlaying || RunUI.Instance == null || RunDirector.Instance.Shooter == null || Time.time < 0.2f)
            {
                return;
            }
            if (_phase == 0)
            {
                RunDirector.Instance.StopAllCoroutines();
                foreach (Enemy enemy in G.Enemies)
                {
                    enemy.enabled = false;
                }
                _settings = Object.Instantiate(Resources.Load<CoinDropSettings>(CoinDropSettings.ResourcePath));
                _run = new RunEconomyContext(Resources.Load<RunEconomySettings>(RunEconomySettings.ResourcePath));
                _service = new GameObject("Merge validation", typeof(CoinCollectionService)).GetComponent<CoinCollectionService>();
                _service.Initialize(_run, _settings);
                ValidatePlanner();
                Spawn(1, 1, 1, 1, 1);
                _time = Time.time;
                _phase = 1;
            }
            else if (_phase == 1 && Time.time - _time > 0.15f)
            {
                Require(!_service.IsMerging && _service.PendingCount == 5 && _service.PendingValue == 5,
                    "Merging started at/below threshold.");
                Spawn(1);
                _phase = 2;
            }
            else if (_phase == 2 && _service.IsMerging)
            {
                Require(_service.PendingValue == 6 && _run.Inventory.Coins == 0, "Merge changed monetary value.");
                _time = Time.time;
                _phase = 3;
            }
            else if (_phase == 3 && Time.time - _time > 0.1f)
            {
                Capture("merging");
                Time.timeScale = 0;
                _pausedPositions = LiveCoins().Select(coin => coin.transform.position).ToArray();
                _realTime = Time.unscaledTime;
                _phase = 4;
            }
            else if (_phase == 4 && Time.unscaledTime - _realTime > 0.15f)
            {
                Vector3[] positions = LiveCoins().Select(coin => coin.transform.position).ToArray();
                Require(positions.Length == _pausedPositions.Length
                    && positions.Zip(_pausedPositions, (first, second) => Vector3.Distance(first, second)).All(distance => distance < 0.0001f),
                    "Pause moved merging coins.");
                Time.timeScale = 1;
                _phase = 5;
            }
            else if (_phase == 5 && !_service.IsMerging)
            {
                Require(_service.PendingCount == 2 && _service.PendingValue == 6
                    && LiveCoins().Select(coin => coin.Value).OrderBy(value => value).SequenceEqual(new[] { 1, 5 }),
                    "Six ones did not merge into 5+1.");
                _service.Cancel();
                _phase = 6;
            }
            else if (_phase == 6)
            {
                Spawn(20, 20, 10, 50, 50, 50);
                Require(_service.PendingValue == 200, "High denomination drops changed value.");
                _used = RunDirector.Instance.Drum.Used;
                _shots = RunDirector.Instance.Shooter.CompletedShots;
                _service.CoinStruck += OnStruck;
                _collection = _service.CollectAll(Request());
                _joined = _service.CollectAll(Request());
                Require(_collection.MoveNext() && _joined.MoveNext(), "Collection did not wait/join pending merge.");
                _phase = 7;
            }
            else if (_phase == 7)
            {
                _mergeSeen |= _service.IsMerging;
                if (_first != null)
                {
                    float elapsed = Time.time - _strikeTime;
                    if (elapsed < _settings.TossTime - 0.02f)
                    {
                        Vector3 delta = _first.transform.position - _origin;
                        Require(Mathf.Abs(delta.x) < 0.0001f && Mathf.Abs(delta.z) < 0.0001f,
                            "Coin moved toward hero during vertical-only toss.");
                        Require(_first.SpinMultiplier >= 6, "Collection spin was not increased.");
                        if (delta.y > 0.2f && !_tossSeen)
                        {
                            _tossSeen = true;
                            Capture("vertical-toss");
                        }
                    }
                    else if (elapsed > _settings.TossTime + 0.08f && !_flightSeen)
                    {
                        Vector3 delta = _first.transform.position - _origin;
                        Require(new Vector2(delta.x, delta.z).magnitude > 0.01f, "Coin never flew toward hero after toss.");
                        _flightSeen = true;
                        Capture("flight-to-hero");
                    }
                }
                bool running = _collection.MoveNext();
                bool joined = _joined.MoveNext();
                if (!running)
                {
                    Require(!joined && _mergeSeen && _tossSeen && _flightSeen && _strikes == 4 && _struckValue == 200,
                        "20+20+10 merge, toss, or joined collection failed.");
                    Require(_run.Inventory.Coins == 200 && _service.PendingValue == 0 && _service.PendingCount == 0,
                        "Merged collection paid wrong total.");
                    Require(RunDirector.Instance.Drum.Used == _used && RunDirector.Instance.Shooter.CompletedShots == _shots,
                        "Coin presentation consumed combat ammo.");
                    Spawn(50, 50, 50, 50, 50, 50);
                    _time = Time.time;
                    _phase = 8;
                }
            }
            else if (_phase == 8 && Time.time - _time > 0.2f)
            {
                Require(!_service.IsMerging && _service.PendingCount == 6 && _service.PendingValue == 300,
                    "Maximum denominations were incorrectly merged or lost.");
                _service.Cancel();
                _service.CoinStruck -= OnStruck;
                _phase = 9;
            }
            else if (_phase == 9)
            {
                Spawn(111);
                Require(_service.PendingValue == 111 && _service.PendingCount == 4
                    && LiveCoins().All(coin => coin.Value <= 50 && CoinDenominations.Descending.Contains(coin.Value)),
                    "Drop values above 50 were not split into allowed denominations.");
                _collection = _service.CollectAll(Request());
                _collection.MoveNext();
                _phase = 10;
            }
            else if (_phase == 10 && !_collection.MoveNext())
            {
                Require(_run.Inventory.Coins == 311, "Split denomination collection lost value.");
                Spawn(1, 1, 1, 1, 1, 1);
                _collection = _service.CollectAll(Request());
                _joined = _service.CollectAll(Request());
                _collection.MoveNext();
                _joined.MoveNext();
                _phase = 11;
            }
            else if (_phase == 11 && _service.IsMerging)
            {
                _service.Cancel();
                Require(!_collection.MoveNext() && !_joined.MoveNext() && !_service.IsMerging
                    && _service.PendingCount == 0 && _run.Inventory.Coins == 311, "Cancellation minted or stranded a merge.");
                _phase = 12;
            }
            else if (_phase == 12)
            {
                Spawn(1, 1, 1, 1, 1, 1);
                _collection = _service.CollectAll(Request());
                _collection.MoveNext();
                _phase = 13;
            }
            else if (_phase == 13 && _service.IsMerging)
            {
                _run.Dispose();
                Require(!_collection.MoveNext() && !_service.IsMerging && _service.PendingCount == 0
                    && _run.Inventory.Coins == 311, "Run end did not cancel merge.");
                _run = new RunEconomyContext(Resources.Load<RunEconomySettings>(RunEconomySettings.ResourcePath));
                _service.Initialize(_run, _settings);
                _settings.GetRule(EnemyKind.Weak).Count = 500;
                Spawn(5);
                _settings.GetRule(EnemyKind.Weak).Count = 1;
                _collection = _service.CollectAll(Request());
                _collection.MoveNext();
                _time = Time.time;
                _phase = 14;
            }
            else if (_phase == 14 && !_collection.MoveNext())
            {
                Require(_run.Inventory.Coins == 2500 && _service.PendingCount == 0 && Time.time - _time < 8,
                    "Parallel stress merge lost value or blocked collection.");
                _run.Dispose();
                Debug.Log("COIN_MERGING_VALIDATION_PASSED: exact/non-greedy denominations, threshold, pause, parallel merge, vertical toss, spin, collection/join, max 50, cancel/end, 500-coin conservation.");
                Finish(0);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void OnStruck(CoinVisual coin)
    {
        _strikes++;
        _struckValue += coin.Value;
        if (_first == null && _strikes == 1)
        {
            _first = coin;
            _origin = coin.transform.position;
            _strikeTime = Time.time - Time.deltaTime;
        }
    }

    private static void ValidatePlanner()
    {
        Require(CoinDenominations.Split(111).SequenceEqual(new[] { 50, 50, 10, 1 }), "Denomination split failed.");
        var root = new GameObject("Planner fixture");
        try
        {
            var coins = new List<CoinVisual>();
            foreach (int value in new[] { 20, 20, 5, 5, 2, 1 })
            {
                CoinVisual coin = new GameObject("Planner coin", typeof(CoinVisual)).GetComponent<CoinVisual>();
                coin.transform.SetParent(root.transform);
                coin.Initialize(value, Vector3.zero, _settings, 0);
                coins.Add(coin);
            }
            Require(CoinMergePlanner.TrySelect(coins, out List<CoinVisual> selected, out int result)
                && result == 50 && selected.Sum(coin => coin.Value) == 50 && selected.Count == selected.Distinct().Count(),
                "Planner missed 20+20+5+5 or reused an input.");
        }
        finally
        {
            Object.Destroy(root);
        }
    }

    private static CoinVisual[] LiveCoins() => _service.GetComponentsInChildren<CoinVisual>();

    private static void Spawn(params int[] values)
    {
        foreach (int value in values)
        {
            _settings.GetRule(EnemyKind.Weak).Value = value;
            int id = ++_id;
            var info = new EnemyDeathInfo(_run.RunId, id, EnemyKind.Weak, 30,
                new Vector3((id % 4 - 1.5f) * 0.6f, 0, 4 + id % 3), Vector3.up, 1, id, default);
            MethodInfo publish = typeof(RunEconomyContext).GetMethod("PublishDeath", BindingFlags.NonPublic | BindingFlags.Instance);
            publish.Invoke(_run, new object[] { info });
            publish.Invoke(_run, new object[] { info });
        }
    }

    private static CoinCollectionRequest Request()
    {
        var stage = StaticShooterStage.Instance;
        return new CoinCollectionRequest(_run, stage.Weapon.Muzzle, stage.CollectionTarget);
    }

    private static void Capture(string name)
    {
        Camera camera = Camera.main;
        var target = new RenderTexture(1280, 720, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var capture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        capture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        capture.Apply();
        Directory.CreateDirectory(_artifacts);
        File.WriteAllBytes(_artifacts + "/" + name + ".png", capture.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        Object.Destroy(target);
        Object.Destroy(capture);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            _eventFailure = new InvalidOperationException(message);
            throw _eventFailure;
        }
    }

    private static void Finish(int code)
    {
        _exitCode = code;
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged += ExitAfterPlay;
        EditorApplication.isPlaying = false;
    }

    private static void ExitAfterPlay(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode)
        {
            return;
        }
        EditorApplication.playModeStateChanged -= ExitAfterPlay;
        EditorSettings.enterPlayModeOptionsEnabled = _optionsEnabled;
        EditorSettings.enterPlayModeOptions = _options;
        EditorApplication.delayCall += () => EditorApplication.Exit(_exitCode);
    }
}
