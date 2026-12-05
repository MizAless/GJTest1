using System;

// A pooled Enemy component can represent several separate targets during a run.
public readonly struct EnemyLife : IEquatable<EnemyLife>
{
    public Enemy Enemy { get; }
    private readonly int _lifeId;

    public EnemyLife(Enemy enemy)
    {
        Enemy = enemy;
        _lifeId = enemy.LifeId;
    }

    public bool IsAlive => Enemy != null && Enemy.LifeId == _lifeId && Enemy.IsAlive;

    public bool Equals(EnemyLife other) => _lifeId == other._lifeId;
    public override bool Equals(object obj) => obj is EnemyLife other && Equals(other);
    public override int GetHashCode() => _lifeId;
}
