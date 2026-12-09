using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Para botões usados durante o gameplay (ex.: abrir o chat): depois do clique com mouse/toque,
/// o botão deixa de ficar selecionado. Sem isso o Espaço (tiro) também "apertaria" o botão,
/// porque Espaço é o Submit da UI. Só reage ao clique, não roda nada por frame.
/// </summary>
public class UIDeselectOnClick : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        var eventSystem = EventSystem.current;
        if (eventSystem != null && eventSystem.currentSelectedGameObject == gameObject)
            eventSystem.SetSelectedGameObject(null);
    }
}
