using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// A real uGUI hierarchy, available in the inspector during Play Mode.
public class RunUI : MonoBehaviour
{
    public static RunUI Instance { get; private set; }
    RunDirector _run;
    Canvas _canvas;
    Font _font;
    RectTransform _root, _modal;
    Text _round, _note;
    private CombatCartridgeHud _cartridgeHud;
    private Text _heroHealth;
    private Text _coins;
    private BandolierUpgradeScreen _upgradeScreen;
    private OverworldMapView _overworld;
    private RectTransform _campfirePanel;
    internal OverworldRoute.Node SelectedRouteNode => _overworld.Selection;

    internal void InitializeOverworld(OverworldRoute route)
    {
        _overworld = new OverworldMapView(_canvas, route);
    }

    internal IEnumerator SelectRouteNode(IReadOnlyCollection<OverworldRoute.Node> available)
    {
        TooltipPresenter.For(_canvas).HideAll();
        _cartridgeHud.gameObject.SetActive(false);
        StaticShooterStage.Instance?.SetArenaCovered(true);
        string inventory = $"Здоровье {_run.PlayerHealth.Health:0} / {_run.PlayerHealth.MaximumHealth:0}   ·   Монеты {_run.Economy.Inventory.Coins}";
        yield return _overworld.Select(available, inventory);
        StaticShooterStage.Instance?.SetArenaCovered(false);
        _cartridgeHud.gameObject.SetActive(true);
    }

    internal void CompleteRouteNode(OverworldRoute.Node node)
    {
        _overworld.Complete(node);
    }

    internal IEnumerator VisitCampfire()
    {
        TooltipPresenter.For(_canvas).HideAll();
        _cartridgeHud.gameObject.SetActive(false);
        StaticShooterStage.Instance?.SetArenaCovered(true);

        _campfirePanel = PanelRect(_root, "Campfire screen", 0, 0, 0, 0, new Color32(29, 19, 24, 255));
        _campfirePanel.anchorMin = Vector2.zero;
        _campfirePanel.anchorMax = Vector2.one;
        IntermissionWidgets.Backdrop(_campfirePanel, "Chapel courtyard backdrop", "Upgrades/CampfireChapelBackdrop");
        RectTransform card = PanelRect(_campfirePanel, "Campfire", 0, 0, 708, 450, new Color32(38, 27, 33, 215));
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
        card.anchoredPosition = Vector2.zero;

        Image icon = Rect(card, "Fire", 322, 20, 64, 64).gameObject.AddComponent<Image>();
        icon.sprite = Resources.Load<Sprite>("Overworld/Campfire");
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        Text title = Label(card, "Title", 24, 88, 660, 34, 30);
        title.alignment = TextAnchor.MiddleCenter;
        title.text = "КОСТЁР";
        title.color = Gold;

        Text health = Label(card, "Health", 24, 124, 660, 28, 20);
        health.alignment = TextAnchor.MiddleCenter;
        health.text = CampfireHealthText();
        Text hint = Label(card, "Hint", 24, 152, 660, 28, 17);
        hint.alignment = TextAnchor.MiddleCenter;
        float missingHealth = _run.PlayerHealth.MaximumHealth - _run.PlayerHealth.Health;
        hint.text = missingHealth <= 0
            ? "Здоровье уже полное"
            : "Выбери патрон. Его заменит обычный.";

        int selected = -1;
        bool leave = false;
        Button confirm = MakeButton(card, "Confirm sacrifice", 90, 362, 252, 50, null);
        confirm.interactable = false;
        TextOf(confirm, "Пожертвовать", Gold);
        Button back = MakeButton(card, "Back to map", 366, 362, 252, 50, () => leave = true);
        TextOf(back, "На карту", Color.white);

        var slots = new List<Button>();
        for (int index = 0; index < _run.Drum.MaxBullets; index++)
        {
            int slot = index;
            AmmoItem cartridge = _run.Drum.Cartridges[slot];
            int capacity = _run.CampfireHealingCapacity(slot);
            float recovery = Mathf.Min(capacity, missingHealth);
            Button choice = MakeButton(card, $"Campfire slot {slot + 1}", 24 + slot % 3 * 222, 186 + slot / 3 * 74, 216, 66, () =>
            {
                selected = slot;
                confirm.interactable = true;
                TextOf(confirm, $"Пожертвовать · +{recovery:0.#} HP", Gold);
                foreach (Button button in slots)
                {
                    button.targetGraphic.color = button == slots[slot]
                        ? new Color32(117, 71, 42, 255)
                        : new Color(.15f, .2f, .28f);
                }
            });
            choice.interactable = missingHealth > 0;
            TextOf(choice, $"{slot + 1}. {cartridge.Name}\n+{capacity} HP", AmmoItem.RarityColor(cartridge.Rarity));
            choice.gameObject.AddComponent<TooltipTrigger>().Bind(() => AmmoTooltipContent.Create(_run.Drum.Cartridges[slot]));
            slots.Add(choice);
        }

        confirm.onClick.AddListener(() =>
        {
            if (!_run.TrySacrificeCartridge(selected))
            {
                return;
            }

            health.text = CampfireHealthText();
            hint.text = "Патрон заменён обычным";
            foreach (Button button in slots)
            {
                button.gameObject.SetActive(false);
            }
            confirm.gameObject.SetActive(false);
            TooltipPresenter.For(_canvas).HideAll();
        });

        yield return new WaitUntil(() => leave);
        TooltipPresenter.For(_canvas).HideAll();
        _campfirePanel.gameObject.SetActive(false);
        Destroy(_campfirePanel.gameObject);
        _campfirePanel = null;
        StaticShooterStage.Instance?.SetArenaCovered(false);
        _cartridgeHud.gameObject.SetActive(true);
    }

    private string CampfireHealthText()
    {
        return $"Здоровье {_run.PlayerHealth.Health:0.#} / {_run.PlayerHealth.MaximumHealth:0.#}";
    }

    public BandolierUpgradeScreen UpgradeScreen => _upgradeScreen;
    private readonly Dictionary<Enemy, Text> _labels = new Dictionary<Enemy, Text>();
    private readonly List<Enemy> _expiredLabels = new List<Enemy>();
    static Color Panel => new Color(.07f,.1f,.15f,.96f);
    static Color Gold => new Color(1,.74f,.38f);
    public void Initialize(RunDirector run)
    {
        Instance=this; _run=run; _font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go=new GameObject("Run interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        _canvas=go.GetComponent<Canvas>(); _canvas.renderMode=RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder=100;
        _root=go.GetComponent<RectTransform>();
        var scaler=go.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1280,720); scaler.matchWidthOrHeight=.5f;
        var top=PanelRect(_root,"Round status",20,16,1240,60,Panel);
        _round=Label(top,"Round",16,6,800,26,20); _note=Label(top,"Feedback",16,32,1200,22,14);
        _heroHealth = Label(top, "Hero health", 985, 6, 235, 26, 18);
        _heroHealth.alignment = TextAnchor.MiddleRight;
        _coins = Label(top, "Coins", 805, 6, 170, 26, 17);
        _coins.alignment = TextAnchor.MiddleRight;
        _coins.color = Gold;
        _cartridgeHud = CombatCartridgeHud.Create(run, _canvas);
        _upgradeScreen = gameObject.AddComponent<BandolierUpgradeScreen>();
        _upgradeScreen.Initialize(run, _canvas);
        _modal = PanelRect(_root, "Victory screen", 0, 0, 1280, 720, new Color(0.025f, 0.04f, 0.065f, 0.98f));
        _modal.gameObject.SetActive(false);
        Refresh();
    }
    RectTransform Rect(Transform parent,string name,float x,float y,float width,float height)
    {
        var go=new GameObject(name,typeof(RectTransform)); var r=go.GetComponent<RectTransform>(); r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=new Vector2(0,1); r.pivot=new Vector2(0,1); r.anchoredPosition=new Vector2(x,-y); r.sizeDelta=new Vector2(width,height); return r;
    }
    RectTransform PanelRect(Transform parent,string name,float x,float y,float w,float h,Color color)
    {
        var r=Rect(parent,name,x,y,w,h); var image=r.gameObject.AddComponent<Image>(); image.color=color; return r;
    }
    Text Label(Transform parent,string name,float x,float y,float w,float h,int size)
    {
        var r=Rect(parent,name,x,y,w,h); var t=r.gameObject.AddComponent<Text>(); t.font=_font; t.fontSize=size; t.color=new Color(.96f,.94f,.87f); t.raycastTarget=false;
        t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Truncate; return t;
    }
    Button MakeButton(Transform parent,string name,float x,float y,float w,float h,UnityEngine.Events.UnityAction action)
    {
        var r=PanelRect(parent,name,x,y,w,h,new Color(.15f,.2f,.28f));var b=r.gameObject.AddComponent<Button>();b.targetGraphic=r.GetComponent<Image>();
        if (action != null)
        {
            b.onClick.AddListener(action);
        }
        var t=Label(r,"Label",9,6,w-18,h-12,15);t.alignment=TextAnchor.MiddleCenter; return b;
    }
    void TextOf(Button b,string text,Color color) { var t=b.GetComponentInChildren<Text>();t.text=text;t.color=color; }
    public void ShowReward()
    {
        if (!_run.AwaitingReward)
        {
            return;
        }
        TooltipPresenter.For(_canvas).HideAll();
        _cartridgeHud.gameObject.SetActive(false);
        _upgradeScreen.ShowStage();
        StaticShooterStage.Instance?.SetArenaCovered(true);
    }

    public void HideReward()
    {
        TooltipPresenter.For(_canvas).HideAll();
        _upgradeScreen.Close();
        StaticShooterStage.Instance?.SetArenaCovered(false);
        _cartridgeHud.gameObject.SetActive(true);
        Refresh();
    }

    public void ShowVictory()
    {
        _cartridgeHud.gameObject.SetActive(false);
        _modal.gameObject.SetActive(true);
        foreach (Transform child in _modal)
        {
            child.gameObject.SetActive(false);
        }
        Text title = Label(_modal, "Victory", 140, 180, 1000, 160, 42);
        title.alignment = TextAnchor.MiddleCenter;
        title.text = "ПОБЕДА";
        title.color = Gold;
        Text details = Label(_modal, "Statistics", 140, 350, 1000, 70, 22);
        details.alignment = TextAnchor.MiddleCenter;
        int shards = _run.Economy.Inventory.GetShardSnapshot().Values.Sum();
        details.text = "Монеты: " + _run.Economy.Inventory.Coins + " · Осколки: " + shards
            + "\nВсего выстрелов: " + _run.Shooter.CompletedShots;
        Button restart = MakeButton(_modal, "Restart", 440, 470, 400, 65, () =>
        {
            RunDirector.RestartCurrentScene();
        });
        TextOf(restart, "Новый забег · R", Gold);
    }
    public void ShowDefeat()
    {
        _overworld?.Hide();
        if (_campfirePanel != null)
        {
            Destroy(_campfirePanel.gameObject);
        }
        _upgradeScreen.Close();
        StaticShooterStage.Instance?.SetArenaCovered(false);
        TooltipPresenter.For(_canvas).HideAll();
        _cartridgeHud.gameObject.SetActive(false);
        _modal.gameObject.SetActive(true);
        foreach (Transform child in _modal)
        {
            child.gameObject.SetActive(false);
        }

        Text title = Label(_modal, "Defeat", 140, 200, 1000, 130, 42);
        title.text = "ПОРАЖЕНИЕ\nГерой пал";
        title.alignment = TextAnchor.MiddleCenter;
        title.color = new Color(1, 0.48f, 0.38f);
        Button restart = MakeButton(_modal, "Restart after defeat", 440, 430, 400, 65, () =>
        {
            RunDirector.RestartCurrentScene();
        });
        TextOf(restart, "Новый забег · R", Gold);
    }

    public void Note(string text) { if(_note!=null) _note.text=text; }
    void Update() { if(_run!=null) Refresh(); }
    void Refresh()
    {
        _coins.text = "Монеты: " + _run.Economy.Inventory.Coins;
        if (_run.PlayerHealth != null)
        {
            _heroHealth.text = "Здоровье " + _run.PlayerHealth.Health.ToString("0") + " / " + _run.PlayerHealth.MaximumHealth.ToString("0");
            _heroHealth.color = _run.PlayerHealth.Health <= 30 ? new Color(1, 0.4f, 0.3f) : Color.white;
        }
        if (_run.Victory)
        {
            _round.text = "Победа";
        }
        else if (_run.Defeated)
        {
            _round.text = "Поражение";
        }
        else if (_run.Phase == RunPhase.CollectingLoot)
        {
            _round.text = "Волна " + _run.Round + " пройдена · собираем добычу";
        }
        else if (_run.AwaitingReward)
        {
            _round.text = "Между волнами · бой на паузе";
        }
        else
        {
            _round.text = "Волна " + _run.Round + " / " + GameScript.WaveCount
                + " · группа " + _run.Pack + " / " + _run.PackCount
                + " · врагов " + G.Enemies.Count;
            if (_run.Drum.IsReloading)
            {
                _round.text += " · ПЕРЕЗАРЯДКА";
            }
        }
        ReturnExpiredLabels();
        foreach(var enemy in G.Enemies)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.HasTakenDamage)
            {
                continue;
            }
            string status = enemy.StatusSummary;
            if (!_labels.TryGetValue(enemy, out Text label))
            {
                if (string.IsNullOrEmpty(status))
                {
                    continue;
                }
                label = GameplayPool.RentView("Enemy status label", CreateEnemyLabel, _root);
                label.alignment = TextAnchor.MiddleCenter;
                _labels[enemy] = label;
                label.transform.SetAsFirstSibling();
            }
            Vector3 screen=Camera.main.WorldToScreenPoint(enemy.AimPosition + Vector3.up * (StaticShooterStage.Instance != null ? 1.8f * enemy.transform.localScale.y : 0.8f));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root,screen,null,out var local);
            var r=label.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=local;
            label.text = status;
        }
    }
    private void ReturnExpiredLabels()
    {
        foreach (Enemy enemy in _labels.Keys)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.HasTakenDamage)
            {
                _expiredLabels.Add(enemy);
            }
        }
        foreach (Enemy enemy in _expiredLabels)
        {
            Text label = _labels[enemy];
            if (label != null)
            {
                GameplayPool.Release(label.gameObject);
            }
            _labels.Remove(enemy);
        }
        _expiredLabels.Clear();
    }

    private Text CreateEnemyLabel(Transform storage)
    {
        return Label(storage, "Enemy status", 0, 0, 240, 42, 12);
    }

    private Text CreateDamageLabel(Transform storage)
    {
        return Label(storage, "Hit damage", 0, 0, 140, 44, 30);
    }

    public void Damage(Vector3 world,float amount,Color color) { StartCoroutine(FloatDamage(world,amount,color)); }
    IEnumerator FloatDamage(Vector3 world,float amount,Color color)
    {
        var text=GameplayPool.RentView("Hit damage label", CreateDamageLabel, _root);text.transform.SetAsFirstSibling();text.alignment=TextAnchor.MiddleCenter;text.text="−"+amount.ToString("0.#");text.color=color;
        var r=text.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_root,Camera.main.WorldToScreenPoint(world),null,out var local);
        float start=Time.time;while(Time.time-start<.55f) {float t=Time.time-start;r.anchoredPosition=local+Vector2.up*(20+t*65);text.color=new Color(color.r,color.g,color.b,1-t/.55f);yield return null;}
        GameplayPool.Release(text.gameObject);
    }
    void OnDestroy() { if(_canvas!=null) Destroy(_canvas.gameObject);if(Instance==this) Instance=null; }
}
