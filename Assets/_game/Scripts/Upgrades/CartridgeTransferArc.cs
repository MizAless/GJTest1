using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

internal static class CartridgeTransferArc
{
    private const int TailLength = 6;
    private const float TravelTime = 0.38f;

    public static void Play(RectTransform parent, RectTransform source, RectTransform target,
        Color color, float delay, object owner, Action onLaunch, Action onArrival)
    {
        RectTransform root = new GameObject("Trigger transfer", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.anchorMin = root.anchorMax = parent.pivot;
        root.anchoredPosition = Vector2.zero;
        RawImage[] tail = new RawImage[TailLength];
        for (int index = TailLength - 1; index >= 0; index--)
        {
            tail[index] = CartridgeUiGlow.Add(root, "Comet trail");
        }

        RawImage halo = CartridgeUiGlow.Add(root, "Comet glow");
        RawImage core = CartridgeUiGlow.Add(root, "Comet core");
        Image glint = new GameObject("Comet glint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        glint.rectTransform.SetParent(root, false);
        glint.rectTransform.sizeDelta = Vector2.one * 3.8f;
        glint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        glint.color = Color.Lerp(color, Color.white, 0.9f);
        glint.raycastTarget = false;
        root.gameObject.SetActive(false);

        DOVirtual.Float(0, 1, TravelTime, progress => Draw(progress, source, target, root, halo, core, glint, tail, color))
            .SetEase(Ease.Linear)
            .SetDelay(delay)
            .SetUpdate(true)
            .SetTarget(owner)
            .OnStart(() =>
            {
                root.gameObject.SetActive(true);
                onLaunch();
            })
            .OnComplete(() => onArrival())
            .OnKill(() =>
            {
                if (root != null)
                {
                    root.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(root.gameObject);
                }
            });
    }

    private static void Draw(float progress, RectTransform source, RectTransform target,
        RectTransform root, RawImage halo, RawImage core, Image glint, RawImage[] tail, Color color)
    {
        Vector2 start = root.InverseTransformPoint(source.TransformPoint(source.rect.center));
        Vector2 end = root.InverseTransformPoint(target.TransformPoint(target.rect.center));
        float height = Mathf.Clamp(30f + Mathf.Abs(end.x - start.x) * 0.15f, 32f, 78f);
        Vector2 position = PointOnArc(start, end, height, progress);
        glint.rectTransform.anchoredPosition = position;
        Place(halo, position, 33f, color, 0.95f);
        Place(core, position, 17f, Color.Lerp(color, Color.white, 0.8f), 1f);
        for (int index = 0; index < tail.Length; index++)
        {
            float time = progress - (index + 1) * 0.027f;
            float weight = 1f - (float)index / tail.Length;
            Vector2 trailPosition = PointOnArc(start, end, height, Mathf.Max(0f, time));
            Place(tail[index], trailPosition, 9f + 13f * weight, color, time >= 0f ? weight * 0.72f : 0f);
        }
    }

    private static Vector2 PointOnArc(Vector2 start, Vector2 end, float height, float progress)
    {
        return Vector2.Lerp(start, end, progress) + Vector2.up * (4f * height * progress * (1f - progress));
    }

    private static void Place(RawImage image, Vector2 position, float size, Color color, float alpha)
    {
        image.rectTransform.anchoredPosition = position;
        image.rectTransform.sizeDelta = Vector2.one * size;
        color.a = alpha;
        image.color = color;
    }
}
