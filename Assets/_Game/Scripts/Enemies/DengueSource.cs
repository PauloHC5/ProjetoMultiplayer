using System;
using System.Collections;
using _Game.Scripts;
using Photon.Pun;
using UnityEngine;

[RequireComponent(typeof(PhotonView))]
public class DengueSource : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private int points = 100;
    [SerializeField] private int chanceToSoawnMosquitoOnSpawn = 50; // Percentage chance to spawn a mosquito when the DengueSource spawns
    [SerializeField] private float minSpawnInterval = 3f;
    [SerializeField] private float maxSpawnInterval = 6f;
    public float scaleUpDuration = 0.5f;
    public SpriteRenderer alerIconSpriteRenderer;
    public float alertBlinkingInterval = 0.5f;
    
    [Header("SFX")]
    public AudioCue dengueSourceDestroyedSfx;
    
    [Header("Debug")]
    public bool debugLog = false;
    
    private MosquitosHorde _mosquitosHorde;
    private PhotonView _photonView;
    private Vector3 _originalScale;

    public Action<DengueSource, int, int> OnDengueSourceDestroyed;

    private void Awake()
    {
        _photonView = GetComponent<PhotonView>();
        _originalScale = transform.localScale;
    }

    private void Start()
    {
        if (GameMode.Instance?.MosquitosHordeInTheScene != null)
        {
            _mosquitosHorde = GameMode.Instance.MosquitosHordeInTheScene;
        }
        else
        {
            _mosquitosHorde = FindAnyObjectByType<MosquitosHorde>();
        }
        
        if (_mosquitosHorde == null)
        {
            Destroy();
            return;
        }
        
        _mosquitosHorde.AllMosquitosDestroyedEvent += DestroyWhenAllMosquitosDestroyed;
        
        var randomValue = UnityEngine.Random.Range(0, 100);
        if (randomValue < chanceToSoawnMosquitoOnSpawn)
        {
            RequestSpawnMosquito();
        }

        Invoke(nameof(RequestSpawnMosquito), UnityEngine.Random.Range(minSpawnInterval, maxSpawnInterval));
        
        StartCoroutine(ScaleFrom0T1Interpolation());
        StartCoroutine(AlertBlinkingCoroutine());
    }

    private void RequestSpawnMosquito()
    {
        if(!PhotonNetwork.IsMasterClient) return;

        if (debugLog)
            Debug.Log($"Requesting spawn mosquito");

        _mosquitosHorde.RequestSpawnMosquito(transform.position);
        
        Invoke(nameof(RequestSpawnMosquito), UnityEngine.Random.Range(minSpawnInterval, maxSpawnInterval));
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        int playerID = other.GetComponent<PlayerCharacter>().GetPlayerId();
        
        GameManager.Instance.AudioManager.PlaySfx(dengueSourceDestroyedSfx);
        
        if(PhotonNetwork.IsMasterClient)
            Destroy(playerID);
        else
            _photonView.RPC(nameof(Destroy), RpcTarget.MasterClient, playerID);
    }

    [PunRPC]
    private void Destroy(int playerID = -1)
    {
        if(!PhotonNetwork.IsMasterClient) return;
        
        OnDengueSourceDestroyed?.Invoke(this, playerID, points);
        PhotonNetwork.Destroy(gameObject);
    }
    
    /// <summary>Master only. Continue: removes the breeding site without awarding points (the caller has already unsubscribed from OnDengueSourceDestroyed).</summary>
    public void Discard()
    {
        if (!PhotonNetwork.IsMasterClient) return;

        PhotonNetwork.Destroy(gameObject);
    }

    private void DestroyWhenAllMosquitosDestroyed()
    {
        Destroy();
    }

    private void OnDestroy()
    {
        if(_mosquitosHorde != null)
            _mosquitosHorde.AllMosquitosDestroyedEvent -= DestroyWhenAllMosquitosDestroyed;
    }

    private IEnumerator ScaleFrom0T1Interpolation()
    {
        
        float elapsedTime = 0f;

        transform.localScale = Vector3.zero;

        while (elapsedTime < scaleUpDuration)
        {
            float t = elapsedTime / scaleUpDuration;
            transform.localScale = Vector3.LerpUnclamped(Vector3.zero, _originalScale, EasyCurves.OutElastic(t));
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        transform.localScale = _originalScale;
    }
    
    private IEnumerator AlertBlinkingCoroutine()
    {
        while (true)
        {
            alerIconSpriteRenderer.enabled = !alerIconSpriteRenderer.enabled;
            yield return new WaitForSeconds(alertBlinkingInterval);
        }
    }
}
