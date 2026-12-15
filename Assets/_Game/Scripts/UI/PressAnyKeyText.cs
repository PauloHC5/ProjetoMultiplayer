using _Game.Scripts;
using TMPro;
using UnityEngine;

/// <summary>
/// Swaps the main menu prompt between "press any key to start" and "tap screen to start"
/// depending on the device the player is using (via InputDeviceTracker).
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class PressAnyKeyText : MonoBehaviour
{
    [SerializeField] private string defaultText = "press any key to start";
    [SerializeField] private string touchText = "tap screen to start";

    private TMP_Text _text;
    private InputDeviceTracker _tracker;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        InputDeviceTracker.OnLocalTrackerReady += Bind;

        if (InputDeviceTracker.Local != null)
            Bind(InputDeviceTracker.Local);
        else
            Refresh(InputDeviceTracker.GuessCurrentDevice(out _));
    }

    private void OnDisable()
    {
        InputDeviceTracker.OnLocalTrackerReady -= Bind;

        if (_tracker != null)
        {
            _tracker.OnDeviceChanged -= Refresh;
            _tracker = null;
        }
    }

    private void Bind(InputDeviceTracker tracker)
    {
        if (_tracker != null) _tracker.OnDeviceChanged -= Refresh;

        _tracker = tracker;
        _tracker.OnDeviceChanged += Refresh;
        Refresh(_tracker.CurrentDevice);
    }

    private void Refresh(InputDeviceType device)
    {
        _text.text = device == InputDeviceType.Touch ? touchText : defaultText;
    }
}
