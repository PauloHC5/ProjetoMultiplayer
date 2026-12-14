using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public delegate void AudioStop();

[Serializable]
public class AudioManager
{
    [SerializeField]
    private AudioMixer _audioMixer;

    [SerializeField]
    private AudioSource _musicSource;

    [SerializeField]
    private AudioSource _sfxSource;

    [SerializeField]
    private int _sfxPoolSize = 5;

    private List<AudioSource> _sfxSourcePool;

    public void InitializePool()
    {
        if (!ValidateMixerAndSources()) return;
        
        _sfxSourcePool = new List<AudioSource>(_sfxPoolSize);
        GameObject audioSourceInstance = new GameObject("AudioSourceInstance");
        audioSourceInstance.transform.SetParent(GameManager.Instance.transform);        
        for (int i = 0; i < _sfxPoolSize; i++)
        {
            AudioSource audioSource = audioSourceInstance.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.outputAudioMixerGroup = _audioMixer.FindMatchingGroups("SFX")[0];
            _sfxSourcePool.Add(audioSource);
        }

    }
    
    public bool ValidateMixerAndSources()
    {
        if (_audioMixer == null)
        {
            Debug.LogError("AudioMixer is not assigned in AudioManager.");
            return false;
        }

        if (_musicSource == null)
        {
            Debug.LogError("Music AudioSource is not assigned in AudioManager.");
            return false;
        }

        if (_sfxSource == null)
        {
            Debug.LogError("SFX AudioSource is not assigned in AudioManager.");
            return false;
        }

        return true;
    }


    // Fade/delay da música em andamento. Roda no GameManager (persistente), então sobrevive à troca de cena:
    // precisa ser cancelado sempre que outra música começa, senão um fade-out antigo zera a música nova.
    private Coroutine _musicRoutine;

    private void StopMusicRoutine()
    {
        if (_musicRoutine == null) return;

        if (GameManager.Instance != null)
            GameManager.Instance.StopCoroutine(_musicRoutine);
        _musicRoutine = null;
    }

    public void PlayMusic(AudioClip music, bool bLoop = false, float delay = -1f, float volume = 1f)
    {
        StopMusicRoutine();

        _musicSource.Stop();
        _musicSource.loop = bLoop;
        _musicSource.volume = volume;
        _musicSource.clip = music;

        if(delay != -1)
        {
            _musicRoutine = GameManager.Instance.StartCoroutine(PlayMusicWithDelay(delay));
            return;
        }

        _musicSource.Play();
    }

    private IEnumerator PlayMusicWithDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        _musicRoutine = null;
        _musicSource.Play();
    }

    public void StopMusic()
    {
        StopMusicRoutine();

        if (_musicSource.isPlaying)
            _musicSource.Stop();
    }

    public void MusicPause(bool bIsPause = true)
    {
        if (bIsPause)
            _musicSource.Pause();
        else
            _musicSource.UnPause();
    }    

    /// <summary>
    /// Silencia a música sem parar a reprodução (usado pelo menu de pause).
    /// Não mexe no volume do mixer, então não conflita com as configurações de volume.
    /// </summary>
    public void SetMusicMuted(bool bMuted)
    {
        if (_musicSource != null)
            _musicSource.mute = bMuted;
    }

    public bool IsMusicPlaying()
    {
        return _musicSource.isPlaying;
    }

    public void MusicFadeIn(AudioClip music, float time, bool bLoop = true)
    {
        if (_musicSource.isPlaying)
            _musicSource.Stop();

        _musicSource.loop = bLoop;
        _musicSource.volume = 0f;
        _musicSource.clip = music;
        _musicSource.Play();

        StopMusicRoutine();
        _musicRoutine = GameManager.Instance.StartCoroutine(InternalFadeMusic(true, time));
    }

    public void MusicFadeOut(float time)
    {
        if (!_musicSource.isPlaying) return;

        StopMusicRoutine();
        _musicRoutine = GameManager.Instance.StartCoroutine(InternalFadeMusic(false, time));
    }

    public void SetMixerMusicVolume(float volume)
    {
        float dbVolume = Mathf.Log10(Mathf.Clamp(volume, 0.0001f, 1f)) * 20f;
        _audioMixer.SetFloat("MusicVolume", dbVolume);
    }

    // ---------- Volumes da tela de Options (salvos em PlayerPrefs) ----------

    public enum VolumeChannel
    {
        Master,
        Music,
        Sfx
    }

    private const float DefaultVolume = 1f;

    private static string MixerParam(VolumeChannel channel) => channel switch
    {
        VolumeChannel.Master => "MasterVolume",
        VolumeChannel.Music => "MusicVolume",
        _ => "SFXVolume"
    };

    private static string PrefsKey(VolumeChannel channel) => $"Options.{MixerParam(channel)}";

    /// <summary>Volume linear salvo (0..1).</summary>
    public float GetVolume(VolumeChannel channel)
    {
        return PlayerPrefs.GetFloat(PrefsKey(channel), DefaultVolume);
    }

    /// <summary>Aplica no AudioMixer e salva o volume linear (0..1).</summary>
    public void SetVolume(VolumeChannel channel, float volume)
    {
        volume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefsKey(channel), volume);
        ApplyVolume(channel, volume);
    }

    /// <summary>Reaplica os volumes salvos no mixer (chamado ao iniciar o jogo).</summary>
    public void ApplySavedVolumes()
    {
        if (_audioMixer == null) return;

        foreach (VolumeChannel channel in Enum.GetValues(typeof(VolumeChannel)))
            ApplyVolume(channel, GetVolume(channel));
    }

    private void ApplyVolume(VolumeChannel channel, float volume)
    {
        if (_audioMixer == null) return;

        float dbVolume = volume <= 0.0001f ? -80f : Mathf.Log10(volume) * 20f;
        _audioMixer.SetFloat(MixerParam(channel), dbVolume);
    }

    private IEnumerator InternalFadeMusic(bool bIsFadeIn, float time)
    {
        float currentVolume = _musicSource.volume;
        float deltaTime = 0.0f;
        float targetVolume = bIsFadeIn ? 1f : 0f;

        while (deltaTime < time)
        {
            deltaTime += Time.deltaTime;
            _musicSource.volume = Mathf.Lerp(currentVolume, targetVolume, deltaTime / time);
            yield return null;
        }        

        _musicSource.volume = targetVolume;
        _musicRoutine = null;
    }
    
    public void MuteMusicMixer()
    {
        _audioMixer.SetFloat("MusicVolume", -80f);
    }

    public void PlaySfx(AudioClip clip, float pitch = 1f, float volume = 1f)
    {
        InternalPlaySfx(clip, pitch, volume);
    }    

    public void PlaySfx(AudioCue sfx, float pitch = -1f)
    {
        InternalPlaySfx(sfx.GetSample(),  pitch == -1f ? sfx.GetPitch() : pitch, sfx.GetVolume());
    }
    
    public void PlaySfx(AudioClip clip, float pitch, float volume, bool bLoop)
    {
        InternalPlaySfx(clip, pitch, volume, bLoop);
    }

    public void PlaySfxWithDelay(AudioCue sfx, float delay)
    {
        GameManager.Instance.StartCoroutine(SfxDelayRoutine(sfx, delay));
    }

    private IEnumerator SfxDelayRoutine(AudioCue sfx, float delay)
    {
        yield return new WaitForSeconds(delay);

        PlaySfx(sfx);
    }

    public AudioStop PlaySfxInLoop(AudioCue sfx)
    {
        return InternalPlaySfx(sfx.GetSample(), sfx.GetPitch(), sfx.GetVolume(), true);        
    }

    public void StopSfx()
    {
        if (_sfxSource.isPlaying)
            _sfxSource.Stop();
    }        

    public void PauseSfx(bool bIsPause = true)
    {
        if (bIsPause)
            _sfxSource.Pause();
        else
            _sfxSource.UnPause();
    }
    
    // Fontes pausadas por PauseSfx(AudioCue). Um AudioSource pausado retorna isPlaying == false,
    // então sem isso o pool reaproveitaria a fonte para outro SFX e o som pausado se perderia.
    private readonly HashSet<AudioSource> _pausedSfxSources = new HashSet<AudioSource>();

    private bool IsSourceBusy(AudioSource source) =>
        source != null && (source.isPlaying || _pausedSfxSources.Contains(source));

    /// <summary>
    /// Pausa/retoma o SFX (normalmente um loop) que está tocando com o clip deste cue.
    /// </summary>
    public void PauseSfx(AudioCue sfx, bool bIsPause)
    {
        if (sfx == null) return;

        if (bIsPause)
        {
            if (_sfxSource.isPlaying && sfx.HasSample(_sfxSource.clip))
            {
                _sfxSource.Pause();
                _pausedSfxSources.Add(_sfxSource);
            }

            if (_sfxSourcePool == null) return;
            foreach (AudioSource source in _sfxSourcePool)
            {
                if (source == null || !source.isPlaying || !sfx.HasSample(source.clip)) continue;
                source.Pause();
                _pausedSfxSources.Add(source);
            }
        }
        else
        {
            _pausedSfxSources.RemoveWhere(source =>
            {
                if (source == null) return true;
                if (!sfx.HasSample(source.clip)) return false;
                source.UnPause();
                return true;
            });
        }
    }

    public float GetSfxVolume(AudioCue sfx)
    {
        for (var index = 0; index < _sfxSourcePool.Count; index++)
        {
            if (_sfxSourcePool[index].isPlaying && _sfxSourcePool[index].clip == sfx.GetSample())
            {
                return _sfxSourcePool[index].volume;
            }
        }

        return 0f;
    }
    
    public void ChangeSfxVolume(AudioCue sfx, float targetDbVolume, bool bInterpolate = false, float duration = 1.0f)
    {
        AudioSource sfxSource = null;
        for (var index = 0; index < _sfxSourcePool.Count; index++)
        {
            if (_sfxSourcePool[index].isPlaying && _sfxSourcePool[index].clip == sfx.GetSample())
            {
                sfxSource = _sfxSourcePool[index];
                break;
            }
        }
        
        if(sfxSource == null) return;
        
        if (bInterpolate)
        {
            GameManager.Instance.StartCoroutine(InternalChangeSfxVolume(sfxSource, targetDbVolume, duration));
        }
        else
        {
            sfxSource.volume = Mathf.Pow(10f, targetDbVolume / 20f);
        }
    }
    
    public float GetSfxPitch(AudioCue sfx)
    {
        for (var index = 0; index < _sfxSourcePool.Count; index++)
        {
            if (_sfxSourcePool != null && _sfxSourcePool[index] != null && _sfxSourcePool[index].isPlaying && _sfxSourcePool[index].clip == sfx.GetSample())
            {
                return _sfxSourcePool[index].pitch;
            }
        }
        
        return 1.0f;
    }
    
    public void ChangeSfxPitch(AudioCue sfx, float newPitch, bool bInterpolate = false, float duration = 1.0f)
    {
        AudioSource sfxSource = null;
        for (var index = 0; index < _sfxSourcePool.Count; index++)
        {
            if (_sfxSourcePool != null && _sfxSourcePool[index] != null && _sfxSourcePool[index].isPlaying && _sfxSourcePool[index].clip == sfx.GetSample())
            {
                sfxSource = _sfxSourcePool[index];
                break;
            }
        }
        
        if(sfxSource == null) return;
        
        if (bInterpolate)
        {
            GameManager.Instance.StartCoroutine(InternalChangeSfxPitch(sfxSource, newPitch, duration));
        }
        else
        {
            sfxSource.pitch = newPitch;
        }
    }

    public AudioStop InternalPlaySfx(AudioClip clip, float pitch, float volume, bool bLoop = false)
    {
        int index = -1;
        if(IsSourceBusy(_sfxSource))
        {
            for (int i = 0; i < _sfxSourcePool.Count; i++)
            {
                if (_sfxSourcePool[i] != null && !IsSourceBusy(_sfxSourcePool[i]))
                {
                    index = i;
                    break;
                }
            }
            if (index == -1)
            {
                // Preciso expandir o pool
                index = CreateAudioSource();

            }
        }

        AudioSource audioSource = index == -1 ? _sfxSource : _sfxSourcePool[index];

        audioSource.pitch = pitch;
        audioSource.volume = volume;
        audioSource.loop = bLoop;

        if(bLoop)
        {
            audioSource.clip = clip;
            audioSource.Play();
        }
        else
        {
            audioSource.PlayOneShot(clip);
        }

        AudioStop result = () =>
        {
            if (index >= _sfxSourcePool.Count || !GameManager.IsGameRunning) return;
            
            AudioSource source = index == -1 ? _sfxSource : _sfxSourcePool[index];
            if (source == null) return;

            source.Stop();
            _pausedSfxSources.Remove(source);
        };


        return result;
    }    
    
    private IEnumerator InternalChangeSfxVolume(AudioSource sfxSource, float targetDbVolume, float duration)
    {
        float currentVolume = sfxSource.volume;
        float targetVolume = Mathf.Pow(10f, targetDbVolume / 20f);
        float deltaTime = 0.0f;

        while (deltaTime < duration)
        {
            deltaTime += Time.deltaTime;
            sfxSource.volume = Mathf.Lerp(currentVolume, targetVolume, deltaTime / duration);
            yield return null;
        }

        sfxSource.volume = targetVolume;
    }
    
    private IEnumerator InternalChangeSfxPitch(AudioSource sfxSource, float targetPitch, float duration)
    {
        float currentPitch = sfxSource.pitch;
        float deltaTime = 0.0f;

        while (deltaTime < duration)
        {
            deltaTime += Time.deltaTime;
            sfxSource.pitch = Mathf.Lerp(currentPitch, targetPitch, deltaTime / duration);
            yield return null;
        }

        sfxSource.pitch = targetPitch;
    }

    private int CreateAudioSource()
    {
        GameObject audioSourceInstance = new GameObject("AudioSourceInstance");
        AudioSource audioSource = audioSourceInstance.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.outputAudioMixerGroup = _audioMixer.FindMatchingGroups("SFX")[0];
        _sfxSourcePool.Add(audioSource);
        return _sfxSourcePool.Count - 1;
    }
}
