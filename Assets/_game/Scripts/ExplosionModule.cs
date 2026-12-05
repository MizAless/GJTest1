using UnityEngine;

public class ExplosionModule : BulletModule
{
    public override void OnHitEnemy(Enemy enemy, ref bool shouldDestroy)
    {
        GameplayPool.Spawn(G.DataBase.ExplosionPrefab, enemy.transform.position, Quaternion.identity);
    }
}