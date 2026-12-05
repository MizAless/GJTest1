using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Prototype/Wave Settings")]
public sealed class WaveSettings : ScriptableObject
{
    [Serializable]
    public sealed class Wave
    {
        public Group[] Groups = Array.Empty<Group>();
    }

    [Serializable]
    public sealed class Group
    {
        [Min(0f)]
        [Tooltip("Seconds from the start of this group to the next unless cleared earlier. Ignored for the last group.")]
        public float CooldownToNext = 5f;

        public EnemySlot[] Enemies = Array.Empty<EnemySlot>();
    }

    [Serializable]
    public struct EnemySlot
    {
        public EnemyType Type;

        public int Health => Type == EnemyType.Weak ? 30 : (int)Type;
    }

    public enum EnemyType
    {
        Weak = 0,
        Medium = 50,
        Strong = 80,
        Boss = 200
    }

    [Tooltip("Keep the existing spawn reduction for ordinary 30 HP enemies. Special replacements are unaffected.")]
    [SerializeField] private bool _reduceOrdinaryEnemies = true;
    [SerializeField] private Wave[] _waves = Array.Empty<Wave>();

    public bool ReduceOrdinaryEnemies => _reduceOrdinaryEnemies;
    public int WaveCount => _waves.Length;

    public Wave GetWave(int number)
    {
        if (number < 1 || number > WaveCount)
        {
            throw new ArgumentOutOfRangeException(nameof(number));
        }

        return _waves[number - 1];
    }
}
