using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// For buttons used during gameplay (e.g. opening the chat): after a mouse/touch click,
/// the button stops being selected. Without this, Space (shoot) would also "press" the button,
/// because Space is the UI Submit. Only reacts to the click, doesn't run anything per frame.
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
