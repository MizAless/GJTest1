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
    public bool IsSpawning { get; private set; }
    public IEnumerator SpawnPack(int[] health, List<EnemyLife> members = null, bool reduceOrdinary = false,
        System.Func<bool> skipRequested = null, System.Action<int> onSkippedMember = null, bool fastEncounter = false)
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
        int[] selected = SelectMembers(health, reduceOrdinary, fastEncounter, out Enemy[] prefabs);
        float baseAngle = Random.value * 360f;
        int rows = Mathf.CeilToInt((float)health.Length / columns);
        float frontRadius = Mathf.Max(3f, _spawnRadius - (rows - 1) * RowSpacing);
        for (int member = 0; member < selected.Length; member++)
        {
            int index = selected[member];
            if (skipRequested?.Invoke() == true)
            {
                onSkippedMember?.Invoke(health[index]);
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

            Enemy enemy = GameplayPool.Spawn(prefabs[index], position, Quaternion.identity);
            enemy.Configure(health[index]);
            if (roadEntry != null)
            {
                enemy.SetRoadEntry(roadEntry.position);
            }
            if (StaticShooterStage.Instance != null)
            {
                if (enemy.GetComponent<EnemyBehaviour>() == null && !enemy.TryGetComponent<ApproachingEnemyVisual>(out _))
                {
                    enemy.gameObject.AddComponent<ApproachingEnemyVisual>();
                }
            }
            G.Enemies.Add(enemy);
            members?.Add(new EnemyLife(enemy));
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

    private int[] SelectMembers(int[] health, bool reduceOrdinary, bool fastEncounter, out Enemy[] prefabs)
    {
        prefabs = new Enemy[health.Length];
        List<int> selected = new List<int>(health.Length);
        for (int index = 0; index < health.Length; index++)
        {
            Enemy prefab = ResolveEnemyPrefab(index, health[index], fastEncounter);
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

    private Enemy ResolveEnemyPrefab(int member, int health, bool fastEncounter)
    {
        RunDirector run = RunDirector.Instance;
        if (StaticShooterStage.Instance == null || run == null)
        {
            return _enemyPrefab;
        }
        if (_spawnTable == null)
        {
            _spawnTable = Resources.Load<EnemySpawnTable>(EnemySpawnTable.ResourcePath);
        }
        GameObject candidate = null;
        if (_spawnTable != null)
        {
            candidate = fastEncounter && health == OrdinaryHealth && member % 3 != 2
                ? _spawnTable.FastEncounterPrefab(member)
                : _spawnTable.Resolve(run.Round, run.Pack, member, health);
        }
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
