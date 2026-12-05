using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameEconomy;
using GameEconomy.Shards;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class RunEconomyIntegrationValidation
{
    private static readonly Dictionary<ShardId, int> SpawnedShards = new Dictionary<ShardId, int>();
    private static readonly Dictionary<ShardId, int> BoughtShards = new Dictionary<ShardId, int>();
    private static readonly Dictionary<ShardId, int> SpentShards = new Dictionary<ShardId, int>();
    private static readonly HashSet<int> ObservedPickups = new HashSet<int>();
    private static readonly HashSet<Guid> Deaths = new HashSet<Guid>();
    private static readonly HashSet<int> Visits = new HashSet<int>();
    private static bool _oldOptionsEnabled;
    private static EnterPlayModeOptions _oldOptions;
    private static double _started;
    private static double _nextLog;
    private static int _scenario;
    private static int _exitCode;
    private static int _expectedCoins;
    private static int _spentCoins;
    private static int _waveCoins;
    private static int _ordinaryEnemies;
    private static int _leapers;
    private static int _bats;
    private static readonly HashSet<int> LeaperLanes = new HashSet<int>();
    private static readonly HashSet<int> BatLanes = new HashSet<int>();
    private static int _collectionShots;
    private static int _collectionUsed;
    private static float _waitUntil;
    private static Guid _previousId;
    private static RunEconomyContext _oldScope;
    private static int _oldBalance;
    private static ICoinCollectionService _oldCoins;
    private static IShardCollectionService _oldShards;
    private static IEnumerator _coinWaiter;
    private static RunDirector _run;
    private static BandolierUpgradeScreen _screen;
    private static AmmoItem _craftedItem;
    private static string _intrinsic;
    private static string _assetsBefore;
    private static bool _capturedCollection;
    private static bool _defeatChecked;
    private static RunPhase _lastPhase;
    private static string _artifacts;
    private static Exception _eventFailure;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        ValidateSavedReferences();
        _assetsBefore = ConfigurationSnapshot();
        _oldOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _started = EditorApplication.timeSinceStartup;
        _artifacts = ".utmp/Artifacts/economy-run-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void ValidateSavedReferences()
    {
        RunServicesSettings services = Resources.Load<RunServicesSettings>(RunServicesSettings.ResourcePath);
        Require(services != null && services.ShardServicePrefab != null && services.CoinDrops != null
            && services.AmmoDrops != null && services.Shop != null, "Missing saved run service references.");
        Require(services.Shop.DropTable == services.AmmoDrops, "Shop and craft use different drop tables.");
        var prefab = services.ShardServicePrefab.GetComponent<ShardDropService>();
        Require(prefab != null, "Shard prefab root does not contain its service.");
        var serialized = new SerializedObject(prefab);
        var drops = serialized.FindProperty("_settings").objectReferenceValue as ShardDropSettings;
        Require(drops != null && drops.Motion != null && drops.Kinds.All(kind => kind.Prefab != null),
            "Shard settings or appearance references lost.");
        foreach (Transform child in services.ShardServicePrefab.GetComponentsInChildren<Transform>(true))
        {
            Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                "Missing script in saved service prefab.");
        }
    }

    private static string ConfigurationSnapshot()
    {
        return EditorJsonUtility.ToJson(Resources.Load<RunServicesSettings>(RunServicesSettings.ResourcePath))
            + EditorJsonUtility.ToJson(Resources.Load<CoinDropSettings>(CoinDropSettings.ResourcePath))
            + EditorJsonUtility.ToJson(Resources.Load<ShardDropSettings>(ShardDropSettings.ResourcePath))
            + EditorJsonUtility.ToJson(Resources.Load<RunEconomySettings>(RunEconomySettings.ResourcePath))
            + EditorJsonUtility.ToJson(Resources.Load<AmmoDropTable>(AmmoDropTable.ResourcePath))
            + EditorJsonUtility.ToJson(Resources.Load<ShopSettings>(ShopSettings.ResourcePath));
    }

    private static void Tick()
    {
        try
        {
            if (_eventFailure != null)
            {
                throw _eventFailure;
            }
            Require(EditorApplication.timeSinceStartup - _started < 300, "Integration timeout, scenario " + _scenario);
            EditorApplication.QueuePlayerLoopUpdate();
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
            }
            if (!Application.isPlaying || RunDirector.Instance == null || RunUI.Instance == null)
            {
                return;
            }
            RunDirector current = RunDirector.Instance;
            if (current.Shooter == null || current.Coins == null || current.Shards == null)
            {
                return;
            }
            if (EditorApplication.timeSinceStartup > _nextLog)
            {
                _nextLog = EditorApplication.timeSinceStartup + 10;
                Debug.Log("ECONOMY_RUN_PROGRESS scenario=" + _scenario + " phase=" + current.Phase
                    + " wave=" + current.Round + " group=" + current.Pack + " coins=" + current.Economy.Inventory.Coins);
            }
            if (_scenario == 0 && _run == null)
            {
                BindFullRun(current);
            }
            if (_scenario == 0)
            {
                ValidateFullRun();
            }
            else
            {
                ValidateRestartAndDefeat(current);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void BindFullRun(RunDirector run)
    {
        _run = run;
        _screen = RunUI.Instance.UpgradeScreen;
        Require(UnityEngine.Object.FindObjectsOfType<CoinCollectionService>().Length == 1
            && UnityEngine.Object.FindObjectsOfType<ShardDropService>().Length == 1, "Duplicate drop services.");
        Require(ReferenceEquals(_screen.ShopPage.Service, run.Shop)
            && ReferenceEquals(_screen.CraftPage.Service, run.Crafting), "UI created duplicate economy services.");
        _lastPhase = run.Phase;
        run.PhaseChanged += TrackPhase;
        run.Economy.EnemyDied += TrackDeath;
        UnityEngine.Random.InitState(118204);
    }

    private static void TrackPhase(RunPhase phase)
    {
        if (phase == RunPhase.ResolvingShots)
        {
            Require(_lastPhase == RunPhase.Combat, "Resolution did not follow combat.");
        }
        if (phase == RunPhase.CollectingLoot)
        {
            Require(_lastPhase == RunPhase.ResolvingShots && !_run.Shooter.IsFiring
                && !_run.Drum.IsReloading && G.Enemies.Count == 0, "Collection started before combat settled.");
            _collectionShots = _run.Shooter.CompletedShots;
            _collectionUsed = _run.Drum.Used;
        }
        if (phase == RunPhase.Intermission || phase == RunPhase.Victory)
        {
            Require(_lastPhase == RunPhase.CollectingLoot && !_run.Coins.IsCollecting
                && CoinService(_run).PendingCount == 0 && _run.Shards.PendingCount == 0,
                "Rewards/victory opened before loot arrived.");
            Require(_run.Shooter.CompletedShots == _collectionShots && _run.Drum.Used == _collectionUsed,
                "Coin presentation fired a combat shot or consumed a chamber.");
        }
        _lastPhase = phase;
    }

    private static void TrackDeath(EnemyDeathInfo death)
    {
        Require(Deaths.Add(death.DeathId), "Repeated enemy reward event.");
        RunServicesSettings services = Resources.Load<RunServicesSettings>(RunServicesSettings.ResourcePath);
        CoinDropSettings.DropRule rule = services.CoinDrops.GetRule(death.Kind);
        _expectedCoins += rule.Count * rule.Value;
        _waveCoins += rule.Count * rule.Value;
        Require(CoinService(_run).PendingValue == _waveCoins, "Missing/duplicate guaranteed coin drop.");
        Require(death.RunId == _run.Economy.RunId && death.MaximumHealth > 0, "Invalid death snapshot.");
        foreach (ShardPickup pickup in ((ShardDropService)_run.Shards).GetComponentsInChildren<ShardPickup>())
        {
            if (ObservedPickups.Add(pickup.SpawnId))
            {
                Add(SpawnedShards, pickup.Shard, 1);
            }
        }
    }

    private static void ValidateFullRun()
    {
        if (_run.CombatActive)
        {
            Time.timeScale = 8;
            CountEnemySpawns();
            KillAll();
        }
        if (_run.Phase == RunPhase.CollectingLoot)
        {
            Require(!_screen.IsOpen && Time.timeScale > 0 && !_run.Shooter.TryFire(), "Collection exposed combat or shop.");
            RunUI.Instance.ShowReward();
            Require(!_screen.IsOpen, "Shop opened during collection.");
            if (_run.Coins.IsCollecting && !_capturedCollection)
            {
                Capture("coin-collection");
                _capturedCollection = true;
            }
        }
        if (_run.AwaitingReward && Visits.Add(_run.Round))
        {
            AssertBalances();
            Require(_screen.IsOpen && Time.timeScale == 0, "Intermission not paused after collection.");
            Require(_run.Shooter.enabled, "Coin collection did not restore shooter input.");
            _waveCoins = 0;
            CheckIntermission();
        }
        if (_run.Victory)
        {
            AssertBalances();
            Require(Deaths.Count == 183 && Visits.Count == 4 && _run.Round == 5,
                "Full run lost enemies or intermissions.");
            Require(_ordinaryEnemies == 72 && _leapers == 16 && _bats == 17 && _expectedCoins == 363,
                "Expected exactly two thirds of ordinary enemies, all special enemies and correct coin total.");
            Require(LeaperLanes.Count == 3 && BatLanes.Count == 3, "Special enemies did not use all three lanes.");
            Require(SpawnedShards.Values.Sum() > 0 && _capturedCollection, "No possible shard drop or coin collection.");
            Require(!_run.ContinueAfterRewards() && !_screen.IsOpen && Time.timeScale == 0,
                "Final wave offered a nonexistent next stage.");
            Require(ConfigurationSnapshot() == _assetsBefore, "Run modified configuration assets.");
            Capture("victory");
            Debug.Log("ECONOMY_FULL_RUN_PASSED: deaths=" + Deaths.Count + " guaranteedCoins=" + _expectedCoins
                + " shardDrops=" + SpawnedShards.Values.Sum() + " spentCoins=" + _spentCoins);
            _run.PhaseChanged -= TrackPhase;
            PrepareRestart(_run);
            _scenario = 1;
            RunDirector.RestartCurrentScene();
        }
    }

    private static void CountEnemySpawns()
    {
        foreach (Enemy enemy in G.Enemies)
        {
            if (enemy == null || !enemy.IsAlive)
            {
                continue;
            }

            int lane = Mathf.RoundToInt(enemy.transform.position.x / 6.5f);
            if (enemy.TryGetComponent(out BoneLeaper leaper))
            {
                _leapers++;
                LeaperLanes.Add(lane);
            }
            else if (enemy.TryGetComponent(out SpittingBat bat))
            {
                _bats++;
                BatLanes.Add(lane);
            }
            else if (Mathf.Approximately(enemy.MaxHealth, 30))
            {
                _ordinaryEnemies++;
            }
        }
    }

    private static void CheckIntermission()
    {
        float[] expected = { 0.4f, 0.77f, 1.13f, 1.5f };
        Require(!_run.ContinueAfterRewards(), "Skipped required rewards.");
        _run.Choose(0, 4);
        _run.Choose(0, 5);
        Require(_run.RewardsComplete && _run.AwaitingReward && Time.timeScale == 0, "Rewards bypassed explicit continuation.");
        Click("Next wave");
        Require(_screen.CurrentPage == WaveSettings.IntermissionStage.Shop && Time.timeScale == 0,
            "Shop did not open after rewards.");
        ShopVisit visit = _screen.ShopPage.Visit;
        Require(Mathf.Approximately(visit.RarityMultiplier, expected[_run.Round - 1]), "Wrong shop progression.");
        _screen.ShopPage.Open();
        Require(ReferenceEquals(visit, _screen.ShopPage.Visit), "Navigation rerolled stock.");
        if (_run.Round == 1)
        {
            ValidateFirstShopAndCraft(visit);
        }
        if (_run.Round == 3)
        {
            BuyCartridge(visit);
        }
        AssertBalances();
        if (_screen.CurrentPage == WaveSettings.IntermissionStage.Shop)
        {
            Click("Next wave");
        }
        Require(_screen.CurrentPage == WaveSettings.IntermissionStage.Craft && Time.timeScale == 0,
            "Craft did not open after shop.");
        if (_run.Round == 1)
        {
            Require(ReferenceEquals(_craftedItem, _run.Drum.Cartridges[1]), "Stage transition lost the crafted swap.");
            Require(JsonUtility.ToJson(_craftedItem.Archetype) == _intrinsic, "Intrinsic changed during intermission.");
            Capture("intermission");
        }
        Click("Next wave");
    }

    private static void ValidateFirstShopAndCraft(ShopVisit visit)
    {
        int money = _run.Economy.Inventory.Coins;
        AmmoItem old = _run.Drum.Cartridges[2];
        Click("Shop product 0");
        Click("Upgrade slot 3");
        Require(_screen.AwaitingConfirmation && _run.Economy.Inventory.Coins == money, "Unconfirmed purchase charged money.");
        Click("Cancel replacement");
        Require(_run.Economy.Inventory.Coins == money && ReferenceEquals(old, _run.Drum.Cartridges[2]),
            "Purchase cancellation mutated state.");
        int shardIndex = Enumerable.Range(0, visit.Offers.Count).First(index => visit.Offers[index].Kind == ShopProductKind.Shard
            && visit.Offers[index].Shard.Equals(new ShardId(ShardKind.Chaos, ShardGrade.T3)));
        ShopOffer offer = visit.Offers[shardIndex];
        Click("Shop product " + shardIndex);
        Require(offer.Purchased, "Earned coins could not buy a starter crafting shard.");
        _spentCoins += offer.Price;
        Add(BoughtShards, offer.Shard, offer.Quantity);
        Click("Next wave");
        _craftedItem = _run.Drum.Cartridges[0];
        _intrinsic = JsonUtility.ToJson(_craftedItem.Archetype);
        Click("Craft shard Chaos T3");
        Click("Upgrade slot 1");
        int used = _run.Drum.Used;
        string before = JsonUtility.ToJson(_craftedItem.Properties);
        int cost = _run.Economy.Settings.GetGradeRule(ShardGrade.T3).Cost;
        Click("Apply shard");
        Add(SpentShards, offer.Shard, cost);
        Require(JsonUtility.ToJson(_craftedItem.Properties) != before && _run.Drum.Used == used,
            "Craft failed or refilled drum.");
        Require(JsonUtility.ToJson(_craftedItem.Archetype) == _intrinsic, "Craft changed intrinsic.");
        AssertProfileContains(_run.Drum.Profiles[0].Properties, _craftedItem.Properties);
        TooltipContent tooltip = AmmoTooltipContent.Create(_craftedItem);
        Require(tooltip.Intrinsic == _craftedItem.Archetype.IntrinsicDescription && tooltip.Properties.Length == 2,
            "Crafted tooltip lost affix or intrinsic block.");
        int shardBalance = _run.Economy.Inventory.GetShardCount(offer.Shard);
        Click("Apply shard");
        Require(_run.Economy.Inventory.GetShardCount(offer.Shard) == shardBalance, "Affix cap failure spent resource.");
        int moduleSlot = Array.FindIndex(_run.Drum.Sockets, item => item != null);
        GameObject.Find("Upgrade slot " + (moduleSlot + 1)).GetComponent<UpgradeSlotHover>()
            .OnPointerEnter(new PointerEventData(EventSystem.current));
        Require(_screen.Tooltips.HasModule, "Stacked tooltips lost module.");
        _screen.Tooltips.HideAll();
        Click("Clear upgrade selection");
        AmmoItem socket = _run.Drum.Sockets[0];
        Click("Upgrade slot 1");
        Click("Upgrade slot 2");
        Require(ReferenceEquals(_run.Drum.Cartridges[1], _craftedItem) && ReferenceEquals(socket, _run.Drum.Sockets[0]),
            "Crafted cartridge swap moved a module.");
    }

    private static void AssertProfileContains(AmmoProperties profile, AmmoProperties item)
    {
        foreach (System.Reflection.FieldInfo field in typeof(AmmoProperties).GetFields())
        {
            object value = field.GetValue(item);
            if (value is bool enabled)
            {
                Require(!enabled || (bool)field.GetValue(profile), "Profile lost crafted flag.");
            }
            else
            {
                Require(Convert.ToSingle(field.GetValue(profile)) >= Convert.ToSingle(value),
                    "Profile lost crafted property: " + field.Name);
            }
        }
    }

    private static void BuyCartridge(ShopVisit visit)
    {
        int index = Enumerable.Range(0, visit.Offers.Count).Where(candidate => visit.Offers[candidate].Kind == ShopProductKind.Cartridge)
            .OrderBy(candidate => visit.Offers[candidate].Price).First();
        ShopOffer offer = visit.Offers[index];
        int money = _run.Economy.Inventory.Coins;
        AmmoItem old = _run.Drum.Cartridges[3];
        Click("Shop product " + index);
        Click("Upgrade slot 4");
        Require(_run.Economy.Inventory.Coins == money && ReferenceEquals(old, _run.Drum.Cartridges[3]), "Pending purchase changed state.");
        Click("Confirm replacement");
        Require(offer.Purchased && !ReferenceEquals(old, _run.Drum.Cartridges[3])
            && _run.Economy.Inventory.Coins == money - offer.Price, "Cartridge purchase incorrect.");
        _spentCoins += offer.Price;
        _screen.ShopPage.Confirm();
        Require(_run.Economy.Inventory.Coins == money - offer.Price, "Repeated confirmation charged twice.");
    }

    private static void AssertBalances()
    {
        Require(_run.Economy.Inventory.Coins == _expectedCoins - _spentCoins, "Coin income/purchases do not balance.");
        foreach (ShardKind kind in Enum.GetValues(typeof(ShardKind)))
        {
            foreach (ShardGrade grade in Enum.GetValues(typeof(ShardGrade)))
            {
                var id = new ShardId(kind, grade);
                int expected = Read(SpawnedShards, id) + Read(BoughtShards, id) - Read(SpentShards, id);
                Require(_run.Economy.Inventory.GetShardCount(id) == expected, "Shard drop/craft/purchase ledger mismatch: " + id);
            }
        }
    }

    private static void PrepareRestart(RunDirector run)
    {
        _previousId = run.Economy.RunId;
        _oldScope = run.Economy;
        _oldBalance = _oldScope.Inventory.Coins;
        _oldCoins = run.Coins;
        _oldShards = run.Shards;
    }

    private static bool IsFresh(RunDirector run)
    {
        if (run.Economy.RunId == _previousId || !run.CombatActive || run.Round != 1)
        {
            return false;
        }
        Require(!_oldScope.IsActive && !_oldCoins.IsCollecting && _oldShards.PendingCount == 0,
            "Restart left the old collection alive.");
        Require(run.Economy.Inventory.Coins == 0 && run.Economy.Inventory.GetShardSnapshot().Count == 0,
            "Restart inherited previous wallet.");
        Require(UnityEngine.Object.FindObjectsOfType<CoinCollectionService>().Length == 1
            && UnityEngine.Object.FindObjectsOfType<ShardDropService>().Length == 1, "Restart duplicated services.");
        return true;
    }

    private static void ValidateRestartAndDefeat(RunDirector run)
    {
        if (_scenario == 1 && IsFresh(run) && G.Enemies.Count > 0)
        {
            G.Enemies.First().TakeDamage(9999, Color.white, Vector3.zero);
            Require(CoinService(run).PendingCount > 0, "Defeat fixture has no pending loot.");
            Require(run.PlayerHealth.TryTakeDamage(9999), "Could not trigger real defeat.");
            Require(run.Defeated && !run.Victory && !run.Coins.IsCollecting && CoinService(run).PendingCount == 0
                && run.Shards.PendingCount == 0 && !run.Economy.IsActive && Time.timeScale == 0,
                "Defeat started victory collection or retained pending loot.");
            PrepareRestart(run);
            _scenario = 2;
            RunDirector.RestartCurrentScene();
        }
        else if (_scenario == 2 && IsFresh(run))
        {
            _scenario = 3;
        }
        else if (_scenario == 3 || _scenario == 5)
        {
            if (run.CombatActive)
            {
                Time.timeScale = 8;
                KillAll();
            }
            if (run.Phase == RunPhase.CollectingLoot && run.Coins.IsCollecting)
            {
                var stage = StaticShooterStage.Instance;
                _coinWaiter = run.Coins.CollectAll(new CoinCollectionRequest(run.Economy, stage.Weapon.Muzzle, stage.CollectionTarget));
                Require(_coinWaiter.MoveNext(), "Concurrent collection waiter did not wait.");
                PrepareRestart(run);
                if (_scenario == 3)
                {
                    _scenario = 4;
                    _waitUntil = 0;
                    RunDirector.RestartCurrentScene();
                }
                else
                {
                    run.Lose();
                    _scenario = 6;
                    _waitUntil = Time.unscaledTime + 0.3f;
                }
            }
        }
        else if (_scenario == 4 && IsFresh(run))
        {
            Require(!_coinWaiter.MoveNext(), "Restart left a collection coroutine waiting.");
            if (_waitUntil == 0)
            {
                _waitUntil = Time.unscaledTime + 1;
            }
            if (Time.unscaledTime >= _waitUntil)
            {
                Require(_oldScope.Inventory.Coins == _oldBalance, "Old pickups credited after restart.");
                _scenario = 5;
            }
        }
        else if (_scenario == 6 && Time.unscaledTime >= _waitUntil)
        {
            Require(run.Defeated && !run.Victory && !run.Coins.IsCollecting && CoinService(run).PendingCount == 0
                && run.Shards.PendingCount == 0 && !_coinWaiter.MoveNext(), "Defeat failed to cancel collection.");
            Require(run.Economy.Inventory.Coins == _oldBalance, "Defeat awarded pending coins.");
            Require(ConfigurationSnapshot() == _assetsBefore, "Lifecycle tests modified shared assets.");
            Require(!_defeatChecked, "Lifecycle test finished twice.");
            _defeatChecked = true;
            Debug.Log("RUN_ECONOMY_INTEGRATION_VALIDATION_PASSED: saved scene, five-wave ledger, progression, purchases/craft, implicit/tooltip/swap preservation, final collection, victory, combat/collection defeat and three R-path restarts");
            Finish(0);
        }
    }

    private static CoinCollectionService CoinService(RunDirector run) => (CoinCollectionService)run.Coins;
    private static int Read(Dictionary<ShardId, int> values, ShardId id) => values.TryGetValue(id, out int value) ? value : 0;

    private static void Add(Dictionary<ShardId, int> values, ShardId id, int count)
    {
        values[id] = Read(values, id) + count;
    }

    private static void KillAll()
    {
        foreach (Enemy enemy in G.Enemies.ToArray())
        {
            enemy.TakeDamage(9999, Color.white, Vector3.zero);
            enemy.TakeDamage(9999, Color.white, Vector3.zero);
        }
    }

    private static void Click(string name)
    {
        GameObject target = GameObject.Find(name);
        Require(target != null, "Missing UI button: " + name);
        target.GetComponent<Button>().onClick.Invoke();
    }

    private static void Capture(string name)
    {
        Canvas canvas = GameObject.Find("Run interface").GetComponent<Canvas>();
        Camera camera = Camera.main;
        int order = canvas.sortingOrder;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        canvas.sortingOrder = 32760;
        var texture = new RenderTexture(1280, 720, 24);
        camera.targetTexture = texture;
        Canvas.ForceUpdateCanvases();
        if (RunUI.Instance.UpgradeScreen.IsOpen)
        {
            RunUI.Instance.UpgradeScreen.Presentation.RenderNow(1280, 720);
            RunUI.Instance.UpgradeScreen.RefreshLayout();
        }
        camera.Render();
        RenderTexture.active = texture;
        var capture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        capture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        capture.Apply();
        Directory.CreateDirectory(_artifacts);
        File.WriteAllBytes(_artifacts + "/" + name + ".png", capture.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        texture.Release();
        UnityEngine.Object.Destroy(texture);
        UnityEngine.Object.Destroy(capture);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            var exception = new InvalidOperationException(message);
            if (_eventFailure == null)
            {
                _eventFailure = exception;
            }
            throw exception;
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
        EditorSettings.enterPlayModeOptionsEnabled = _oldOptionsEnabled;
        EditorSettings.enterPlayModeOptions = _oldOptions;
        EditorApplication.delayCall += () => EditorApplication.Exit(_exitCode);
    }
}
