using UnityEngine;

[CreateAssetMenu(menuName = "Prototype/Enemies/Spitting bat")]
public sealed class SpittingBatSettings : ScriptableObject
{
    [Min(0.1f)] public float ApproachSpeed = 9f;
    [Min(0.1f)] public float AttackRange = 10f;
    [Min(0)] public float SwayWidth = 2.2f;
    [Min(0.1f)] public float SwayPeriod = 1.8f;
    [Min(0)] public float FlightHeight = 2.25f;
    [Min(0)] public float BobHeight = 0.3f;
    [Min(0.1f)] public float BobPeriod = 1.35f;
    [Min(0.1f)] public float FlapFramesPerSecond = 10f;
    [Min(0.1f)] public float WindupSeconds = 0.45f;
    [Min(0.1f)] public float RecoverySeconds = 1.1f;
    [Min(0.1f)] public float SlimeSpeed = 12f;
    [Min(0)] public float SlimeDamage = 10f;

    public Sprite Reference;
    public Sprite FlapUp;
    public Sprite FlapDown;
    public Sprite Windup;
    public Sprite Spit;
    public Sprite Slime;
}
