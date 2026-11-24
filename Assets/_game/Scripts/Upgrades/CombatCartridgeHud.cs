using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public sealed class CombatCartridgeHud : MonoBehaviour
{
    private const float RechargeBatchSpacing = 0.1f;
    private const float PulseSeconds = 0.32f;

    private static readonly Color ReadyGold = new Color(1f, 0.72f, 0.31f);
    private static readonly Color ShotTransferColor = new Color(1f, 0.57f, 0.34f);
    private static readonly Color SpentTint = new Color(0.48f, 0.47f, 0.5f, 0.46f);

    private sealed class Slot
    {
        public RawImage Cartridge;
        public RawImage Halo;
        public Image Marker;
        public Image Module;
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
        RectTransform rect = ChildRect(canvas.transform, "Combat cartridges", new Vector2(0.67f, 0f), new Vector2(0.975f, 0f));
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

        RawImage icon = ChildRect(column, "Cartridge visual", new Vector2(0.5f, 0.55f),
            new Vector2(0.5f, 0.55f)).gameObject.AddComponent<RawImage>();
        icon.raycastTarget = false;

        Image module = Decoration(column, "Module marker", new Vector2(0.78f, 0.25f), new Vector2(0.78f, 0.25f));
        module.rectTransform.sizeDelta = new Vector2(7f, 7f);
        module.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        Image marker = Decoration(column, "Chamber marker", new Vector2(0.35f, 0), new Vector2(0.65f, 0));
        marker.rectTransform.sizeDelta = new Vector2(0f, 3f);
        return new Slot { Cartridge = icon, Halo = halo, Marker = marker, Module = module };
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
        float iconHeight = Mathf.Min(cellWidth / CartridgeIconCache.AspectRatio, _canvasRect.rect.height * 0.16f);
        if (Mathf.Approximately(iconHeight, _slotHeight))
        {
            return;
        }

        _slotHeight = iconHeight;
        _rect.sizeDelta = new Vector2(0, iconHeight + 14f);
        foreach (Slot slot in _slots)
        {
            slot.Cartridge.rectTransform.sizeDelta = new Vector2(iconHeight * CartridgeIconCache.AspectRatio, iconHeight);
        }
    }

    private void RefreshIcons()
    {
        for (int index = 0; index < _slots.Length; index++)
        {
            Slot slot = _slots[index];
            slot.Cartridge.texture = _icons.Get(_drum.Cartridges[index]);
            AmmoItem module = _drum.Sockets[index];
            slot.Module.enabled = module != null;
            if (module != null)
            {
                slot.Module.color = AmmoItem.RarityColor(module.Rarity);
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
            bool destination = _targets.Contains(index);
            Transform icon = slot.Cartridge.transform;
            Vector3 scale = Vector3.one * (current ? 1.15f : 1f);
            icon.localScale = Vector3.Lerp(icon.localScale, scale, blend);
            float height = spent ? -4f : 0f;
            Vector2 offset = Vector2.up * (current ? 7f : height);
            slot.Cartridge.rectTransform.anchoredPosition =
                Vector2.Lerp(slot.Cartridge.rectTransform.anchoredPosition, offset, blend);
            slot.Cartridge.color = Color.Lerp(slot.Cartridge.color, spent ? SpentTint : Color.white, blend);

            float pulse = Mathf.Clamp01((slot.PulseUntil - now) / PulseSeconds);
            Color glow = destination ? CartridgeUiGlow.TriggerColor : ReadyGold;
            float readyAlpha = current ? 0.61f : 0f;
            glow.a = destination ? 0.78f : readyAlpha;
            if (pulse > 0f)
            {
                glow = Color.Lerp(glow, slot.PulseColor, pulse);
            }
            slot.Halo.color = glow;
            slot.Halo.enabled = glow.a > 0f;
            slot.Halo.transform.localScale = Vector3.one * (1f + pulse * 0.22f);
            Color marker = new Color(0.56f, 0.43f, 0.26f, spent ? 0.24f : 0.65f);
            if (destination)
            {
                marker = CartridgeUiGlow.TriggerColor;
            }
            else if (current)
            {
                marker = ReadyGold;
            }
            slot.Marker.color = Color.Lerp(marker, slot.PulseColor, pulse);
            slot.Module.canvasRenderer.SetAlpha(spent ? 0.4f : 1f);
        }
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
