using System;
using System.Collections;
using System.Collections.Generic;
using GameEconomy;
using GameEconomy.Shards;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum RunPhase
{
    Starting, Combat, ResolvingShots, CollectingLoot, Intermission, Victory, Defeat, Restarting, Overworld, Campfire
}

public class RunDirector : MonoBehaviour
{
    private const float ClearedGroupDelay = 0.2f;
    private EnemySpawner _spawner;
    private RunUI _ui;
    private GameObject _serviceRoot;
    private RunServicesSettings _services;
    private Transform _collectionTarget;
    private Transform _collectionMuzzle;
    private bool _skipWaveRequested;
    private int _skippedCoinValue;
    private WaveSettings.IntermissionStage[] _intermissionStages = Array.Empty<WaveSettings.IntermissionStage>();
    private int _intermissionIndex;
    private OverworldRoute.Node _routeNode;
    private float _routeProgress;
    private bool _campfireSacrificed;

    public bool UsesOverworld => StaticShooterStage.Instance != null;

    public static RunDirector Instance { get; private set; }
    public RunEconomyContext Economy { get; private set; }
    public RunPhase Phase { get; private set; } = RunPhase.Starting;
    public bool CombatActive => Phase == RunPhase.Combat && !_skipWaveRequested;
    public bool AwaitingReward => Phase == RunPhase.Intermission;
    public bool Victory => Phase == RunPhase.Victory;
    public bool Defeated => Phase == RunPhase.Defeat;
    public int Round { get; private set; }
    public int Pack { get; private set; }
    public int PackCount { get; private set; }
    public bool ChoosingModule { get; private set; }
    public bool RewardsComplete { get; private set; }
    public WaveSettings.IntermissionStage CurrentStage { get; private set; }
    public bool HasNextStage => _intermissionIndex + 1 < _intermissionStages.Length;
    public PlayerHealth PlayerHealth { get; private set; }
    public AmmoItem[] Offers { get; private set; }
    public Shooter Shooter { get; private set; }
    public BulletContainer Drum => Shooter.Container;
    public ICoinCollectionService Coins { get; private set; }
    public IShardCollectionService Shards { get; private set; }
    public ICraftingService Crafting { get; private set; }
    public IShopService Shop { get; private set; }
    public event Action<RunPhase> PhaseChanged;

    public void Initialize(EnemySpawner spawner)
    {
        if (Economy != null)
        {
            StopAllCoroutines();
            Economy.Dispose();
            SetPhase(RunPhase.Starting);
        }
        if (_serviceRoot != null)
        {
            _serviceRoot.SetActive(false);
            Destroy(_serviceRoot);
        }
        Coins = null;
        Shards = null;
        Crafting = null;
        Shop = null;
        RunEconomySettings settings = Resources.Load<RunEconomySettings>(RunEconomySettings.ResourcePath);
        Economy = new RunEconomyContext(settings);
        Instance = this;
        _spawner = spawner;
    }

    private IEnumerator Start()
    {
        InitializeGameplay();
        InitializeServices();
        _ui = gameObject.AddComponent<RunUI>();
        _ui.Initialize(this);
        RunEconomyContext scope = Economy;

        if (UsesOverworld)
        {
            yield return PlayOverworld(scope);
        }
        else
        {
            yield return PlayLegacyRun(scope);
        }

        if (!IsCurrentRun(scope))
        {
            yield break;
        }

        SetPhase(RunPhase.Victory);
        GameAudio.SilenceCombat();
        GameAudio.Play(SoundCue.GameWin);
        Time.timeScale = 0;
        _ui.ShowVictory();
    }

    private IEnumerator PlayOverworld(RunEconomyContext scope)
    {
        var route = new OverworldRoute(Guid.NewGuid().GetHashCode());
        _ui.InitializeOverworld(route);
        IReadOnlyCollection<OverworldRoute.Node> available = new[] { route.First };
        while (available.Count > 0 && IsCurrentRun(scope))
        {
            Time.timeScale = 0;
            SetPhase(RunPhase.Overworld);
            yield return _ui.SelectRouteNode(available);
            if (!IsCurrentRun(scope))
            {
                yield break;
            }

            _routeNode = _ui.SelectedRouteNode;
            _routeProgress = Mathf.InverseLerp(0, route.LastColumn, _routeNode.Column);
            switch (_routeNode.Activity)
            {
                case RouteActivity.Rewards:
                    yield return PlayRouteStage(WaveSettings.IntermissionStage.Rewards);
                    break;
                case RouteActivity.Shop:
                    yield return PlayRouteStage(WaveSettings.IntermissionStage.Shop);
                    break;
                case RouteActivity.Campfire:
                    _campfireSacrificed = false;
                    SetPhase(RunPhase.Campfire);
                    yield return _ui.VisitCampfire();
                    break;
                case RouteActivity.Craft:
                    yield return PlayRouteStage(WaveSettings.IntermissionStage.Craft);
                    break;
                default:
                    yield return ResolveEncounter(scope, _routeNode.Wave);
                    if (IsCurrentRun(scope) && _routeNode.Activity != RouteActivity.Boss)
                    {
                        GameAudio.Play(SoundCue.WaveWin);
                    }
                    break;
            }
            if (IsCurrentRun(scope))
            {
                _ui.CompleteRouteNode(_routeNode);
            }
            available = _routeNode.Next;
        }
    }

    internal int CampfireHealingCapacity(int slot)
    {
        const int HealthPerRarity = 20;
        AmmoItem item = Drum.Cartridges[slot];
        return HealthPerRarity * ((int)item.Rarity + 1);
    }

    internal bool TrySacrificeCartridge(int slot)
    {
        if (Phase != RunPhase.Campfire || _campfireSacrificed || !Economy.IsActive
            || slot < 0 || slot >= Drum.MaxBullets)
        {
            return false;
        }

        if (PlayerHealth.Restore(CampfireHealingCapacity(slot)) <= 0)
        {
            return false;
        }

        _campfireSacrificed = true;
        Drum.Install(slot, AmmoItem.Ordinary(), module: false);
        return true;
    }

    private IEnumerator PlayRouteStage(WaveSettings.IntermissionStage stage)
    {
        _intermissionStages = new[] { stage };
        _intermissionIndex = 0;
        PrepareIntermissionStage();
        SetPhase(RunPhase.Intermission);
        _ui.ShowReward();
        yield return new WaitUntil(() => !AwaitingReward);
    }

    private IEnumerator ResolveEncounter(RunEconomyContext scope, int wave)
    {
        yield return PlayWave(wave);
        if (!IsCurrentRun(scope))
        {
            yield break;
        }
        if (_skipWaveRequested)
        {
            FinishSkippedWave();
        }
        else
        {
            yield return CollectWaveLoot();
        }
    }

    private IEnumerator PlayLegacyRun(RunEconomyContext scope)
    {
        for (int wave = 1; wave <= GameScript.WaveCount; wave++)
        {
            yield return ResolveEncounter(scope, wave);
            if (!IsCurrentRun(scope))
            {
                yield break;
            }
            if (wave < GameScript.WaveCount)
            {
                GameAudio.Play(SoundCue.WaveWin);
            }

            _intermissionStages = GameScript.Settings.GetWave(wave).StagesAfterWave;
            if (_intermissionStages.Length > 0)
            {
                _intermissionIndex = 0;
                PrepareIntermissionStage();
                Time.timeScale = 0;
                SetPhase(RunPhase.Intermission);
                _ui.ShowReward();
                yield return new WaitUntil(() => !AwaitingReward || !IsCurrentRun(scope));
                if (!IsCurrentRun(scope))
                {
                    yield break;
                }
            }
        }
    }

    private void InitializeGameplay()
    {
        Shooter = FindAnyObjectByType<Shooter>();
        PlayerHealth = Shooter.GetComponent<PlayerHealth>();
        if (PlayerHealth == null)
        {
            PlayerHealth = Shooter.gameObject.AddComponent<PlayerHealth>();
        }
        Drum.Init();
        BulletContainerView oldView = FindAnyObjectByType<BulletContainerView>();
        if (oldView != null)
        {
            oldView.gameObject.SetActive(false);
        }
    }

    private void InitializeServices()
    {
        _services = Resources.Load<RunServicesSettings>(RunServicesSettings.ResourcePath);
        if (_services == null || _services.ShardServicePrefab == null || _services.CoinDrops == null
            || _services.AmmoDrops == null || _services.Shop == null)
        {
            throw new InvalidOperationException("Missing references in Resources/Economy/RunServices.");
        }
        _serviceRoot = new GameObject("Run economy services");
        _serviceRoot.transform.SetParent(transform, false);
        StaticShooterStage stage = StaticShooterStage.Instance;
        if (stage != null)
        {
            _collectionTarget = stage.CollectionTarget;
            _collectionMuzzle = stage.Weapon.Muzzle;
        }
        else
        {
            // Keep older 2D preview scenes bootable; the main scene uses the hero's chest and muzzle.
            _collectionTarget = new GameObject("Loot collection target (2D preview)").transform;
            _collectionTarget.SetParent(_serviceRoot.transform, false);
            _collectionTarget.position = Shooter.transform.position + Vector3.up * 0.8f;
            _collectionMuzzle = Shooter.transform;
        }
        GameObject shardRoot = Instantiate(_services.ShardServicePrefab, _serviceRoot.transform);
        ShardDropService shards = shardRoot.GetComponent<ShardDropService>();
        if (shards == null)
        {
            throw new InvalidOperationException("Shard service prefab has no ShardDropService component.");
        }
        shards.Initialize(Economy, _collectionTarget, groundSurface: stage != null ? stage.GroundSurface : null);
        Shards = shards;
        CoinCollectionService coins = _serviceRoot.AddComponent<CoinCollectionService>();
        coins.Initialize(Economy, _services.CoinDrops);
        Coins = coins;
        Crafting = new ShardCraftingService(Economy, _services.AmmoDrops, Drum);
        Shop = new ShopService(Economy, _services.Shop, Drum);
    }

    private bool IsCurrentRun(RunEconomyContext scope)
    {
        return ReferenceEquals(Economy, scope) && scope.IsActive && !Defeated;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (CombatActive && Input.GetKeyDown(KeyCode.Q))
        {
            _skipWaveRequested = true;
        }
    }
#endif

    private IEnumerator PlayWave(int wave)
    {
        _skipWaveRequested = false;
        _skippedCoinValue = 0;
        Round = wave;
        RewardsComplete = false;
        RouteActivity activity = _routeNode?.Activity ?? RouteActivity.Battle;
        _spawner.BeginEncounter(_routeProgress, activity == RouteActivity.FastBattle);
        int[][] groups = EncounterGroups(wave, activity, _routeNode?.OptionalBattle == true);
        PackCount = groups.Length;
        Time.timeScale = 1;
        Drum.Rebuild();
        SetPhase(RunPhase.Combat);
        for (int group = 0; group < groups.Length; group++)
        {
            Pack = group + 1;
            _ui.Note($"Р’РѕР»РЅР° {Round} В· РіСЂСѓРїРїР° {Pack} / {PackCount}");
            float nextGroupTime = Time.time + GameScript.GroupCooldown(wave, group);
            var members = new List<EnemyLife>();
            yield return _spawner.SpawnPack(groups[group], members, reduceOrdinary: GameScript.Settings.ReduceOrdinaryEnemies,
                skipRequested: () => _skipWaveRequested, onSkippedMember: health => CountSkippedEnemy(health));
            if (!_skipWaveRequested && group < groups.Length - 1)
            {
                yield return WaitForNextGroup(members, nextGroupTime);
            }
        }
        if (!_skipWaveRequested)
        {
            yield return new WaitUntil(() => _skipWaveRequested
                || (G.Enemies.Count == 0 && !_spawner.HasPendingFastEnemies));
        }
        if (_skipWaveRequested)
        {
            _spawner.SkipPendingFastEnemies(health => CountSkippedEnemy(health));
            yield break;
        }
        SetPhase(RunPhase.ResolvingShots);
        // Finish burst launches and secondary projectiles before collecting loot.
        yield return new WaitUntil(() => !Shooter.IsFiring && !Drum.IsReloading);
        yield return new WaitForSeconds(_services.PostCombatDelay);
    }

    private static int[][] EncounterGroups(int wave, RouteActivity activity, bool optional)
    {
        if (optional)
        {
            return activity == RouteActivity.EliteBattle
                ? new[] { new[] { 30, 50, 80 }, new[] { 30, 50, 80 } }
                : new[] { new[] { 30, 30, 50, 30 }, new[] { 30, 30, 50, 30 } };
        }

        int[][] groups = GameScript.Round(wave);
        if (activity != RouteActivity.EliteBattle)
        {
            return groups;
        }

        for (int index = 0; index < groups.Length; index += 2)
        {
            int ordinary = Array.IndexOf(groups[index], 30);
            if (ordinary >= 0)
            {
                var eliteGroup = (int[])groups[index].Clone();
                eliteGroup[ordinary] = 80;
                groups[index] = eliteGroup;
            }
        }
        return groups;
    }

    private IEnumerator CollectWaveLoot()
    {
        SetPhase(RunPhase.CollectingLoot);
        Time.timeScale = 1;
        _ui.Note("РЎРѕР±РёСЂР°РµРј РґРѕР±С‹С‡Сѓ");
        RunEconomyContext scope = Economy;
        yield return Shards.CollectAll();
        if (!IsCurrentRun(scope))
        {
            yield break;
        }
        yield return Coins.CollectAll(new CoinCollectionRequest(scope, _collectionMuzzle, _collectionTarget));
    }

    private void CountSkippedEnemy(float maximumHealth)
    {
        var coins = (CoinCollectionService)Coins;
        _skippedCoinValue = checked(_skippedCoinValue + coins.GetDropValue(EnemyDeathInfo.KindForHealth(maximumHealth)));
    }

    private void FinishSkippedWave()
    {
        SetPhase(RunPhase.CollectingLoot);
        Shooter.StopShotsForWaveSkip();
        foreach (Enemy enemy in G.Enemies.ToArray())
        {
            if (enemy == null || !enemy.IsAlive)
            {
                continue;
            }

            CountSkippedEnemy(enemy.MaxHealth);
            enemy.Despawn();
        }

        // Real kills already produced loot. Only living and unspawned enemies need a direct coin payout.
        ((CoinCollectionService)Coins).CollectImmediately(_skippedCoinValue);
        ((ShardDropService)Shards).CollectImmediately();
    }

    private IEnumerator WaitForNextGroup(List<EnemyLife> members, float deadline)
    {
        while (!_skipWaveRequested && Time.time < deadline)
        {
            bool hasSurvivors = members.Exists(enemy => enemy.IsAlive);
            if (!hasSurvivors && !_spawner.HasPendingFastEnemyInGroup(Pack))
            {
                float clearDeadline = Mathf.Min(deadline, Time.time + ClearedGroupDelay);
                while (!_skipWaveRequested && Time.time < clearDeadline)
                {
                    yield return null;
                }
                yield break;
            }
            yield return null;
        }
    }

    private void PrepareIntermissionStage()
    {
        CurrentStage = _intermissionStages[_intermissionIndex];
        ChoosingModule = false;
        RewardsComplete = CurrentStage != WaveSettings.IntermissionStage.Rewards;
        Offers = RewardsComplete ? Array.Empty<AmmoItem>() : AmmoGenerator.Offer(false);
    }

    public void Choose(int offer, int slot)
    {
        if (!AwaitingReward || RewardsComplete || offer < 0 || offer >= Offers.Length
            || slot < 0 || slot >= Drum.MaxBullets)
        {
            return;
        }
        GameAudio.Play(SoundCue.Select);
        Drum.Install(slot, Offers[offer], ChoosingModule);
        if (!ChoosingModule)
        {
            ChoosingModule = true;
            Offers = AmmoGenerator.Offer(true);
            _ui.ShowReward();
            return;
        }
        RewardsComplete = true;
        _ui.ShowReward();
    }

    public bool ContinueAfterRewards()
    {
        if (!AwaitingReward || !RewardsComplete || !Economy.IsActive || _ui.UpgradeScreen.AwaitingConfirmation)
        {
            return false;
        }
        if (HasNextStage)
        {
            _intermissionIndex++;
            PrepareIntermissionStage();
            _ui.ShowReward();
            return true;
        }

        _ui.HideReward();
        SetPhase(RunPhase.Starting);
        if (!UsesOverworld)
        {
            Time.timeScale = 1;
        }
        return true;
    }

    public bool SwapRewardCartridges(int first, int second)
    {
        if (!AwaitingReward || first < 0 || second < 0 || first >= Drum.MaxBullets || second >= Drum.MaxBullets)
        {
            return false;
        }
        Drum.SwapCartridges(first, second);
        return true;
    }

    private void SetPhase(RunPhase phase)
    {
        if (Phase == phase)
        {
            return;
        }
        Phase = phase;
        PhaseChanged?.Invoke(phase);
    }

    public void Lose()
    {
        if (Victory || Defeated)
        {
            return;
        }
        SetPhase(RunPhase.Defeat);
        Economy?.Dispose();
        StopAllCoroutines();
        Time.timeScale = 0;
        GameAudio.SilenceCombat();
        GameAudio.Play(SoundCue.Defeat, delay: 0.45f);
        if (_ui != null)
        {
            _ui.ShowDefeat();
        }
    }

    public static void RestartCurrentScene()
    {
        if (Instance != null)
        {
            Instance.SetPhase(RunPhase.Restarting);
            Instance.Economy?.Dispose();
            Instance.StopAllCoroutines();
        }
        Time.timeScale = 1;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnDestroy()
    {
        Economy?.Dispose();
        if (Instance == this)
        {
            Instance = null;
        }
        Time.timeScale = 1;
    }
}
