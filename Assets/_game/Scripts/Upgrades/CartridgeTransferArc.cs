using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

internal static class CartridgeTransferArc
{
    private const int TailLength = 6;

    public static void Play(RectTransform parent, RectTransform source, RectTransform target,
        Color color, float duration, bool unscaledTime, object owner, Action onLaunch, Action onArrival)
    {
        ArcView view = GameplayPool.RentView(typeof(CartridgeTransferArc), CreateView, parent);
        RectTransform root = (RectTransform)view.transform;
        root.SetAsLastSibling();
        root.anchorMin = root.anchorMax = parent.pivot;
        root.anchoredPosition = Vector2.zero;
        view.Glint.color = Color.Lerp(color, Color.white, 0.9f);
        root.gameObject.SetActive(false);

        DOVirtual.Float(0, 1, duration, progress => Draw(progress, source, target, root, view.Halo, view.Core, view.Glint, view.Tail, color))
            .SetEase(Ease.Linear)
            .SetUpdate(unscaledTime)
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
                    GameplayPool.Release(root.gameObject);
                }
            });
    }

    private static ArcView CreateView(Transform storage)
    {
        var root = new GameObject("Trigger transfer", typeof(RectTransform), typeof(ArcView));
        root.transform.SetParent(storage, false);
        ArcView view = root.GetComponent<ArcView>();
        for (int index = TailLength - 1; index >= 0; index--)
        {
            view.Tail[index] = CartridgeUiGlow.Add((RectTransform)root.transform, "Comet trail");
        }
        view.Halo = CartridgeUiGlow.Add((RectTransform)root.transform, "Comet glow");
        view.Core = CartridgeUiGlow.Add((RectTransform)root.transform, "Comet core");
        view.Glint = new GameObject("Comet glint", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        view.Glint.rectTransform.SetParent(root.transform, false);
        view.Glint.rectTransform.sizeDelta = Vector2.one * 3.8f;
        view.Glint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        view.Glint.raycastTarget = false;
        return view;
    }

    private sealed class ArcView : MonoBehaviour
    {
        public readonly RawImage[] Tail = new RawImage[TailLength];
        public RawImage Halo;
        public RawImage Core;
        public Image Glint;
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
            float time = progress - (index + 1) * 0.038f;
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
