using UnityEngine;
using UnityEngine.UI;

internal sealed class RewardChestView : MonoBehaviour
{
    private const int SparkCount = 18;
    private readonly Image[] _sparks = new Image[SparkCount];
    private Image _base;
    private Image _lid;
    private RawImage _light;
    private RectTransform _root;

    public void Initialize()
    {
        _root = (RectTransform)transform;
        _lid = AddImage("Chest lid", "RewardChestLid");
        _base = AddImage("Chest base", "RewardChestBase");
        _light = CartridgeUiGlow.Add(transform, "Chest light");
        for (int index = 0; index < _sparks.Length; index++)
        {
            _sparks[index] = AddImage("Gold spark " + index, null);
        }
    }

    public void Draw(float elapsed, float height, float width, bool empty)
    {
        float open = empty ? 1f : Mathf.Clamp01((elapsed - 0.09f) / 0.27f);
        float swing = Mathf.SmoothStep(0f, 1f, open) + Mathf.Sin(open * Mathf.PI) * 0.13f;
        float chestWidth = Mathf.Min(height * 0.33f, width * 0.43f);
        float light = Mathf.SmoothStep(0, 1, open);
        float flash = light * Mathf.Exp(-Mathf.Max(0, elapsed - 0.26f) * 4f);

        _base.rectTransform.sizeDelta = SpriteSize(_base, chestWidth);
        float baseHeight = _base.rectTransform.sizeDelta.y;
        _base.rectTransform.anchoredPosition = Vector2.down * (baseHeight * 0.35f);

        _lid.rectTransform.sizeDelta = SpriteSize(_lid, chestWidth);
        float lidHeight = _lid.rectTransform.sizeDelta.y;
        _lid.rectTransform.anchoredPosition = new Vector2(0, lidHeight * (0.15f + swing * 0.20f));
        int lidLayer = open < 0.28f ? 1 : 0;
        if (_lid.transform.GetSiblingIndex() != lidLayer)
        {
            _lid.transform.SetSiblingIndex(lidLayer);
        }
        _lid.rectTransform.localScale = new Vector3(1, Mathf.Lerp(0.84f, 0.54f, swing), 1);
        _lid.color = Color.Lerp(Color.white, new Color(0.74f, 0.61f, 0.48f), light * 0.55f);

        _light.rectTransform.sizeDelta = new Vector2(chestWidth * 1.8f, height * 0.38f);
        _light.rectTransform.anchoredPosition = Vector2.up * height * 0.037f;
        _light.color = new Color(1f, 0.66f, 0.25f, empty ? 0f : light * 0.35f + flash * 0.45f);
        DrawSparks(empty ? 2f : elapsed, height);
    }

    private void DrawSparks(float elapsed, float height)
    {
        for (int index = 0; index < _sparks.Length; index++)
        {
            Image spark = _sparks[index];
            float age = elapsed - 0.24f - index * 0.012f;
            float life = 0.51f + (index % 5) * 0.12f;
            float progress = Mathf.Clamp01(age / life);
            float travel = 1 - Mathf.Pow(1 - progress, 2);
            float spread = (index * 7 % SparkCount) / (float)(SparkCount - 1) * 2 - 1;
            float vertical = (0.15f + (index % 4) * 0.035f) * travel - 0.05f * progress * progress;
            float size = height * (index % 3 == 0 ? 0.0075f : 0.0045f);
            spark.rectTransform.sizeDelta = new Vector2(size, size);
            spark.rectTransform.anchoredPosition = new Vector2(spread * 0.28f * travel, vertical) * height;
            spark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f + progress * spread * 80f);
            float alpha = Mathf.SmoothStep(0, 1, progress * 12f) * (1f - progress);
            spark.color = new Color(1f, 0.76f, 0.38f, alpha);
        }
    }

    private Image AddImage(string objectName, string resource)
    {
        Image image = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(_root, false);
        image.raycastTarget = false;
        if (resource != null)
        {
            image.sprite = Resources.Load<Sprite>("Upgrades/" + resource);
        }
        return image;
    }

    private static Vector2 SpriteSize(Image image, float width)
    {
        if (image.sprite == null)
        {
            return Vector2.zero;
        }
        Rect pixels = image.sprite.rect;
        return new Vector2(width, width * pixels.height / pixels.width);
    }
}
