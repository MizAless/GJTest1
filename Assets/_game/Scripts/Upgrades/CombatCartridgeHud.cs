using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public sealed class CombatCartridgeHud : MonoBehaviour
{
    private const float RotationSeconds = 0.15f;
    private const float ShotArcSeconds = 0.38f;
    private const float ReloadArcFraction = 0.66f;
    private const float TailFadeStart = 0.1f;
    private const float PulseSeconds = 0.32f;
    private const float ReloadFlashSeconds = 0.24f;
    private const float DefaultHudWidthFraction = 0.125f;
    private const float IconWidthFraction = 0.395f;
    private const float IconHeightLimit = 0.208f;
    private const float ReadyBrightnessRatio = 1.1f;

    private static readonly Color ReadyGold = new Color(1f, 0.72f, 0.31f);
    private static readonly Color ShotTransferColor = new Color(1f, 0.57f, 0.34f);
    // UI vertex colors cap at white. Keep the ready cartridge 10% brighter than the idle ones.
    private static readonly Color IdleTint = new Color(1f / ReadyBrightnessRatio, 1f / ReadyBrightnessRatio, 1f / ReadyBrightnessRatio);
    private static readonly Color SpentTint = new Color(0.48f, 0.47f, 0.5f, 0.46f);

    private sealed class Slot
    {
        public RectTransform Column;
        public CanvasGroup Visibility;
        public RectTransform Motion;
        public Tween Tilt;
        public Tween Punch;
        public Tween Shake;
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
    private BulletContainer _drum;
    private CombatCartridgeHudSettings _settings;
    private StackedUpgradeTooltip _tooltips;
    private RectTransform _rect;
    private RectTransform _effects;
    private RectTransform _ejections;
    private RectTransform _canvasRect;
    private Slot[] _slots;
    private int _hovered = -1;
    private float _slotHeight;
    private int _shownUsed;
    private float _rotationElapsed;
    private float _reloadFlashStarted = float.NegativeInfinity;

    public static CombatCartridgeHud Create(RunDirector run, Canvas canvas)
    {
        const float rightEdge = 0.975f;
        RectTransform rect = ChildRect(canvas.transform, "Combat cartridges",
            new Vector2(rightEdge - DefaultHudWidthFraction, 0f), new Vector2(rightEdge, 0f));
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 18f);
        CombatCartridgeHud hud = rect.gameObject.AddComponent<CombatCartridgeHud>();
        hud.Initialize(run, canvas, rect);
        return hud;
    }

    private void Initialize(RunDirector run, Canvas canvas, RectTransform rect)
    {
        _drum = run.Drum;
        _settings = Resources.Load<CombatCartridgeHudSettings>(CombatCartridgeHudSettings.ResourcePath);
        _rect = rect;
        _canvasRect = (RectTransform)canvas.transform;
        _tooltips = gameObject.AddComponent<StackedUpgradeTooltip>();
        _tooltips.Initialize(canvas, rect);
        _slots = new Slot[_drum.MaxBullets];
        for (int index = 0; index < _slots.Length; index++)
        {
            _slots[index] = BuildSlot(run, index);
        }
        // Anchor flight coordinates to the fixed edge so an adjustment does not move airborne cartridges.
        _ejections = ChildRect(rect, "Cartridge ejections", new Vector2(1f, 0f), Vector2.one);
        _effects = ChildRect(rect, "Trigger effects", Vector2.zero, Vector2.one);
        _drum.CombatTransferred += OnTransfer;
        _drum.ReloadTransferred += OnReloadTransfer;
        _drum.Reloaded += ResetRotation;
        _drum.ReloadFinished += StartReloadFlash;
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

        RectTransform motion = ChildRect(column, "Cartridge motion", Vector2.zero, Vector2.one);
        RawImage halo = CartridgeUiGlow.Add(motion, "Cartridge highlight");
        SetAnchors(halo.rectTransform, new Vector2(-0.24f, 0.04f), new Vector2(1.24f, 1.12f));

        RawImage triggerHighlight = CartridgeUiGlow.Add(motion, "Trigger destination");
        SetAnchors(triggerHighlight.rectTransform, halo.rectTransform.anchorMin, halo.rectTransform.anchorMax);
        CartridgeUiGlow.FadeTrigger(triggerHighlight, false, CartridgeUiGlow.TriggerFadeSeconds);

        // Draw the badge first so it slides under the opaque pixels of the cartridge.
        Vector2 badgeAnchor = new Vector2(0.5f, 0f);
        Image border = Decoration(motion, "Rarity badge", badgeAnchor, badgeAnchor);
        border.color = Color.black;
        CanvasGroup badge = border.gameObject.AddComponent<CanvasGroup>();
        badge.blocksRaycasts = false;
        badge.interactable = false;
        Image fill = Decoration(border.rectTransform, "Rarity color", Vector2.zero, Vector2.one);
        fill.rectTransform.offsetMin = Vector2.one;
        fill.rectTransform.offsetMax = new Vector2(-1f, 0f);

        Vector2 iconAnchor = new Vector2(0.5f, 0.55f);
        RawImage icon = ChildRect(motion, "Cartridge visual", iconAnchor, iconAnchor).gameObject.AddComponent<RawImage>();
        icon.raycastTarget = false;
        return new Slot
        {
            Column = column,
            Visibility = column.gameObject.AddComponent<CanvasGroup>(),
            Motion = motion,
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
        UpdateRotation();
        UpdateSlots();
    }

    private void UpdateLayout()
    {
        float spacing = _settings != null ? _settings.CartridgeSpacing : 1f;
        Vector2 left = _rect.anchorMin;
        float anchorX = _rect.anchorMax.x - DefaultHudWidthFraction * spacing;
        if (!Mathf.Approximately(left.x, anchorX))
        {
            left.x = anchorX;
            _rect.anchorMin = left;
        }

        // The row controls spacing, while icon size stays tied to the screen.
        Rect screen = _canvasRect.rect;
        float iconWidth = screen.width * IconWidthFraction / _slots.Length;
        float iconHeight = Mathf.Min(iconWidth / CartridgeIconCache.AspectRatio, screen.height * IconHeightLimit);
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
        AmmoItem[] cartridges = _drum.Cartridges;
        if (cartridges == null)
        {
            return;
        }
        for (int index = 0; index < Mathf.Min(_slots.Length, cartridges.Length); index++)
        {
            Slot slot = _slots[index];
            AmmoItem item = cartridges[index];
            Texture texture = _icons.Get(item);
            if (slot.Cartridge.texture != texture)
            {
                slot.Cartridge.texture = texture;
            }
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
        float reloadVisibility = _settings != null
            ? _settings.EvaluateReloadOpacity(_drum.ReloadProgress)
            : CombatCartridgeHudSettings.DefaultReloadOpacity(_drum.ReloadProgress);
        float flashProgress = (now - _reloadFlashStarted) / ReloadFlashSeconds;
        float flash = flashProgress >= 0f && flashProgress < 1f ? 0.48f * Mathf.Sin(Mathf.PI * flashProgress) : 0f;
        for (int index = 0; index < _slots.Length; index++)
        {
            Slot slot = _slots[index];
            bool spent = index < _drum.Used;
            bool current = index == _drum.Used && !_drum.IsReloading;
            CartridgeUiGlow.FadeTrigger(slot.TriggerHighlight, _targets.Contains(index), Time.unscaledDeltaTime);
            slot.HoverAmount = Mathf.Lerp(slot.HoverAmount, _hovered == index ? 1f : 0f, blend);
            UpdateCartridge(slot, spent, current, reloadVisibility, blend);

            float pulse = Mathf.Clamp01((slot.PulseUntil - now) / PulseSeconds);
            Color glow = ReadyGold;
            glow.a = current ? 0.61f : 0f;
            if (pulse > 0f)
            {
                glow = Color.Lerp(glow, slot.PulseColor, pulse);
            }
            if (flash > 0f)
            {
                float alpha = Mathf.Lerp(glow.a, 1f, flash);
                glow = Color.Lerp(glow, ReadyGold, flash);
                glow.a = alpha;
            }
            slot.Halo.color = glow;
            slot.Halo.enabled = glow.a > 0f;
            slot.Halo.transform.localScale = Vector3.one * (1f + pulse * 0.22f);
        }
    }

    private void StartReloadFlash()
    {
        if (isActiveAndEnabled)
        {
            _reloadFlashStarted = Time.unscaledTime;
        }
    }

    private void UpdateCartridge(Slot slot, bool spent, bool current, float reloadVisibility, float blend)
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
            tint = Color.Lerp(SpentTint, IdleTint, reloadVisibility);
        }
        Color rendered = Color.Lerp(slot.Cartridge.color, tint, blend);
        if (_drum.IsReloading)
        {
            rendered.a = tint.a;
        }
        slot.Cartridge.color = rendered;

        RectTransform badge = (RectTransform)slot.RarityBadge.transform;
        float badgeHeight = _slotHeight * Mathf.Lerp(0.20f, 0.53f, slot.HoverAmount) + baseHeight * 0.65f;
        badge.anchoredPosition = Vector2.up * badgeHeight;
        // Hide the last edge of the frame even on cartridges with a narrow casing.
        float conceal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.95f, slot.HoverAmount));
        slot.RarityBadge.alpha = (spent ? Mathf.Lerp(0.5f, 1f, reloadVisibility) : 1f) * (1f - conceal);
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

    private void UpdateRotation()
    {
        if (_shownUsed >= _drum.Used || Time.deltaTime <= 0f || _slotHeight <= 0f)
        {
            return;
        }

        int ejected = _shownUsed;
        Slot returning = _slots[ejected];
        if (_rotationElapsed == 0f)
        {
            CartridgeEjection.Play(_ejections, _canvasRect, returning.Cartridge, this);
            returning.Visibility.alpha = 0f;
            returning.Visibility.blocksRaycasts = false;
            SetColumn(returning.Column, _slots.Length - 1);
        }

        _rotationElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(_rotationElapsed / RotationSeconds);
        float slide = DOVirtual.EasedValue(0f, 1f, progress, Ease.InOutCubic);
        for (int index = 0; index < _slots.Length; index++)
        {
            if (index != ejected)
            {
                int position = _drum.Next(index - _shownUsed);
                SetColumn(_slots[index].Column, position - slide);
            }
        }

        float fade = Mathf.InverseLerp(TailFadeStart, 1f, progress);
        returning.Visibility.alpha = Mathf.SmoothStep(0f, 1f, fade);
        returning.Visibility.blocksRaycasts = fade > 0.5f;

        if (progress >= 1f)
        {
            _shownUsed++;
            _rotationElapsed = 0f;
        }
    }

    private void SetColumn(RectTransform column, float position)
    {
        Vector2 min = new Vector2(position / _slots.Length, 0f);
        Vector2 max = new Vector2((position + 1f) / _slots.Length, 1f);
        if (column.anchorMin != min)
        {
            column.anchorMin = min;
        }
        if (column.anchorMax != max)
        {
            column.anchorMax = max;
        }
        if (column.anchoredPosition != Vector2.zero)
        {
            column.anchoredPosition = Vector2.zero;
        }
    }

    private void ResetRotation()
    {
        if (_slots == null)
        {
            return;
        }

        _shownUsed = _drum.Used;
        _rotationElapsed = 0f;
        for (int index = 0; index < _slots.Length; index++)
        {
            Slot slot = _slots[index];
            SetColumn(slot.Column, _drum.Next(index - _shownUsed));
            slot.Visibility.alpha = 1f;
            slot.Visibility.blocksRaycasts = true;
        }
    }

    private void OnTransfer(int source, int target)
    {
        PlayTransfer(source, target, ShotTransferColor, ShotArcSeconds, 0.22f, 0.18f, true);
    }

    private void OnReloadTransfer(int source, int target, float stepSeconds)
    {
        float travel = stepSeconds * ReloadArcFraction;
        float shake = Mathf.Min(0.18f, stepSeconds - travel);
        PlayTransfer(source, target, CartridgeUiGlow.TriggerColor, travel, Mathf.Min(stepSeconds, 0.22f), shake, false);
    }

    private void PlayTransfer(int source, int target, Color color, float duration, float punchSeconds,
        float shakeSeconds, bool unscaledTime)
    {
        if (!isActiveAndEnabled || source == target || duration <= 0f)
        {
            return;
        }

        Slot origin = _slots[source];
        Slot destination = _slots[target];
        CartridgeTransferArc.Play(_effects, origin.Cartridge.rectTransform,
            destination.Cartridge.rectTransform, color, duration, unscaledTime, this,
            () =>
            {
                Pulse(source, color);
                PunchSource(origin, destination, punchSeconds, unscaledTime);
            },
            () =>
            {
                Pulse(target, color);
                ShakeTarget(destination, shakeSeconds, unscaledTime);
            });
    }

    private void PunchSource(Slot source, Slot target, float seconds, bool unscaledTime)
    {
        float direction = Mathf.Sign(target.Column.position.x - source.Column.position.x);
        source.Tilt?.Kill();
        source.Punch?.Kill();
        source.Motion.localRotation = Quaternion.identity;
        source.Motion.localScale = Vector3.one;
        source.Tilt = source.Motion.DOPunchRotation(Vector3.forward * (-9f * direction), seconds, 3, 0.25f)
            .SetUpdate(unscaledTime).SetTarget(this);
        source.Punch = source.Motion.DOPunchScale(Vector3.one * 0.075f, seconds, 3, 0.25f)
            .SetUpdate(unscaledTime).SetTarget(this);
    }

    private void ShakeTarget(Slot target, float seconds, bool unscaledTime)
    {
        if (seconds <= 0f)
        {
            return;
        }
        target.Shake?.Kill();
        target.Motion.anchoredPosition = Vector2.zero;
        target.Shake = target.Motion.DOShakeAnchorPos(seconds, new Vector2(5f, 1.5f), 10, 35f)
            .SetUpdate(unscaledTime).SetTarget(this);
    }

    private void Pulse(int index, Color color)
    {
        _slots[index].PulseUntil = Time.unscaledTime + PulseSeconds;
        _slots[index].PulseColor = color;
    }

    private void OnDisable()
    {
        DOTween.Kill(this);
        _reloadFlashStarted = float.NegativeInfinity;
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
                slot.Motion.localRotation = Quaternion.identity;
                slot.Motion.localScale = Vector3.one;
                slot.Motion.anchoredPosition = Vector2.zero;
                CartridgeUiGlow.FadeTrigger(slot.TriggerHighlight, false, CartridgeUiGlow.TriggerFadeSeconds);
            }
            ResetRotation();
        }
    }

    private void OnDestroy()
    {
        if (_drum != null)
        {
            _drum.CombatTransferred -= OnTransfer;
            _drum.ReloadTransferred -= OnReloadTransfer;
            _drum.Reloaded -= ResetRotation;
            _drum.ReloadFinished -= StartReloadFlash;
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
