using UnityEngine;

[CreateAssetMenu(fileName = "AudioCue", menuName = "Game Audio/AudioCue")]
public class AudioCue : ScriptableObject
{
    [SerializeField]
    private AudioClip[] _samples;

    [Space]

    [Header("Procedural Params")]

    [SerializeField]
    [Range(0f, 3f)]
    private float _minPitch = 1f;

    [SerializeField]
    [Range(0f, 3f)] 
    private float _Maxpitch = 1f;

    [SerializeField]
    [Range(0f, 1f)]
    private float _minVolume = 1f;

    [SerializeField]
    [Range(0f, 1f)]
    private float _maxVolume = 1f;

    public AudioClip GetSample()
    {
        return _samples[Random.Range(0, _samples.Length)];
    }

    public bool HasSample(AudioClip clip)
    {
        if (clip == null || _samples == null) return false;

        foreach (AudioClip sample in _samples)
            if (sample == clip) return true;

        return false;
    }

    public float GetPitch()
    {
        return Random.Range(_minPitch, _Maxpitch);
    }

    public float GetVolume()
    {
        return Random.Range(_minVolume, _maxVolume);
    }
}