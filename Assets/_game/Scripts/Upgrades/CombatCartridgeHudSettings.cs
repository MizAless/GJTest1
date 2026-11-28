using UnityEngine;

[CreateAssetMenu(menuName = "Prototype/UI/Combat Cartridge HUD Settings")]
public sealed class CombatCartridgeHudSettings : ScriptableObject
{
    public const string ResourcePath = "Upgrades/CombatCartridgeHudSettings";

    private const float MinimumSpacing = 0.75f;
    private const float MaximumSpacing = 2.5f;

    [SerializeField, Range(MinimumSpacing, MaximumSpacing)]
    [Tooltip("Horizontal cartridge spacing. 1 uses the current layout. Changes apply live without resizing the cartridges.")]
    private float _cartridgeSpacing = 1f;

    [SerializeField]
    [Tooltip("X: reload progress (0–1). Y: amount of opacity restored (0–1). Changes apply live.")]
    private AnimationCurve _reloadOpacity = new AnimationCurve(
        new Keyframe(0f, 0f, 3f, 3f),
        new Keyframe(1f, 1f, 0f, 0f));

    public float CartridgeSpacing => Mathf.Clamp(_cartridgeSpacing, MinimumSpacing, MaximumSpacing);

    public float EvaluateReloadOpacity(float progress)
    {
        float time = Mathf.Clamp01(progress);
        if (_reloadOpacity == null || _reloadOpacity.length == 0)
        {
            return DefaultReloadOpacity(time);
        }
        return Mathf.Clamp01(_reloadOpacity.Evaluate(time));
    }

    public static float DefaultReloadOpacity(float progress)
    {
        float remaining = 1f - Mathf.Clamp01(progress);
        return 1f - remaining * remaining * remaining;
    }
}
