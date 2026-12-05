using _Game.Scripts.SpaceInvaders;
using UnityEngine;

/// <summary>
/// Mostra o virtual gamepad só quando o jogador está usando toque.
/// Fica no Canvas (pai), e liga/desliga o filho VirtualGamepad, para que este
/// componente continue ativo e ouvindo as trocas de dispositivo.
/// </summary>
public class VirtualGamepadVisibility : MonoBehaviour
{
    [SerializeField] private GameObject virtualGamepad;

    private InputDeviceTracker _tracker;

    private void Start()
    {
        _tracker = GetComponentInParent<InputDeviceTracker>();
        if (_tracker == null) _tracker = InputDeviceTracker.Local;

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
        if (virtualGamepad != null)
        {
            virtualGamepad.SetActive(deviceType == InputDeviceType.Touch);
        }
    }
}
