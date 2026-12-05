using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

internal static class CartridgeEjection
{
    // The icon texture has transparent padding around the cartridge mesh.
    private const float VisibleHeightFraction = 0.68f;
    private const float VisibleWidthFraction = 0.22f;
    private const float GravityPerHeight = 25f;

    // UI variation uses its own random stream so shots do not affect item or loot rolls.
    private static readonly System.Random Random = new System.Random();

    public static void Play(RectTransform layer, RectTransform canvas, RawImage source, object owner)
    {
        RawImage image = GameplayPool.RentView(typeof(CartridgeEjection), CreateImage, layer);
        RectTransform visual = image.rectTransform;
        visual.SetAsLastSibling();
        visual.anchorMin = visual.anchorMax = layer.pivot;
        RectTransform origin = source.rectTransform;
        Vector2 start = layer.InverseTransformPoint(origin.TransformPoint(origin.rect.center));
        Quaternion startRotation = Quaternion.Inverse(layer.rotation) * origin.rotation;
        Vector2 size = Vector2.Scale(origin.rect.size, RelativeScale(origin, layer));
        visual.sizeDelta = size;
        visual.anchoredPosition = start;
        visual.localRotation = startRotation;
        image.texture = source.texture;
        image.uvRect = source.uvRect;
        image.color = Color.white;
        image.raycastTarget = false;

        float visibleHeight = size.y * VisibleHeightFraction;
        float visibleWidth = size.x * VisibleWidthFraction;
        float gravity = visibleHeight * GravityPerHeight;
        float apex = visibleHeight * Range(0.3f, 0.85f);
        float upSpeed = Mathf.Sqrt(2f * gravity * apex);
        float canvasBottom = layer.InverseTransformPoint(canvas.TransformPoint(new Vector3(0, canvas.rect.yMin, 0))).y;
        float exitY = canvasBottom - size.magnitude * 0.5f;
        float fallDistance = Mathf.Max(0f, start.y - exitY);
        float duration = (upSpeed + Mathf.Sqrt(upSpeed * upSpeed + 2f * gravity * fallDistance)) / gravity;
        float horizontalSpeed = SignedRange(0.65f, 1.9f) * visibleWidth / duration;

        bool strongTumble = Random.NextDouble() < 0.12;
        float roll = strongTumble ? SignedRange(285f, 430f) : SignedRange(40f, 125f);
        Vector3 spin = new Vector3(SignedRange(4f, 13f), 0f, roll);

        DOVirtual.Float(0f, duration, duration, time =>
            {
                float y = upSpeed * time - 0.5f * gravity * time * time;
                visual.anchoredPosition = start + new Vector2(horizontalSpeed * time, y);
                visual.localRotation = startRotation * Quaternion.Euler(spin * (time / duration));
            })
            .SetEase(Ease.Linear)
            .SetTarget(owner)
            .OnKill(() =>
            {
                if (image != null)
                {
                    image.texture = null;
                    GameplayPool.Release(image.gameObject);
                }
            });
    }

    private static RawImage CreateImage(Transform storage)
    {
        var root = new GameObject("Ejected cartridge", typeof(RectTransform), typeof(RawImage));
        root.transform.SetParent(storage, false);
        return root.GetComponent<RawImage>();
    }

    private static Vector2 RelativeScale(RectTransform origin, RectTransform layer)
    {
        Vector3 originScale = origin.lossyScale;
        Vector3 layerScale = layer.lossyScale;
        return new Vector2(Mathf.Abs(originScale.x / layerScale.x), Mathf.Abs(originScale.y / layerScale.y));
    }

    private static float SignedRange(float min, float max)
    {
        float sign = Random.Next(2) == 0 ? -1f : 1f;
        return sign * Range(min, max);
    }

    private static float Range(float min, float max)
    {
        return Mathf.Lerp(min, max, (float)Random.NextDouble());
    }
}
