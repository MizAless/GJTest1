using UnityEngine;

// Optional per-enemy locomotion/attack driver. Enemy keeps health, statuses, damage and loot ownership.
public abstract class EnemyBehaviour : MonoBehaviour
{
    public abstract Vector3 AimPosition { get; }
    public abstract string DisplayName { get; }
    public abstract void Initialize(Enemy owner, Transform target);
    public abstract void TickBehaviour(float deltaTime);

    public virtual void OnProjectileHit()
    {
    }

    public virtual void OnEnemyDied()
    {
    }
}
