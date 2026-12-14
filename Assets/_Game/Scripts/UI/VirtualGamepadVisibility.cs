using _Game.Scripts.SpaceInvaders;
using UnityEngine;

/// <summary>
/// Shows the virtual gamepad (On-Screen Stick/Buttons) only when the input is Touch.
/// Lives on the PlayerController; the InputDeviceTracker is now global (GameManager prefab).
/// </summary>
public class VirtualGamepadVisibility : MonoBehaviour
{
    [Tooltip("Virtual gamepad (On-Screen Stick/Buttons). Fica visível só quando o input é Touch.")]
    [SerializeField] private GameObject virtualGamepad;

    private InputDeviceTracker _tracker;

    private void Start()
    {
        _tracker = InputDeviceTracker.Local;
        if (_tracker == null)
        {
            Debug.LogWarning("VirtualGamepadVisibility: nenhum InputDeviceTracker encontrado.", this);
            return;
        }

        _tracker.OnDeviceChanged += Refresh;
        Refresh(_tracker.CurrentDevice);
    }

    private void OnDestroy()
    {
        if (_tracker != null) _tracker.OnDeviceChanged -= Refresh;
    }

    private void Refresh(InputDeviceType deviceType)
    {
        if (virtualGamepad == null) return;

        bool visible = deviceType == InputDeviceType.Touch;
        if (virtualGamepad.activeSelf != visible)
            virtualGamepad.SetActive(visible);
    }
}
