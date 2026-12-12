using System;
using UnityEngine;

[Serializable]
public sealed class EnemySpawnRule
{
    public GameObject Prefab;
    [Min(1)] public int FirstWave = 1;
    [Min(1)] public int FirstGroup = 2;
    [Min(1)] public int GroupInterval = 2;
    [Min(0)] public int MemberIndex;
    [Min(1)] public int Health = 30;
}

[CreateAssetMenu(menuName = "Prototype/Enemies/Spawn table")]
public sealed class EnemySpawnTable : ScriptableObject
{
    public const string ResourcePath = "Enemies/EnemySpawnTable";
    [SerializeField] private GameObject[] _fastEncounterPrefabs = Array.Empty<GameObject>();

    public GameObject FastEncounterPrefab(int member)
    {
        return _fastEncounterPrefabs.Length == 0 ? null : _fastEncounterPrefabs[member % _fastEncounterPrefabs.Length];
    }

    public EnemySpawnRule[] Rules = Array.Empty<EnemySpawnRule>();

    public GameObject Resolve(int wave, int group, int member, int health)
    {
        foreach (EnemySpawnRule rule in Rules)
        {
            if (rule.Prefab != null && wave >= rule.FirstWave && group >= rule.FirstGroup
                && (group - rule.FirstGroup) % Mathf.Max(1, rule.GroupInterval) == 0
                && member == rule.MemberIndex && health == rule.Health)
            {
                return rule.Prefab;
            }
        }
        return null;
    }
}
