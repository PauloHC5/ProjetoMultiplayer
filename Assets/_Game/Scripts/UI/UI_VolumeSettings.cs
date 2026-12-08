using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Liga os sliders da janela de Options aos volumes do AudioManager (AudioMixer + PlayerPrefs).
/// Sliders vão de 0 a 1 (volume linear).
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
        // Sempre mostra o valor salvo ao abrir a janela.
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
