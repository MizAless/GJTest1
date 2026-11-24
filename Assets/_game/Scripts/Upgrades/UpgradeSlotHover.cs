using System;
using UnityEngine;
using UnityEngine.EventSystems;

public class UpgradeSlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private RunDirector _run;
    private StackedUpgradeTooltip _tooltips;
    private int _slot;
    private Action<int, bool> _onHover;

    public void Initialize(RunDirector run, StackedUpgradeTooltip tooltips, int slot, Action<int, bool> onHover = null)
    {
        _run = run;
        _tooltips = tooltips;
        _slot = slot;
        _onHover = onHover;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        _onHover?.Invoke(_slot, true);
        _tooltips.Show(this, _run.Drum.Cartridges[_slot], _run.Drum.Sockets[_slot]);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _tooltips.Hide(this);
        _onHover?.Invoke(_slot, false);
    }

    private void OnDisable()
    {
        if (_tooltips != null)
        {
            OnPointerExit(null);
        }
    }
}
