using System;
using System.Collections.Generic;
using GameEconomy;
using GameEconomy.Shards;
using UnityEngine;
using UnityEngine.UI;

public sealed class ShopPage : MonoBehaviour
{
    private sealed class ProductCard
    {
        public ShopOffer Offer;
        public Button Button;
        public Text Label;
        public Graphic Icon;
    }

    private RunDirector _run;
    private UpgradeSelection _selection;
    private IShopService _shop;
    private RectTransform _content;
    private Text _feedback;
    private Button _cartridgesTab;
    private Button _shardsTab;
    private Image _merchant;
    private readonly Sprite[] _breath = new Sprite[3];
    private AudioSource _voice;
    private AudioClip _chuckle;
    private AudioClip _sigh;
    private ShopProductKind _category;
    private bool _soldThisVisit;
    private readonly List<ProductCard> _cards = new List<ProductCard>();
    private readonly CartridgeIconCache _icons = new CartridgeIconCache();
    public IShopService Service => _shop;
    public ShopVisit Visit { get; private set; }
    public ShopOffer SelectedOffer { get; private set; }
    public bool AwaitingConfirmation { get; private set; }
    public event Action Changed;

    public void Initialize(RunDirector run, UpgradeSelection selection)
    {
        _run = run;
        _selection = selection;
        _shop = run.Shop;
        Image backdrop = IntermissionWidgets.Rect(transform, "Wagon backdrop", Vector2.zero, Vector2.one)
            .gameObject.AddComponent<Image>();
        backdrop.sprite = Resources.Load<Sprite>("Upgrades/WagonShop/Wagon");
        backdrop.raycastTarget = false;
        _merchant = IntermissionWidgets.Rect(transform, "Merchant", new Vector2(.21f, .565f), new Vector2(.48f, .925f))
            .gameObject.AddComponent<Image>();
        _merchant.raycastTarget = false;
        _merchant.preserveAspect = true;
        for (int i = 0; i < _breath.Length; i++)
        {
            _breath[i] = Resources.Load<Sprite>("Upgrades/WagonShop/Merchant" + i);
        }

        _merchant.sprite = _breath[0];
        _voice = _run.gameObject.AddComponent<AudioSource>();
        _voice.playOnAwake = false;
        _voice.ignoreListenerPause = true;
        _chuckle = Resources.Load<AudioClip>("Upgrades/WagonShop/Chuckle");
        _sigh = Resources.Load<AudioClip>("Upgrades/WagonShop/Sigh");

        _content = IntermissionWidgets.Rect(transform, "Wagon counter stock", new Vector2(.44f, .459f), new Vector2(.79f, .672f));
        _cartridgesTab = IntermissionWidgets.Button(transform, "Shop cartridges", new Vector2(.48f, .72f),
            new Vector2(.60f, .775f), "Патроны", () => ShowCategory(ShopProductKind.Cartridge));
        _shardsTab = IntermissionWidgets.Button(transform, "Shop shards", new Vector2(.61f, .72f),
            new Vector2(.73f, .775f), "Осколки", () => ShowCategory(ShopProductKind.Shard));
        _feedback = IntermissionWidgets.Label(transform, "Shop feedback", new Vector2(.38f, .39f), new Vector2(.80f, .448f), 18);
        _feedback.alignment = TextAnchor.MiddleCenter;
        _feedback.gameObject.AddComponent<Outline>().effectColor = Color.black;
    }

    private void Update()
    {
        float phase = Mathf.Repeat(Time.unscaledTime / 3.2f, 1);
        float breath = (1 - Mathf.Cos(phase * 2 * Mathf.PI)) * .5f;
        int frame = Mathf.Min(Mathf.FloorToInt(breath * _breath.Length), _breath.Length - 1);
        _merchant.sprite = _breath[frame];
        _merchant.rectTransform.localScale = new Vector3(1 + breath * .015f, 1 + breath * .027f, 1);
    }

    public void Open()
    {
        Visit = _shop.Open(_run.Round);
        _soldThisVisit = false;
        ShowCategory(ShopProductKind.Cartridge);
    }

    public void Leave()
    {
        if (!_soldThisVisit && _sigh != null)
        {
            _voice.PlayOneShot(_sigh, .36f);
        }
    }

    private void ShowCategory(ShopProductKind category)
    {
        if (AwaitingConfirmation)
        {
            return;
        }

        _category = category;
        ClearSelection();
        foreach (Transform child in _content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        _cards.Clear();
        _icons.Dispose();

        int count = 0;
        foreach (ShopOffer offer in Visit.Offers)
        {
            if (offer.Kind == category)
            {
                count++;
            }
        }

        var shardArt = Resources.Load<ShardDropSettings>(ShardDropSettings.ResourcePath);
        int stockIndex = 0;
        for (int i = 0; i < Visit.Offers.Count; i++)
        {
            ShopOffer offer = Visit.Offers[i];
            if (offer.Kind != category)
            {
                continue;
            }

            float width = 1f / count;
            float left = stockIndex++ * width;
            Button button = IntermissionWidgets.Button(_content, "Shop product " + i,
                new Vector2(left, 0), new Vector2(left + width, 1), "", () => SelectOffer(offer));
            button.transition = Selectable.Transition.None;
            var rect = (RectTransform)button.transform;
            Text label = button.GetComponentInChildren<Text>();
            label.rectTransform.anchorMin = new Vector2(.02f, .03f);
            label.rectTransform.anchorMax = new Vector2(.98f, .24f);
            label.fontSize = 17;
            label.gameObject.AddComponent<Outline>().effectColor = Color.black;

            RectTransform artwork = IntermissionWidgets.Rect(rect, "Product on counter",
                new Vector2(.15f, .27f), new Vector2(.85f, .95f));
            Graphic icon;
            if (offer.Kind == ShopProductKind.Cartridge)
            {
                AmmoItem preview = offer.Cartridge;
                RawImage image = artwork.gameObject.AddComponent<RawImage>();
                image.texture = _icons.Get(preview);
                artwork.localRotation = Quaternion.Euler(0, 0, (stockIndex - (count + 1) * .5f) * -38);
                icon = image;
                button.gameObject.AddComponent<TooltipTrigger>().Bind(() => AmmoTooltipContent.Create(preview));
            }
            else
            {
                Image image = artwork.gameObject.AddComponent<Image>();
                image.sprite = shardArt.GetIcon(offer.Shard.Kind);
                image.preserveAspect = true;
                icon = image;
                button.gameObject.AddComponent<TooltipTrigger>().Bind(() => CraftingPage.ShardTooltip(offer.Shard));
            }
            icon.raycastTarget = false;
            Shadow shadow = artwork.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.09f, .045f, .026f, .75f);
            shadow.effectDistance = new Vector2(4, -5);
            _cards.Add(new ProductCard { Offer = offer, Button = button, Label = label, Icon = icon });
        }
        IntermissionWidgets.Select(_cartridgesTab, _category == ShopProductKind.Cartridge);
        IntermissionWidgets.Select(_shardsTab, _category == ShopProductKind.Shard);
        Changed?.Invoke();
        Refresh();
    }

    public void SelectOffer(ShopOffer offer)
    {
        if (!_run.AwaitingReward || offer.Purchased || AwaitingConfirmation)
        {
            return;
        }
        _feedback.text = "";
        if (offer.Kind == ShopProductKind.Shard)
        {
            ShowPurchaseResult(_shop.TryPurchase(offer.Id));
            return;
        }
        SelectedOffer = ReferenceEquals(SelectedOffer, offer) ? null : offer;
        AwaitingConfirmation = SelectedOffer != null && _selection.Slot >= 0;
        GameAudio.Play(SoundCue.Select);
        Changed?.Invoke();
    }

    public bool SelectSlot(int slot)
    {
        if (SelectedOffer == null)
        {
            return false;
        }
        AwaitingConfirmation = true;
        _selection.FocusSlot(slot);
        return true;
    }

    public string ConfirmationText()
    {
        AmmoItem old = _run.Drum.Cartridges[_selection.Slot];
        return "Гнездо " + (_selection.Slot + 1) + "\nУбираем: " + old.Name
            + "\nПолучаем: " + SelectedOffer.Cartridge.Name + "\n\nЦена: " + SelectedOffer.Price + " монет";
    }

    public void Confirm()
    {
        if (!AwaitingConfirmation || SelectedOffer == null || !_run.AwaitingReward)
        {
            return;
        }
        ShopPurchaseResult result = _shop.TryPurchase(SelectedOffer.Id, _selection.Slot);
        AwaitingConfirmation = false;
        if (result.Succeeded)
        {
            SelectedOffer = null;
            _selection.Reset();
        }
        ShowPurchaseResult(result);
    }

    private void ShowPurchaseResult(ShopPurchaseResult result)
    {
        switch (result.Code)
        {
            case ShopPurchaseCode.Success: _feedback.text = "Куплено"; break;
            case ShopPurchaseCode.InsufficientCoins: _feedback.text = "Не хватает монет"; break;
            case ShopPurchaseCode.AlreadyPurchased: _feedback.text = "Уже продано"; break;
            case ShopPurchaseCode.InventoryFull: _feedback.text = "Нет места для осколков"; break;
            case ShopPurchaseCode.RunEnded: _feedback.text = "Забег завершён"; break;
            default: _feedback.text = "Выберите товар и гнездо ещё раз"; break;
        }
        _feedback.color = result.Succeeded ? IntermissionWidgets.Gold : new Color(1, 0.48f, 0.35f);
        if (result.Succeeded)
        {
            _soldThisVisit = true;
            if (_chuckle != null)
            {
                _voice.PlayOneShot(_chuckle, .62f);
            }
        }
        Changed?.Invoke();
    }

    public void ClearSelection()
    {
        SelectedOffer = null;
        AwaitingConfirmation = false;
        if (_feedback != null)
        {
            _feedback.text = "";
        }
    }

    public void Refresh()
    {
        foreach (ProductCard card in _cards)
        {
            ShopOffer offer = card.Offer;
            string price = offer.Price + " монет";
            if (offer.Kind == ShopProductKind.Shard)
            {
                price = $"{offer.Shard.Grade} · {price}";
                if (offer.Quantity > 1)
                {
                    price = $"×{offer.Quantity} · {price}";
                }
            }

            card.Label.text = offer.Purchased ? "Продано" : price;
            card.Label.color = offer.Kind == ShopProductKind.Cartridge && !offer.Purchased
                ? AmmoItem.RarityColor(offer.Cartridge.Rarity)
                : IntermissionWidgets.Paper;
            card.Button.interactable = !offer.Purchased;
            card.Button.GetComponent<Image>().color = ReferenceEquals(SelectedOffer, offer)
                ? new Color(.92f, .54f, .19f, .26f)
                : Color.clear;
            card.Icon.color = offer.Purchased ? new Color(1, 1, 1, .32f) : Color.white;
        }
    }

    private void OnDestroy()
    {
        _icons.Dispose();
    }
}
