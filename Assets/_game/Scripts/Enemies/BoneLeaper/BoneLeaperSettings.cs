using UnityEngine;

[CreateAssetMenu(menuName = "Prototype/Enemies/Bone leaper settings")]
public sealed class BoneLeaperSettings : ScriptableObject
{
    [Min(0.1f)] public float RunSpeed = 8.5f;
    [Range(0.1f, 0.95f)] public float TravelFraction = 2f / 3f;
    [Min(0.1f)] public float PrepareSeconds = 1.3f;
    [Min(0.01f)] public float FallSeconds = 0.12f;
    [Min(0.1f)] public float DownSeconds = 1;
    [Min(0.1f)] public float RiseSeconds = 0.35f;
    [Min(0.1f)] public float LeapSeconds = 0.45f;
    [Min(0)] public float LeapHeight = 1.8f;
    [Min(0)] public float LandingRecovery = 0.3f;
    [Min(0)] public float LeapDamage = 20;
    [Min(0)] public float MeleeDamage = 10;
    [Min(0.1f)] public float MeleeCooldown = 1.1f;
    [Min(0.05f)] public float MeleeWindup = 0.25f;
    [Min(0.1f)] public float ContactDistance = 0.8f;
    [Min(0.1f)] public float ApproachStopDistance = 0.65f;
    [Min(1)] public float RunFramesPerSecond = 5f / 1.5f;
    public bool BlendRunFrames = true;
    public Sprite Idle;
    public Sprite RunA;
    public Sprite RunB;
    public Sprite Prepare;
    public Sprite Fallen;
    public Sprite Rising;
    public Sprite Jump;
    public Sprite Land;
    public Sprite Attack;
}
