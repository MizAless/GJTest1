using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public sealed class CombatCartridgeHud : MonoBehaviour
{
    private const float RechargeBatchSpacing = 0.1f;
    private const float PulseSeconds = 0.32f;
    private const float HudWidthFraction = 0.25f;
    private const float IconToSlotWidth = 1.58f;
    private const float IconHeightLimit = 0.208f;
    private const float ReadyBrightnessRatio = 1.1f;

    private static readonly Color ReadyGold = new Color(1f, 0.72f, 0.31f);
    private static readonly Color ShotTransferColor = new Color(1f, 0.57f, 0.34f);
    // UI vertex colors cap at white. Keep the ready cartridge 10% brighter than the idle ones.
    private static readonly Color IdleTint = new Color(1f / ReadyBrightnessRatio, 1f / ReadyBrightnessRatio, 1f / ReadyBrightnessRatio);
    private static readonly Color SpentTint = new Color(0.48f, 0.47f, 0.5f, 0.46f);

    private sealed class Slot
    {
        public RawImage Cartridge;
        public RawImage Halo;
        public RawImage TriggerHighlight;
        public CanvasGroup RarityBadge;
        public Image RarityFill;
        public BulletRarity? Rarity;
        public float HoverAmount;
        public float PulseUntil;
        public Color PulseColor;
    }

    private readonly CartridgeIconCache _icons = new CartridgeIconCache();
    private readonly HashSet<int> _targets = new HashSet<int>();
    private readonly List<Vector2Int> _reloadTransfers = new List<Vector2Int>();
    private BulletContainer _drum;
    private StackedUpgradeTooltip _tooltips;
    private RectTransform _rect;
    private RectTransform _effects;
    private RectTransform _canvasRect;
    private Slot[] _slots;
    private int _hovered = -1;
    private float _slotHeight;

    public static CombatCartridgeHud Create(RunDirector run, Canvas canvas)
    {
        const float rightEdge = 0.975f;
        RectTransform rect = ChildRect(canvas.transform, "Combat cartridges",
            new Vector2(rightEdge - HudWidthFraction, 0f), new Vector2(rightEdge, 0f));
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 18f);
        CombatCartridgeHud hud = rect.gameObject.AddComponent<CombatCartridgeHud>();
        hud.Initialize(run, canvas, rect);
        return hud;
    }

    private void Initialize(RunDirector run, Canvas canvas, RectTransform rect)
    {
        _drum = run.Drum;
        _rect = rect;
        _canvasRect = (RectTransform)canvas.transform;
        _tooltips = gameObject.AddComponent<StackedUpgradeTooltip>();
        _tooltips.Initialize(canvas, rect);
        _slots = new Slot[_drum.MaxBullets];
        for (int index = 0; index < _slots.Length; index++)
        {
            _slots[index] = BuildSlot(run, index);
        }
        _effects = ChildRect(rect, "Trigger effects", Vector2.zero, Vector2.one);
        _drum.CombatTransferred += OnTransfer;
        RefreshIcons();
        UpdateLayout();
        UpdateSlots();
    }

    private Slot BuildSlot(RunDirector run, int index)
    {
        float left = (float)index / _slots.Length;
        float right = (float)(index + 1) / _slots.Length;
        RectTransform column = ChildRect(_rect, "Socket " + (index + 1), new Vector2(left, 0), new Vector2(right, 1));
        column.gameObject.AddComponent<Image>().color = Color.clear;
        column.gameObject.AddComponent<UpgradeSlotHover>().Initialize(run, _tooltips, index, SetHover);

        RawImage halo = CartridgeUiGlow.Add(column, "Cartridge highlight");
        SetAnchors(halo.rectTransform, new Vector2(-0.24f, 0.04f), new Vector2(1.24f, 1.12f));

        RawImage triggerHighlight = CartridgeUiGlow.Add(column, "Trigger destination");
        SetAnchors(triggerHighlight.rectTransform, halo.rectTransform.anchorMin, halo.rectTransform.anchorMax);
        CartridgeUiGlow.FadeTrigger(triggerHighlight, false, CartridgeUiGlow.TriggerFadeSeconds);

        // Draw the badge first so it slides under the opaque pixels of the cartridge.
        Vector2 badgeAnchor = new Vector2(0.5f, 0f);
        Image border = Decoration(column, "Rarity badge", badgeAnchor, badgeAnchor);
        border.color = Color.black;
        CanvasGroup badge = border.gameObject.AddComponent<CanvasGroup>();
        badge.blocksRaycasts = false;
        badge.interactable = false;
        Image fill = Decoration(border.rectTransform, "Rarity color", Vector2.zero, Vector2.one);
        fill.rectTransform.offsetMin = Vector2.one;
        fill.rectTransform.offsetMax = new Vector2(-1f, 0f);

        Vector2 iconAnchor = new Vector2(0.5f, 0.55f);
        RawImage icon = ChildRect(column, "Cartridge visual", iconAnchor, iconAnchor).gameObject.AddComponent<RawImage>();
        icon.raycastTarget = false;
        return new Slot
        {
            Cartridge = icon,
            Halo = halo,
            TriggerHighlight = triggerHighlight,
            RarityBadge = badge,
            RarityFill = fill
        };
    }

    private void LateUpdate()
    {
        UpdateLayout();
        RefreshIcons();
        UpdateSlots();
        PlayReloadTransfers();
    }

    private void UpdateLayout()
    {
        float cellWidth = _rect.rect.width / _slots.Length;
        float iconHeight = Mathf.Min(cellWidth * IconToSlotWidth / CartridgeIconCache.AspectRatio,
            _canvasRect.rect.height * IconHeightLimit);
        if (Mathf.Approximately(iconHeight, _slotHeight))
        {
            return;
        }

        _slotHeight = iconHeight;
        _rect.sizeDelta = new Vector2(0, iconHeight + 14f);
        foreach (Slot slot in _slots)
        {
            slot.Cartridge.rectTransform.sizeDelta = new Vector2(iconHeight * CartridgeIconCache.AspectRatio, iconHeight);
            RectTransform badge = (RectTransform)slot.RarityBadge.transform;
            badge.sizeDelta = new Vector2(iconHeight * 0.18f, 6f);
        }
    }

    private void RefreshIcons()
    {
        for (int index = 0; index < _slots.Length; index++)
        {
            Slot slot = _slots[index];
            AmmoItem item = _drum.Cartridges[index];
            slot.Cartridge.texture = _icons.Get(item);
            if (slot.Rarity != item.Rarity)
            {
                slot.Rarity = item.Rarity;
                slot.RarityFill.color = AmmoItem.RarityColor(item.Rarity);
                slot.RarityBadge.gameObject.SetActive(item.Rarity != BulletRarity.Common);
            }
        }
    }

    private void UpdateSlots()
    {
        float now = Time.unscaledTime;
        float blend = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
        for (int index = 0; index < _slots.Length; index++)
        {
            Slot slot = _slots[index];
            bool spent = index < _drum.Used;
            bool current = index == _drum.Used && !_drum.IsReloading;
            CartridgeUiGlow.FadeTrigger(slot.TriggerHighlight, _targets.Contains(index), Time.unscaledDeltaTime);
            slot.HoverAmount = Mathf.Lerp(slot.HoverAmount, _hovered == index ? 1f : 0f, blend);
            UpdateCartridge(slot, spent, current, blend);

            float pulse = Mathf.Clamp01((slot.PulseUntil - now) / PulseSeconds);
            Color glow = ReadyGold;
            glow.a = current ? 0.61f : 0f;
            if (pulse > 0f)
            {
                glow = Color.Lerp(glow, slot.PulseColor, pulse);
            }
            slot.Halo.color = glow;
            slot.Halo.enabled = glow.a > 0f;
            slot.Halo.transform.localScale = Vector3.one * (1f + pulse * 0.22f);
        }
    }

    private void UpdateCartridge(Slot slot, bool spent, bool current, float blend)
    {
        float readyScale = current ? 1.15f : 1f;
        float hoverScale = 1f + 0.11f * slot.HoverAmount;
        RectTransform icon = slot.Cartridge.rectTransform;
        icon.localScale = Vector3.Lerp(icon.localScale, Vector3.one * readyScale * hoverScale, blend);

        float baseHeight = spent ? -4f : 0f;
        if (current)
        {
            baseHeight = 7f;
        }
        Vector2 position = Vector2.up * (baseHeight + 6f * slot.HoverAmount);
        icon.anchoredPosition = Vector2.Lerp(icon.anchoredPosition, position, blend);

        Color tint = current ? Color.white : IdleTint;
        if (spent)
        {
            tint = SpentTint;
        }
        slot.Cartridge.color = Color.Lerp(slot.Cartridge.color, tint, blend);

        RectTransform badge = (RectTransform)slot.RarityBadge.transform;
        float badgeHeight = _slotHeight * Mathf.Lerp(0.20f, 0.53f, slot.HoverAmount) + baseHeight * 0.65f;
        badge.anchoredPosition = Vector2.up * badgeHeight;
        // Hide the last edge of the frame even on cartridges with a narrow casing.
        float conceal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.95f, slot.HoverAmount));
        slot.RarityBadge.alpha = (spent ? 0.5f : 1f) * (1f - conceal);
    }

    private void SetHover(int index, bool entered)
    {
        if (entered)
        {
            _hovered = index;
            _drum.GetTriggerTargets(index, _targets);
        }
        else if (_hovered == index)
        {
            _hovered = -1;
            _targets.Clear();
        }
    }

    private void OnTransfer(int source, int target)
    {
        if (!isActiveAndEnabled || source == target)
        {
            return;
        }

        if (_drum.IsReloading)
        {
            _reloadTransfers.Add(new Vector2Int(source, target));
        }
        else
        {
            PlayTransfer(source, target, ShotTransferColor, 0f);
        }
    }

    private void PlayReloadTransfers()
    {
        float delay = 0f;
        int previousSource = -1;
        for (int index = 0; index < _reloadTransfers.Count; index++)
        {
            Vector2Int edge = _reloadTransfers[index];
            if (edge.x != previousSource)
            {
                if (index > 0)
                {
                    delay = Mathf.Min(0.65f, delay + RechargeBatchSpacing);
                }
                previousSource = edge.x;
            }

            // Multiple layers may give the same recipient a boost in this step.
            if (index == 0 || edge != _reloadTransfers[index - 1])
            {
                PlayTransfer(edge.x, edge.y, CartridgeUiGlow.TriggerColor, delay);
            }
        }
        _reloadTransfers.Clear();
    }

    private void PlayTransfer(int source, int target, Color color, float delay)
    {
        CartridgeTransferArc.Play(_effects, _slots[source].Cartridge.rectTransform,
            _slots[target].Cartridge.rectTransform, color, delay, this,
            () => Pulse(source, color), () => Pulse(target, color));
    }

    private void Pulse(int index, Color color)
    {
        _slots[index].PulseUntil = Time.unscaledTime + PulseSeconds;
        _slots[index].PulseColor = color;
    }

    private void OnDisable()
    {
        DOTween.Kill(this);
        _reloadTransfers.Clear();
        _targets.Clear();
        _hovered = -1;
        if (_tooltips != null)
        {
            _tooltips.HideAll();
        }
        if (_slots != null)
        {
            foreach (Slot slot in _slots)
            {
                slot.PulseUntil = 0f;
                slot.HoverAmount = 0f;
                CartridgeUiGlow.FadeTrigger(slot.TriggerHighlight, false, CartridgeUiGlow.TriggerFadeSeconds);
            }
        }
    }

    private void OnDestroy()
    {
        if (_drum != null)
        {
            _drum.CombatTransferred -= OnTransfer;
        }
        _icons.Dispose();
    }

    private static Image Decoration(Transform parent, string name, Vector2 min, Vector2 max)
    {
        Image image = ChildRect(parent, name, min, max).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform ChildRect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        SetAnchors(rect, min, max);
        return rect;
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
