using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Connects the Options window sliders to the AudioManager volumes (AudioMixer + PlayerPrefs).
/// Sliders go from 0 to 1 (linear volume).
/// </summary>
public class UI_VolumeSettings : MonoBehaviour
{
    [SerializeField] private Slider gameVolumeSlider;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;

    private void Awake()
    {
        Bind(gameVolumeSlider, AudioManager.VolumeChannel.Master);
        Bind(musicVolumeSlider, AudioManager.VolumeChannel.Music);
        Bind(sfxVolumeSlider, AudioManager.VolumeChannel.Sfx);
    }

    private void OnEnable()
    {
        // Always show the saved value when opening the window.
        Refresh(gameVolumeSlider, AudioManager.VolumeChannel.Master);
        Refresh(musicVolumeSlider, AudioManager.VolumeChannel.Music);
        Refresh(sfxVolumeSlider, AudioManager.VolumeChannel.Sfx);
    }

    private static AudioManager Audio =>
        GameManager.Instance != null ? GameManager.Instance.AudioManager : null;

    private static void Bind(Slider slider, AudioManager.VolumeChannel channel)
    {
        if (slider == null) return;

        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.onValueChanged.AddListener(value => Audio?.SetVolume(channel, value));
    }

    private static void Refresh(Slider slider, AudioManager.VolumeChannel channel)
    {
        if (slider == null || Audio == null) return;

        slider.SetValueWithoutNotify(Audio.GetVolume(channel));
    }
}
