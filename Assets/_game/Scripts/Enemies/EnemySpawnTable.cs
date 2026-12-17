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
    [Tooltip("X: route progress, Y: share of groups allowed a second fast enemy.")]
    public AnimationCurve PairFrequency = new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(0.2f, 0f), new Keyframe(1f / 3f, 0.15f),
        new Keyframe(0.5f, 0.35f), new Keyframe(1f, 0.65f));
    [Min(0)] public float ReplacementDelay = 0.5f;
    public Enemy[] Rotation = Array.Empty<Enemy>();
}

[CreateAssetMenu(menuName = "Prototype/Enemies/Spawn table")]
public sealed class EnemySpawnTable : ScriptableObject
{
    public const string ResourcePath = "Enemies/EnemySpawnTable";
    public FastEncounterProfile FastEncounter = new FastEncounterProfile();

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
