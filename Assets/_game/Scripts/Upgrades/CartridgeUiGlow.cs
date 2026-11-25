using UnityEngine;
using UnityEngine.UI;

internal static class CartridgeUiGlow
{
    public static readonly Color TriggerColor = new Color(0.44f, 1f, 0.83f);
    public const float TriggerFadeSeconds = 0.16f;
    private const float TriggerAlpha = 0.15f;
    private static Texture2D _texture;

    public static void FadeTrigger(RawImage glow, bool visible, float deltaTime)
    {
        Color color = TriggerColor;
        float target = visible ? TriggerAlpha : 0f;
        color.a = Mathf.MoveTowards(glow.color.a, target, TriggerAlpha * deltaTime / TriggerFadeSeconds);
        glow.color = color;
        glow.enabled = color.a > 0f;
    }

    public static RawImage Add(Transform parent, string name)
    {
        RawImage glow = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        glow.rectTransform.SetParent(parent, false);
        glow.texture = Mask();
        glow.raycastTarget = false;
        return glow;
    }

    private static Texture2D Mask()
    {
        if (_texture != null)
        {
            return _texture;
        }

        const int resolution = 64;
        _texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
        {
            name = "Cartridge UI soft light",
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] pixels = new Color32[resolution * resolution];
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f) / resolution * 2f - Vector2.one;
                float falloff = Mathf.Clamp01(1f - point.magnitude);
                byte alpha = (byte)Mathf.RoundToInt(255f * falloff * falloff);
                pixels[y * resolution + x] = new Color32(255, 255, 255, alpha);
            }
        }

        _texture.SetPixels32(pixels);
        _texture.Apply(false, true);
        return _texture;
    }
}
