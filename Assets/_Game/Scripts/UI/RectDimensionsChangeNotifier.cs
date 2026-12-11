using System;
using UnityEngine;

/// <summary>
/// Avisa quando o RectTransform deste objeto muda de tamanho (ex.: o Canvas raiz quando a tela/janela muda).
/// Não tem Update: o Unity só chama OnRectTransformDimensionsChange quando o tamanho muda de fato.
/// Adicionado em runtime por quem precisar (ver StatusBarLayoutSwitcher).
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
