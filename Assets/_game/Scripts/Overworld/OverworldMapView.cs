using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class OverworldMapView
{
    private static readonly Color Ink = new Color32(32, 19, 25, 255);
    private static readonly Color Gold = new Color32(255, 213, 139, 255);
    private static readonly Color TrailIvory = new Color32(255, 239, 211, 255);
    private static readonly Color TrailGold = new Color32(255, 197, 78, 255);
    private static readonly Color Completed = new Color32(157, 145, 130, 255);
    private static readonly Color Locked = new Color32(131, 109, 105, 255);
    private readonly RectTransform _cover;
    private readonly RectTransform _map;
    private readonly RectTransform _hero;
    private readonly RectTransform _weed;
    private readonly RectTransform[] _dust = new RectTransform[18];
    private readonly Text _caption;
    private readonly Text _inventory;
    private readonly AudioSource _steps;
    private readonly Dictionary<OverworldRoute.Node, Button> _buttons = new Dictionary<OverworldRoute.Node, Button>();
    private readonly Dictionary<OverworldRoute.Node, List<Image>> _outgoing = new Dictionary<OverworldRoute.Node, List<Image>>();
    private readonly Dictionary<OverworldRoute.Node, Image> _completionMarks = new Dictionary<OverworldRoute.Node, Image>();
    private readonly int _lastColumn;
    private OverworldRoute.Node _lastStop;
    private OverworldRoute.Node _selection;
    private bool _walking;

    public OverworldMapView(Canvas canvas, OverworldRoute route)
    {
        _lastColumn = route.LastColumn;
        _cover = Rect(canvas.transform, "Overworld", Vector2.zero, Vector2.zero);
        _cover.anchorMin = Vector2.zero;
        _cover.anchorMax = Vector2.one;
        _cover.gameObject.AddComponent<Image>().color = Ink;
        _map = Rect(_cover, "Map", Vector2.zero, new Vector2(1280, 720));
        SpriteImage(_map, "Canyon", "Canyon", Vector2.zero, _map.sizeDelta);
        _weed = SpriteImage(_map, "Tumbleweed", "Tumbleweed", Vector2.zero, new Vector2(43, 43)).rectTransform;
        for (int i = 0; i < _dust.Length; i++)
        {
            _dust[i] = Rect(_map, "Dust", Vector2.zero, new Vector2(3, 2));
            Image particle = _dust[i].gameObject.AddComponent<Image>();
            particle.color = new Color32(246, 180, 118, 120);
            particle.raycastTarget = false;
        }
        foreach (OverworldRoute.Node node in route.Nodes)
        {
            DrawLinks(node);
        }
        foreach (OverworldRoute.Node node in route.Nodes)
        {
            DrawNode(node);
        }

        _hero = SpriteImage(_map, "Gunslinger", "Gunslinger", Position(route.First) + new Vector2(-32, 48), new Vector2(74, 84)).rectTransform;
        _steps = _hero.gameObject.AddComponent<AudioSource>();
        _steps.clip = Resources.Load<AudioClip>("Overworld/Step");
        _steps.volume = 0.21f;
        _steps.playOnAwake = false;
        _steps.ignoreListenerPause = true;

        MakeLabel("Title", "ДОРОГА К ЗАКАТУ", new Vector2(0, 300), 36);
        _caption = MakeLabel("Destination", "", new Vector2(0, -288), 28);
        _inventory = MakeLabel("Run supplies", "", new Vector2(0, -326), 21);
        Hide();
    }

    public IEnumerator Select(IReadOnlyCollection<OverworldRoute.Node> available, string inventory)
    {
        _inventory.text = inventory;
        _selection = null;
        _walking = false;
        _cover.SetAsLastSibling();
        _cover.gameObject.SetActive(true);
        var destinations = new HashSet<OverworldRoute.Node>(available);
        foreach (KeyValuePair<OverworldRoute.Node, Button> entry in _buttons)
        {
            bool open = destinations.Contains(entry.Key);
            entry.Value.interactable = open;
            Color inactive = _completionMarks[entry.Key].enabled ? Completed : Locked;
            entry.Value.targetGraphic.color = open ? Gold : inactive;
        }
        foreach (KeyValuePair<OverworldRoute.Node, List<Image>> entry in _outgoing)
        {
            Color color = entry.Key == _lastStop ? TrailGold : TrailIvory;
            foreach (Image dash in entry.Value)
            {
                dash.color = color;
            }
        }

        _caption.text = "Выбери следующий узел";
        while (_selection == null)
        {
            AnimateLandscape();
            yield return null;
        }

        _walking = true;
        Vector2 start = _hero.anchoredPosition;
        Vector2 end = Position(_selection) + Vector2.up * 48;
        float duration = Mathf.Clamp(Vector2.Distance(start, end) / 235, .38f, 1.15f);
        float nextStep = 0;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.SmoothStep(0, 1, elapsed / duration);
            float gait = elapsed * 18;
            _hero.anchoredPosition = Vector2.Lerp(start, end, progress) + Vector2.up * (Mathf.Abs(Mathf.Sin(gait)) * 7);
            _hero.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(gait) * 9);
            if (elapsed >= nextStep)
            {
                _steps.pitch = 1 + Mathf.Sin(gait) * .1f;
                _steps.Play();
                nextStep += .18f;
            }
            AnimateLandscape();
            yield return null;
        }

        _hero.anchoredPosition = end;
        _hero.localRotation = Quaternion.identity;

        _lastStop = _selection;
        Hide();
    }

    public OverworldRoute.Node Selection => _selection;

    public void Complete(OverworldRoute.Node node)
    {
        _completionMarks[node].enabled = true;
    }

    public void Hide()
    {
        _cover.gameObject.SetActive(false);
    }

    private Vector2 Position(OverworldRoute.Node node)
    {
        float progress = node.Column / (float)Mathf.Max(1, _lastColumn);
        return new Vector2(Mathf.Lerp(-565, 565, progress), Mathf.Sin(progress * 10) * 46 + node.Lane * 115 - 26);
    }

    private void DrawLinks(OverworldRoute.Node node)
    {
        var dashes = new List<Image>();
        _outgoing.Add(node, dashes);
        foreach (OverworldRoute.Node next in node.Next)
        {
            Vector2 start = Position(node);
            Vector2 delta = Position(next) - start;
            Vector2 direction = delta.normalized;
            float rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            for (float distance = 25; distance < delta.magnitude - 23; distance += 14)
            {
                RectTransform position = Rect(_map, "Trail dash outline", start + direction * distance, new Vector2(12, 8));
                position.localRotation = Quaternion.Euler(0, 0, rotation);
                Image outline = position.gameObject.AddComponent<Image>();
                outline.color = Ink;
                outline.raycastTarget = false;

                RectTransform fill = Rect(position, "Trail dash", Vector2.zero, new Vector2(8, 4));
                Image dash = fill.gameObject.AddComponent<Image>();
                dash.raycastTarget = false;
                dashes.Add(dash);
            }
        }
    }

    private void DrawNode(OverworldRoute.Node node)
    {
        string icon = node.Activity.ToString();
        float size = node.Activity == RouteActivity.Boss ? 65 : 52;
        Image image = SpriteImage(_map, Describe(node), icon, Position(node), Vector2.one * size);
        image.raycastTarget = true;
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() =>
        {
            if (!button.interactable || _walking || _selection != null)
            {
                return;
            }
            _selection = node;
            _caption.text = Describe(node);
        });

        var hover = image.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var enter = new UnityEngine.EventSystems.EventTrigger.Entry
        {
            eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter
        };
        enter.callback.AddListener(_ =>
        {
            if (!_walking && _selection == null)
            {
                _caption.text = Describe(node);
            }
        });
        hover.triggers.Add(enter);
        _buttons.Add(node, button);
        Image mark = SpriteImage(image.transform, "Completed", "Completed",
            new Vector2(size * .39f, size * .39f), new Vector2(18, 18));
        mark.enabled = false;
        _completionMarks.Add(node, mark);
    }

    private static string Describe(OverworldRoute.Node node)
    {
        switch (node.Activity)
        {
            case RouteActivity.Campfire: return "Костёр";
            case RouteActivity.Rewards: return "Патроны и модули";
            case RouteActivity.Shop: return "Магазин";
            case RouteActivity.Craft: return "Мастерская";
            case RouteActivity.Boss: return "Босс";
            case RouteActivity.FastBattle: return node.OptionalBattle ? "Засада · дополнительная добыча" : "Засада · быстрые враги";
            case RouteActivity.EliteBattle: return node.OptionalBattle ? "Элита · дополнительная добыча" : "Бой с элитой";
            default: return "Бой · волна " + node.Wave;
        }
    }

    private void AnimateLandscape()
    {
        Rect bounds = _cover.rect;
        _map.localScale = Vector3.one * Mathf.Min(bounds.width / 1280, bounds.height / 720);
        float time = Time.unscaledTime;
        float sweep = Mathf.Repeat(time * 73, 1390) - 695;
        _weed.anchoredPosition = new Vector2(sweep, -201 + Mathf.Abs(Mathf.Sin(time * 5)) * 12);
        _weed.localRotation = Quaternion.Euler(0, 0, time * -135);
        for (int i = 0; i < _dust.Length; i++)
        {
            float x = Mathf.Repeat(i * 181 + time * (14 + i % 4 * 5), 1280) - 640;
            float y = i * 95 % 390 - 190 + Mathf.Sin(time + i) * 9;
            _dust[i].anchoredPosition = new Vector2(x, y);
        }
    }

    private Text MakeLabel(string name, string content, Vector2 position, int size)
    {
        RectTransform label = Rect(_map, name, position, new Vector2(890, 64));
        Text text = label.gameObject.AddComponent<Text>();
        text.font = Resources.Load<Font>("Fonts/m6x11cyrillic");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Gold;
        text.text = content;
        text.raycastTarget = false;
        Outline outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(2, -2);
        return text;
    }

    private static Image SpriteImage(Transform parent, string name, string resource, Vector2 position, Vector2 size)
    {
        RectTransform rect = Rect(parent, name, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("Overworld/" + resource);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }
}
