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

    public float CartridgeSpacing => Mathf.Clamp(_cartridgeSpacing, MinimumSpacing, MaximumSpacing);
}
