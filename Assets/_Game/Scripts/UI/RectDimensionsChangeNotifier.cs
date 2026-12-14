using System;
using UnityEngine;

/// <summary>
/// Notifies when this object's RectTransform changes size (e.g. the root Canvas when the screen/window changes).
/// No Update: Unity only calls OnRectTransformDimensionsChange when the size actually changes.
/// Added at runtime by whoever needs it (see StatusBarLayoutSwitcher).
/// </summary>
[DisallowMultipleComponent]
public class RectDimensionsChangeNotifier : MonoBehaviour
{
    public event Action DimensionsChanged;

    private void OnRectTransformDimensionsChange()
    {
        DimensionsChanged?.Invoke();
    }
}
