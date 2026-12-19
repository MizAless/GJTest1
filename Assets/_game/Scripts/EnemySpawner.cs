using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private float _spawnTime = 0.2f;
    [SerializeField] private Enemy _enemyPrefab;
    [SerializeField] private float _spawnRadius = 7;
    [SerializeField] private Transform _spawnPoint;
    [SerializeField] private Transform[] _roadSpawnPoints;
    private int _nextRoadSpawn;
    private const float RowSpacing = 0.8f;
    private const float ColumnAngle = 14f;
    private const int OrdinaryHealth = 30;
    private const int LaneCount = 3;
    private const int OrdinarySpawnNumerator = 2;
    private const int OrdinarySpawnDenominator = 3;
    private int _ordinaryRoundingCarry = 1;
    private int _spawnedGroups;
    private EnemySpawnTable _spawnTable;
    private FastEncounterProfile _fastProfile;
    private int _nextFastEnemy;
    private float _fastPairCredit;
    private float _fastPairFrequency;
    private float? _nextFastSpawnTime;
    private readonly List<EnemyLife> _liveFastEnemies = new List<EnemyLife>();
    private readonly Queue<(Enemy Prefab, int Health, Vector3 Position, List<EnemyLife> Members, int Group, int Capacity)> _pendingFastEnemies
        = new Queue<(Enemy, int, Vector3, List<EnemyLife>, int, int)>();
    public bool IsSpawning { get; private set; }
    public bool HasPendingFastEnemies => _pendingFastEnemies.Count > 0;

    public bool HasPendingFastEnemyInGroup(int group)
    {
        foreach (var pending in _pendingFastEnemies)
        {
            if (pending.Group == group)
            {
                return true;
            }
        }
        return false;
    }

    public void BeginEncounter(float routeProgress, bool fastEncounter)
    {
        _pendingFastEnemies.Clear();
        _liveFastEnemies.Clear();
        _nextFastEnemy = 0;
        _nextFastSpawnTime = null;
        _fastProfile = fastEncounter && StaticShooterStage.Instance != null
            ? SpawnTable?.FastEncounter : null;
        if (_fastProfile?.Rotation == null || _fastProfile.Rotation.Length == 0)
        {
            _fastProfile = null;
        }
        _fastPairFrequency = Mathf.Clamp01(_fastProfile?.PairFrequency?.Evaluate(routeProgress) ?? 0f);
    }

    public void SkipPendingFastEnemies(System.Action<int> onSkippedMember)
    {
        while (_pendingFastEnemies.Count > 0)
        {
            onSkippedMember(_pendingFastEnemies.Dequeue().Health);
        }
    }

    private EnemySpawnTable SpawnTable
    {
        get
        {
            if (_spawnTable == null)
            {
                _spawnTable = Resources.Load<EnemySpawnTable>(EnemySpawnTable.ResourcePath);
            }
            return _spawnTable;
        }
    }

    private void Update()
    {
        if (!HasPendingFastEnemies || RunDirector.Instance?.CombatActive != true
            || !HasFastCapacity(_pendingFastEnemies.Peek().Capacity))
        {
            return;
        }
        if (!_nextFastSpawnTime.HasValue)
        {
            _nextFastSpawnTime = Time.time + _fastProfile.ReplacementDelay;
        }
        if (Time.time >= _nextFastSpawnTime.Value)
        {
            var pending = _pendingFastEnemies.Dequeue();
            SpawnFastEnemy(pending.Prefab, pending.Health, pending.Position, pending.Members, pending.Group);
            _nextFastSpawnTime = null;
        }
    }

    private bool HasFastCapacity(int capacity)
    {
        _liveFastEnemies.RemoveAll(enemy => !enemy.IsAlive);
        return _liveFastEnemies.Count < capacity;
    }

    private void SpawnFastEnemy(Enemy prefab, int health, Vector3 position, List<EnemyLife> members,
        int? spawnGroup = null)
    {
        _liveFastEnemies.Add(SpawnMember(prefab, health, position, null, members, spawnGroup));
    }

    public IEnumerator SpawnPack(int[] health, List<EnemyLife> members = null, bool reduceOrdinary = false,
        System.Func<bool> skipRequested = null, System.Action<int> onSkippedMember = null)
    {
        if (IsSpawning)
        {
            yield break;
        }
        IsSpawning = true;
        Shooter shooter = FindAnyObjectByType<Shooter>();
        Vector3 origin = Vector3.zero;
        if (shooter != null)
        {
            origin = shooter.transform.position;
        }
        else if (_spawnPoint != null)
        {
            origin = _spawnPoint.position;
        }
        // Radial files keep targets aligned from the player's viewpoint, allowing real piercing hits.
        int columns = 1;
        if (_spawnedGroups % 2 == 1 || health.Length > 6)
        {
            columns = 2;
        }
        int laneRotation = _spawnedGroups % LaneCount;
        _spawnedGroups++;
        bool canUseRoadSpawn = StaticShooterStage.Instance != null && _spawnedGroups > 1;
        int fastCapacity = FastCapacityForGroup(health);
        int[] selected = SelectMembers(health, reduceOrdinary, fastCapacity, out Enemy[] prefabs, out bool[] fastMembers);
        float baseAngle = Random.value * 360f;
        int rows = Mathf.CeilToInt((float)health.Length / columns);
        float frontRadius = Mathf.Max(3f, _spawnRadius - (rows - 1) * RowSpacing);
        for (int member = 0; member < selected.Length; member++)
        {
            int index = selected[member];
            Enemy prefab = prefabs[index];
            int spawnHealth = prefab == _enemyPrefab ? health[index] : Mathf.RoundToInt(prefab.MaxHealth);
            if (skipRequested?.Invoke() == true)
            {
                onSkippedMember?.Invoke(spawnHealth);
                continue;
            }

            int column = index % columns;
            int row = index / columns;
            float angle = (baseAngle + (column - (columns - 1) * 0.5f) * ColumnAngle) * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
            Vector3 position = origin + direction * (frontRadius + row * RowSpacing);
            if (StaticShooterStage.Instance != null)
            {
                // Three advancing files, with depth-separated rows for piercing shots.
                int lane = (index + laneRotation) % LaneCount;
                position = new Vector3(-6.5f + lane * 6.5f + Random.Range(-0.4f, 0.4f),
                    0, 19 + index / LaneCount * 3.5f);
            }
            Transform roadEntry = null;
            if (canUseRoadSpawn && health[index] == OrdinaryHealth && prefabs[index] == _enemyPrefab
                && TryGetRoadSpawn(out Transform sideSpawn, out roadEntry))
            {
                position = sideSpawn.position;
                canUseRoadSpawn = false;
            }

            if (!fastMembers[index])
            {
                float phase = (lane + 0.5f) * Mathf.PI + row * 0.35f;
                float amplitude = StaticShooterStage.Instance != null
                    && prefab == _enemyPrefab && roadEntry == null ? 0.75f : 0f;
                float frequency = 1f + lane * 0.12f;
                int group = RunDirector.Instance != null ? RunDirector.Instance.Pack : 0;
                SpawnMember(prefab, spawnHealth, position, roadEntry, members, group,
                    phase, amplitude, frequency);
            }
            else if (!HasPendingFastEnemies && HasFastCapacity(fastCapacity))
            {
                SpawnFastEnemy(prefab, spawnHealth, position, members);
            }
            else
            {
                int group = RunDirector.Instance != null ? RunDirector.Instance.Pack : 0;
                _pendingFastEnemies.Enqueue((prefab, spawnHealth, position, members, group, fastCapacity));
            }
            if (member < selected.Length - 1)
            {
                float delay = Mathf.Min(_spawnTime, 0.2f);
                if (skipRequested == null)
                {
                    yield return new WaitForSeconds(delay);
                }
                else
                {
                    float deadline = Time.time + delay;
                    yield return new WaitUntil(() => Time.time >= deadline || skipRequested());
                }
            }
        }
        IsSpawning = false;
    }

    private static EnemyLife SpawnMember(Enemy prefab, int health, Vector3 position, Transform roadEntry,
        List<EnemyLife> members, int? spawnGroup = null, float pathPhase = 0f, float pathAmplitude = 0f,
        float pathFrequency = 0f)
    {
        Enemy enemy = GameplayPool.Spawn(prefab, position, Quaternion.identity);
        enemy.Configure(health, spawnGroup, pathPhase, pathAmplitude, pathFrequency);
        if (roadEntry != null)
        {
            enemy.SetRoadEntry(roadEntry.position);
        }
        if (StaticShooterStage.Instance != null && enemy.GetComponent<EnemyBehaviour>() == null
            && !enemy.TryGetComponent<ApproachingEnemyVisual>(out _))
        {
            enemy.gameObject.AddComponent<ApproachingEnemyVisual>();
        }
        G.Enemies.Add(enemy);
        EnemyLife life = new EnemyLife(enemy);
        members?.Add(life);
        return life;
    }

    private bool TryGetRoadSpawn(out Transform spawn, out Transform entry)
    {
        spawn = null;
        entry = null;
        if (_roadSpawnPoints == null || _roadSpawnPoints.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < _roadSpawnPoints.Length; i++)
        {
            Transform candidate = _roadSpawnPoints[_nextRoadSpawn];
            _nextRoadSpawn = (_nextRoadSpawn + 1) % _roadSpawnPoints.Length;
            if (candidate != null && candidate.childCount > 0)
            {
                spawn = candidate;
                entry = candidate.GetChild(0);
                return true;
            }
        }

        return false;
    }

    private int FastCapacityForGroup(int[] health)
    {
        if (_fastProfile == null)
        {
            return 0;
        }
        int firstOrdinarySlot = System.Array.IndexOf(health, OrdinaryHealth);
        if (firstOrdinarySlot < 0 || System.Array.IndexOf(health, OrdinaryHealth, firstOrdinarySlot + 1) < 0)
        {
            return 1;
        }
        _fastPairCredit += _fastPairFrequency;
        if (_fastPairCredit < 1f)
        {
            return 1;
        }
        _fastPairCredit -= 1f;
        return 2;
    }

    private int[] SelectMembers(int[] health, bool reduceOrdinary, int fastCapacity, out Enemy[] prefabs,
        out bool[] fastMembers)
    {
        prefabs = new Enemy[health.Length];
        fastMembers = new bool[health.Length];
        int fastCount = 0;
        List<int> selected = new List<int>(health.Length);
        for (int index = 0; index < health.Length; index++)
        {
            Enemy prefab = _enemyPrefab;
            if (_fastProfile == null)
            {
                prefab = ResolveEnemyPrefab(index, health[index]);
            }
            else if (health[index] == OrdinaryHealth && fastCount < fastCapacity)
            {
                Enemy candidate = _fastProfile.Rotation[_nextFastEnemy];
                _nextFastEnemy = (_nextFastEnemy + 1) % _fastProfile.Rotation.Length;
                if (candidate != null)
                {
                    prefab = candidate;
                    fastMembers[index] = true;
                    fastCount++;
                }
            }
            prefabs[index] = prefab;

            // Resolve special enemies using the original group slots before thinning.
            if (reduceOrdinary && health[index] == OrdinaryHealth && prefab == _enemyPrefab)
            {
                _ordinaryRoundingCarry += OrdinarySpawnNumerator;
                if (_ordinaryRoundingCarry < OrdinarySpawnDenominator)
                {
                    continue;
                }
                _ordinaryRoundingCarry -= OrdinarySpawnDenominator;
            }
            selected.Add(index);
        }
        return selected.ToArray();
    }

    private Enemy ResolveEnemyPrefab(int member, int health)
    {
        RunDirector run = RunDirector.Instance;
        if (StaticShooterStage.Instance == null || run == null)
        {
            return _enemyPrefab;
        }
        GameObject candidate = SpawnTable?.Resolve(run.Round, run.Pack, member, health);
        if (candidate != null && candidate.TryGetComponent(out Enemy enemy))
        {
            return enemy;
        }
        return _enemyPrefab;
    }
    public void CallSpawn(int enemyCount)
    {
        int[] health = new int[enemyCount];
        for (int index = 0; index < health.Length; index++)
        {
            health[index] = 30;
        }
        StartCoroutine(SpawnPack(health));
    }
}
