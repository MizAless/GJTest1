using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameEconomy;
using IntermissionStage = WaveSettings.IntermissionStage;

public class BandolierUpgradeScreen : MonoBehaviour
{
    private RunDirector _run;
    private Canvas _canvas;
    private RectTransform _view;
    private RectTransform _confirmation;
    private Text _heading;
    private Text _bandolierTitle;
    private RewardChestView _chest;
    private readonly Button[] _offerButtons = new Button[3];
    private readonly CanvasGroup[] _offerGroups = new CanvasGroup[3];
    private Text _instructions;
    private Text _confirmationText;
    private readonly Text[] _offerLabels = new Text[3];
    private readonly Image[] _offerPanels = new Image[3];
    private readonly Outline[] _offerOutlines = new Outline[3];
    private readonly RectTransform[] _slots = new RectTransform[6];
    private readonly RawImage[] _triggerHighlights = new RawImage[6];
    private readonly HashSet<int> _triggerTargets = new HashSet<int>();
    private int _hoveredSlot = -1;
    private UpgradeSelection _selection;
    private UpgradePresentation _presentation;
    private StackedUpgradeTooltip _tooltips;
    private Font _font;
    private RectTransform _rewards;
    private CraftingPage _craftPage;
    private ShopPage _shopPage;
    private Text _rewardsDone;
    private Text _coins;
    private Text _confirmLabel;
    private Button _nextWave;
    private Button _clearSelection;
    public IntermissionStage CurrentPage { get; private set; }
    public CraftingPage CraftPage => _craftPage;
    public ShopPage ShopPage => _shopPage;
    public bool AwaitingConfirmation => _selection.AwaitingConfirmation || _shopPage.AwaitingConfirmation;
    private static Color Gold => new Color(1, 0.76f, 0.4f);

    public UpgradeSelection Selection => _selection;
    public UpgradePresentation Presentation => _presentation;
    public StackedUpgradeTooltip Tooltips => _tooltips;
    public bool IsOpen => _view != null && _view.gameObject.activeSelf;

    public void Initialize(RunDirector run, Canvas canvas)
    {
        _run = run;
        _canvas = canvas;
        _font = PixelUiTheme.Font;
        _selection = new UpgradeSelection(run);
        _selection.Changed += Refresh;
        _view = Panel(canvas.transform, "Bandolier upgrades", Vector2.zero, Vector2.one,
            new Color(0.065f, 0.046f, 0.033f, 1));
        _view.gameObject.AddComponent<UpgradeTextMotionScope>();
        _heading = Label(_view, "Upgrade title", new Vector2(0.035f, 0.87f), new Vector2(0.72f, 0.965f), 27);
        _bandolierTitle = Label(_view, "Bandolier title", new Vector2(0.43f, 0.79f), new Vector2(0.97f, 0.86f), 20);
        _bandolierTitle.text = "ВАШ ПАТРОНТАШ";
        _rewards = Rect(_view, "Rewards page", Vector2.zero, Vector2.one);
        _rewards.SetAsFirstSibling();
        BuildRewardsBackdrop();
        RectTransform chestRoot = Rect(_rewards, "Reward chest", UpgradePresentation.ChestMouth,
            UpgradePresentation.ChestMouth);
        _chest = chestRoot.gameObject.AddComponent<RewardChestView>();
        _chest.Initialize();
        _rewardsDone = Label(_rewards, "Rewards complete", new Vector2(0.25f, 0.71f), new Vector2(0.75f, 0.83f), 27);
        _rewardsDone.text = "Награды получены";
        _rewardsDone.alignment = TextAnchor.MiddleCenter;
        _rewardsDone.color = Gold;
        for (int index = 0; index < 3; index++)
        {
            int offer = index;
            float bottom = 0.605f - index * 0.22f;
            Button button = Button(_rewards, "Upgrade offer " + (index + 1), new Vector2(0.025f, bottom),
                new Vector2(0.36f, bottom + 0.195f), () => _selection.SelectOffer(offer));
            _offerButtons[index] = button;
            _offerGroups[index] = button.gameObject.AddComponent<CanvasGroup>();
            _offerPanels[index] = button.GetComponent<Image>();
            _offerOutlines[index] = button.gameObject.AddComponent<Outline>();
            _offerOutlines[index].effectColor = Gold;
            _offerOutlines[index].effectDistance = new Vector2(2, -2);
            _offerLabels[index] = Label(button.transform, "Offer description", new Vector2(0.43f, 0.07f), new Vector2(0.97f, 0.93f), 16);
            button.gameObject.AddComponent<TooltipTrigger>().Bind(() => AmmoTooltipContent.Create(_run.Offers[offer]));
        }
        RectTransform renderRect = Rect(_view, "Rendered bandolier and offers", Vector2.zero, Vector2.one);
        RawImage image = renderRect.gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        _presentation = new GameObject("Upgrade presentation stage").AddComponent<UpgradePresentation>();
        _presentation.Initialize(run, _selection, image);
        _tooltips = _view.gameObject.AddComponent<StackedUpgradeTooltip>();
        _tooltips.Initialize(canvas);
        for (int index = 0; index < 6; index++)
        {
            int slot = index;
            Button button = Button(_view, "Upgrade slot " + (index + 1), Vector2.zero, Vector2.one,
                () => SelectSlot(slot));
            button.GetComponent<Image>().color = Color.clear;
            _slots[index] = (RectTransform)button.transform;
            _slots[index].anchorMin = _slots[index].anchorMax = new Vector2(0.5f, 0.5f);
            _triggerHighlights[index] = CartridgeUiGlow.Add(button.transform, "Trigger destination");
            Color highlight = CartridgeUiGlow.TriggerColor;
            highlight.a = 0f;
            _triggerHighlights[index].color = highlight;
            _triggerHighlights[index].enabled = false;
            button.gameObject.AddComponent<UpgradeSlotHover>().Initialize(run, _tooltips, slot, HoverSlot);
            Text number = Label(button.transform, "Slot number", new Vector2(0, 0), new Vector2(1, 0.12f), 16);
            number.text = (index + 1).ToString();
            number.alignment = TextAnchor.MiddleCenter;
            number.color = Gold;
        }
        _instructions = Label(_view, "Upgrade instructions", new Vector2(0.41f, 0.065f), new Vector2(0.97f, 0.19f), 16);
        _clearSelection = Button(_view, "Clear upgrade selection", new Vector2(0.025f, 0.07f), new Vector2(0.36f, 0.13f), ClearSelection);
        Text clearLabel = Label(_clearSelection.transform, "Label", Vector2.zero, Vector2.one, 16);
        clearLabel.text = "Снять выбор · Esc";
        clearLabel.alignment = TextAnchor.MiddleCenter;
        BuildPages();
        BuildConfirmation();
        _run.Economy.Inventory.Changed += OnInventoryChanged;
        _view.gameObject.SetActive(false);
        _presentation.gameObject.SetActive(false);
    }

    private void BuildRewardsBackdrop()
    {
        Sprite sprite = Resources.Load<Sprite>("Upgrades/RewardChestDryGulch");
        if (sprite == null)
        {
            return;
        }

        RectTransform backdrop = Rect(_rewards, "Dry gulch backdrop", Vector2.zero, Vector2.one);
        Image image = backdrop.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        AspectRatioFitter fitter = backdrop.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
    }

    private void BuildConfirmation()
    {
        _confirmation = Panel(_view, "Replacement confirmation", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0.83f));
        RectTransform panel = Panel(_confirmation, "Confirmation panel", new Vector2(0.24f, 0.25f), new Vector2(0.79f, 0.77f),
            new Color(0.13f, 0.09f, 0.065f, 1));
        panel.gameObject.AddComponent<Outline>().effectColor = Gold;
        Text title = Label(panel, "Confirm title", new Vector2(0.05f, 0.77f), new Vector2(0.95f, 0.95f), 24);
        title.text = "ПОДТВЕРДИТЬ ЗАМЕНУ";
        title.color = Gold;
        _confirmationText = Label(panel, "Replacement details", new Vector2(0.05f, 0.25f), new Vector2(0.95f, 0.76f), 17);
        Button cancel = Button(panel, "Cancel replacement", new Vector2(0.05f, 0.06f), new Vector2(0.47f, 0.21f), CancelSelection);
        Text cancelLabel = Label(cancel.transform, "Label", Vector2.zero, Vector2.one, 18);
        cancelLabel.text = "Отмена";
        cancelLabel.alignment = TextAnchor.MiddleCenter;
        Button confirm = Button(panel, "Confirm replacement", new Vector2(0.53f, 0.06f), new Vector2(0.95f, 0.21f), ConfirmSelection);
        _confirmLabel = Label(confirm.transform, "Label", Vector2.zero, Vector2.one, 18);
        _confirmLabel.color = Gold;
        _confirmLabel.alignment = TextAnchor.MiddleCenter;
        _confirmation.gameObject.SetActive(false);
    }

    private void BuildPages()
    {
        RectTransform craft = Rect(_view, "Craft page", new Vector2(0.025f, 0.17f), new Vector2(0.385f, 0.79f));
        _craftPage = craft.gameObject.AddComponent<CraftingPage>();
        _craftPage.Initialize(_run, _selection);
        _craftPage.Changed += Refresh;
        _craftPage.Crafted += slot => _presentation.PulseSlot(slot);
        RectTransform shop = Rect(_view, "Shop page", Vector2.zero, Vector2.one);
        _shopPage = shop.gameObject.AddComponent<ShopPage>();
        _shopPage.Initialize(_run, _selection);
        _shopPage.Changed += Refresh;
        shop.SetAsFirstSibling();
        _coins = Label(_view, "Intermission coins", new Vector2(0.73f, 0.89f), new Vector2(0.97f, 0.965f), 22);
        _coins.alignment = TextAnchor.MiddleRight;
        _coins.color = Gold;
        _nextWave = IntermissionWidgets.Button(_view, "Next wave", new Vector2(0.73f, 0.025f),
            new Vector2(0.97f, 0.085f), "Следующая волна", () => _run.ContinueAfterRewards());
    }

    public void ShowStage()
    {
        bool replay = !IsOpen;
        CurrentPage = _run.CurrentStage;
        _craftPage.ClearSelection();
        _shopPage.ClearSelection();
        _view.gameObject.SetActive(true);
        _view.SetAsLastSibling();
        _selection.Reset();
        _presentation.SetShopLayout(CurrentPage == IntermissionStage.Shop);
        _presentation.Open(replay);
        if (CurrentPage == IntermissionStage.Shop)
        {
            _shopPage.Open();
        }
    }

    public void SelectSlot(int slot)
    {
        if (!IsOpen || AwaitingConfirmation)
        {
            return;
        }
        if (CurrentPage == IntermissionStage.Craft && _craftPage.CapturesSlots)
        {
            _selection.FocusSlot(slot);
        }
        else if (CurrentPage != IntermissionStage.Shop || !_shopPage.SelectSlot(slot))
        {
            _selection.SelectSlot(slot);
        }
    }

    public void ClearSelection()
    {
        _craftPage.ClearSelection();
        _shopPage.ClearSelection();
        _selection.Reset();
    }

    public void CancelSelection()
    {
        ClearSelection();
    }

    public void ConfirmSelection()
    {
        if (CurrentPage == IntermissionStage.Shop)
        {
            _shopPage.Confirm();
        }
        else
        {
            _selection.Confirm();
        }
    }

    public void Close()
    {
        if (_view == null)
        {
            return;
        }
        if (IsOpen && CurrentPage == IntermissionStage.Shop)
        {
            _shopPage.Leave();
        }
        ClearSelection();
        HideTooltips();
        UpdateTriggerHighlights(CartridgeUiGlow.TriggerFadeSeconds);
        _view.gameObject.SetActive(false);
        _presentation.SetChestLayout(false);
        _presentation.gameObject.SetActive(false);
    }

    private void OnInventoryChanged(InventoryChange change)
    {
        if (IsOpen)
        {
            Refresh();
        }
    }

    private void HideTooltips()
    {
        _tooltips.HideAll();
        TooltipPresenter.For(_canvas).HideAll();
        _hoveredSlot = -1;
        _triggerTargets.Clear();
    }

    private void HoverSlot(int index, bool entered)
    {
        if (entered)
        {
            _hoveredSlot = index;
            _run.Drum.GetTriggerTargets(index, _triggerTargets);
        }
        else if (_hoveredSlot == index)
        {
            _hoveredSlot = -1;
            _triggerTargets.Clear();
        }
    }

    private void UpdateTriggerHighlights(float deltaTime)
    {
        for (int index = 0; index < _triggerHighlights.Length; index++)
        {
            CartridgeUiGlow.FadeTrigger(_triggerHighlights[index], _triggerTargets.Contains(index), deltaTime);
        }
    }

    private void Refresh()
    {
        if (_presentation == null || _shopPage == null || !IsOpen || _run.Offers == null)
        {
            return;
        }
        HideTooltips();
        bool rewards = CurrentPage == IntermissionStage.Rewards;
        _rewards.gameObject.SetActive(rewards);
        _craftPage.gameObject.SetActive(CurrentPage == IntermissionStage.Craft);
        bool shop = CurrentPage == IntermissionStage.Shop;
        _shopPage.gameObject.SetActive(shop);
        _heading.enabled = !shop;
        _clearSelection.gameObject.SetActive(!shop);
        _presentation.OffersVisible = rewards && !_run.RewardsComplete;
        bool chestLayout = rewards;
        _presentation.SetChestLayout(chestLayout);
        _chest.gameObject.SetActive(chestLayout);
        _bandolierTitle.enabled = !shop && !chestLayout;
        LayoutStageControls(chestLayout, shop);
        _presentation.RefreshItems();
        _coins.text = "Монеты: " + _run.Economy.Inventory.Coins;
        string title = CurrentPage switch
        {
            IntermissionStage.Craft => "КРАФТ",
            IntermissionStage.Shop => "МАГАЗИН",
            _ => "НАГРАДЫ"
        };
        _heading.text = "ВОЛНА " + _run.Round + " ПРОЙДЕНА  /  " + title;
        RefreshRewards();
        if (CurrentPage == IntermissionStage.Craft)
        {
            _craftPage.Refresh();
        }
        else if (CurrentPage == IntermissionStage.Shop)
        {
            _shopPage.Refresh();
        }
        _nextWave.interactable = _run.RewardsComplete && !AwaitingConfirmation;
        Text nextLabel = _nextWave.GetComponentInChildren<Text>();
        nextLabel.text = _run.HasNextStage ? "Следующий этап" : "Следующая волна";
        if (!_run.HasNextStage && _run.Round == GameScript.WaveCount)
        {
            nextLabel.text = "Завершить забег";
        }
        if (_run.UsesOverworld)
        {
            nextLabel.text = "На карту";
        }
        RefreshInstructions();
        RefreshConfirmation();
        RefreshLayout();
    }

    private void RefreshRewards()
    {
        _rewardsDone.gameObject.SetActive(_run.RewardsComplete);
        if (CurrentPage == IntermissionStage.Rewards && !_run.RewardsComplete)
        {
            string type = _run.ChoosingModule ? "МОДУЛЬ  2 / 2" : "ПАТРОН  1 / 2";
            _heading.text = "ВОЛНА " + _run.Round + " ПРОЙДЕНА  /  " + type;
        }
        for (int index = 0; index < 3; index++)
        {
            _offerPanels[index].gameObject.SetActive(!_run.RewardsComplete);
            if (_run.RewardsComplete)
            {
                continue;
            }
            AmmoItem item = _run.Offers[index];
            _offerLabels[index].text = _presentation.ChestLayout ? item.Name : item.Name + "\n" + AmmoItem.RarityName(item.Rarity) + "\n" + item.Properties.Description();
            _offerLabels[index].color = AmmoItem.RarityColor(item.Rarity);
            bool selected = _selection.Offer == index;
            _offerOutlines[index].enabled = selected && !_presentation.ChestLayout;
            _offerPanels[index].color = selected
                ? new Color(0.26f, 0.18f, 0.1f, 1) : new Color(0.13f, 0.095f, 0.07f, 1);
            if (_presentation.ChestLayout)
            {
                _offerPanels[index].color = Color.clear;
                _offerLabels[index].color = selected ? Gold : AmmoItem.RarityColor(item.Rarity);
            }
        }
    }

    private void LayoutStageControls(bool chestLayout, bool shop)
    {
        RectTransform clear = (RectTransform)_clearSelection.transform;
        if (chestLayout)
        {
            SetAnchors(_instructions.rectTransform, new Vector2(0.035f, 0.79f), new Vector2(0.26f, 0.89f));
            SetAnchors(clear, new Vector2(0.025f, 0.025f), new Vector2(0.16f, 0.085f));
        }
        else if (shop)
        {
            SetAnchors(_instructions.rectTransform, new Vector2(0.27f, 0.022f), new Vector2(0.72f, 0.082f));
        }
        else
        {
            SetAnchors(_instructions.rectTransform, new Vector2(0.41f, 0.065f), new Vector2(0.97f, 0.19f));
            SetAnchors(clear, new Vector2(0.025f, 0.07f), new Vector2(0.36f, 0.13f));
        }
    }

    private void RefreshInstructions()
    {
        if (_presentation.ChestLayout)
        {
            string instruction = _run.ChoosingModule
                ? "Выберите гнездо для нового модуля."
                : "Выберите гнездо для нового патрона.";
            _instructions.text = _selection.Offer >= 0 ? instruction : "";
            return;
        }

        if (CurrentPage == IntermissionStage.Craft)
        {
            _instructions.text = "Осколок → патрон или модуль → новое свойство.\nСнимите выбор, чтобы переставлять патроны.";
        }
        else if (CurrentPage == IntermissionStage.Shop)
        {
            _instructions.text = _shopPage.SelectedOffer != null
                ? "Выбери гнездо в патронташе."
                : "";
        }
        else if (_run.RewardsComplete)
        {
            _instructions.text = "Бесплатные награды получены.\nМожно переставить патроны или продолжить.";
        }
        else
        {
            _instructions.text = _selection.Offer >= 0
                ? "Выберите гнездо для нового предмета."
                : "Выберите бесплатную награду или переставьте патроны.";
        }
        if (!_run.RewardsComplete)
        {
            _instructions.text += "\nДля продолжения заберите патрон и модуль.";
        }
    }

    private void RefreshConfirmation()
    {
        _confirmation.gameObject.SetActive(AwaitingConfirmation);
        if (!AwaitingConfirmation)
        {
            return;
        }
        if (CurrentPage == IntermissionStage.Shop)
        {
            _confirmationText.text = _shopPage.ConfirmationText();
            _confirmLabel.text = "Купить и заменить";
        }
        else
        {
            AmmoItem old = _run.ChoosingModule ? _run.Drum.Sockets[_selection.Slot] : _run.Drum.Cartridges[_selection.Slot];
            AmmoItem replacement = _run.Offers[_selection.Offer];
            string oldName = old == null ? "Пустое гнездо модуля" : old.Name;
            _confirmationText.text = "Гнездо " + (_selection.Slot + 1) + "\nУбираем: " + oldName
                + "\nПолучаем: " + replacement.Name;
            _confirmLabel.text = "Заменить";
        }
        _confirmation.SetAsLastSibling();
    }

    private void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            CancelSelection();
        }
    }

    private void LateUpdate()
    {
        if (IsOpen)
        {
            UpdateTriggerHighlights(Time.unscaledDeltaTime);
        }
        RefreshLayout();
    }

    public void RefreshLayout()
    {
        if (!IsOpen)
        {
            return;
        }
        RectTransform canvasRect = (RectTransform)_canvas.transform;
        bool chestLayout = _presentation.ChestLayout;
        bool shop = CurrentPage == IntermissionStage.Shop;
        float slotHeight = chestLayout ? 0.30f : 0.62f;
        if (shop)
        {
            slotHeight = 0.28f;
        }
        RefreshOfferLayout(canvasRect.rect.size);
        for (int index = 0; index < 6; index++)
        {
            Vector2 viewport = _presentation.SlotViewportPosition(index);
            float x = (viewport.x - 0.5f) * canvasRect.rect.width;
            float centerY = chestLayout || shop ? viewport.y : 0.52f;
            _slots[index].anchoredPosition = new Vector2(x, canvasRect.rect.height * (centerY - 0.5f));
            float slotWidth = canvasRect.rect.width * 0.074f;
            if (chestLayout)
            {
                slotWidth = Mathf.Abs(_presentation.SlotViewportPosition(1).x
                    - _presentation.SlotViewportPosition(0).x) * canvasRect.rect.width * 0.94f;
            }
            _slots[index].sizeDelta = new Vector2(slotWidth, canvasRect.rect.height * slotHeight);
            RectTransform highlight = _triggerHighlights[index].rectTransform;
            highlight.sizeDelta = new Vector2(_slots[index].rect.width * 1.3f, canvasRect.rect.height * (chestLayout || shop ? 0.27f : 0.39f));
            highlight.anchoredPosition = new Vector2(0, (viewport.y - centerY) * canvasRect.rect.height);
        }
    }

    private void RefreshOfferLayout(Vector2 canvasSize)
    {
        if (CurrentPage != IntermissionStage.Rewards)
        {
            return;
        }

        bool chestLayout = _presentation.ChestLayout;
        if (chestLayout)
        {
            _chest.Draw(_presentation.RevealTime, canvasSize.y, canvasSize.x, _run.RewardsComplete);
        }
        if (_run.RewardsComplete)
        {
            return;
        }
        for (int index = 0; index < _offerButtons.Length; index++)
        {
            RectTransform button = (RectTransform)_offerButtons[index].transform;
            RectTransform label = _offerLabels[index].rectTransform;
            if (chestLayout)
            {
                float reveal = _presentation.OfferReveal(index);
                Vector2 center = _presentation.OfferViewportPosition(index);
                Vector2 halfSize = new Vector2(0.075f, 0.105f);
                SetAnchors(button, center - halfSize, center + halfSize);
                SetAnchors(label, new Vector2(-0.2f, 0.98f), new Vector2(1.2f, 1.22f));
                _offerLabels[index].alignment = TextAnchor.MiddleCenter;
                _offerGroups[index].alpha = Mathf.SmoothStep(0, 1, (reveal - 0.55f) / 0.45f);
                _offerGroups[index].blocksRaycasts = reveal >= 0.85f;
                _offerButtons[index].interactable = reveal >= 0.85f;
            }
            else
            {
                float bottom = 0.605f - index * 0.22f;
                SetAnchors(button, new Vector2(0.025f, bottom), new Vector2(0.36f, bottom + 0.195f));
                SetAnchors(label, new Vector2(0.43f, 0.07f), new Vector2(0.97f, 0.93f));
                _offerLabels[index].alignment = TextAnchor.UpperLeft;
                _offerGroups[index].alpha = 1;
                _offerGroups[index].blocksRaycasts = true;
                _offerButtons[index].interactable = true;
            }
        }
    }

    private static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        RectTransform rect = Rect(parent, name, min, max);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private Text Label(Transform parent, string name, Vector2 min, Vector2 max, int size)
    {
        Text text = Rect(parent, name, min, max).gameObject.AddComponent<Text>();
        text.font = _font;
        text.fontSize = size;
        text.color = new Color(0.94f, 0.89f, 0.79f);
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.gameObject.AddComponent<WavyUpgradeText>();
        return text;
    }

    private Button Button(Transform parent, string name, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = Panel(parent, name, min, max, new Color(0.19f, 0.14f, 0.1f, 1));
        Button button = rect.gameObject.AddComponent<Button>();
        button.onClick.AddListener(action);
        return button;
    }

    private void OnDestroy()
    {
        if (_run != null && _run.Economy != null)
        {
            _run.Economy.Inventory.Changed -= OnInventoryChanged;
        }
        if (_presentation != null)
        {
            Destroy(_presentation.gameObject);
        }
        if (_view != null)
        {
            Destroy(_view.gameObject);
        }
    }
}
