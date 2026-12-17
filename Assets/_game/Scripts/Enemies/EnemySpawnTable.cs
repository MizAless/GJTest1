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

[Serializable]
public sealed class FastEncounterProfile
{
    [Min(1)] public int FirstWave = 1;
    [Min(1)] public int FastPerGroup = 1;
    [Min(1)] public int MaxAlive = 1;
    [Min(0)] public float ReplacementDelay = 0.5f;
    public Enemy[] Rotation = Array.Empty<Enemy>();
}

[CreateAssetMenu(menuName = "Prototype/Enemies/Spawn table")]
public sealed class EnemySpawnTable : ScriptableObject
{
    public const string ResourcePath = "Enemies/EnemySpawnTable";
    public FastEncounterProfile[] FastEncounters = Array.Empty<FastEncounterProfile>();

    public FastEncounterProfile ResolveFastEncounter(int wave)
    {
        FastEncounterProfile best = null;
        foreach (FastEncounterProfile profile in FastEncounters)
        {
            if (profile != null && profile.FirstWave <= wave && profile.Rotation.Length > 0
                && (best == null || profile.FirstWave > best.FirstWave))
            {
                best = profile;
            }
        }
        return best;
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
