using System.Collections.Generic;
using _Game.Scripts;
using UnityEngine;

public class MosquitosDeadBodiesManager : SceneSingleton<MosquitosDeadBodiesManager>
{
    public GameObject standardDeadMosquitoPrefab;
    public GameObject infectedDeadMosquitoPrefab;
    public int deadBodiesPoolSize = 66;

    // Um pool por tipo: assim não precisa comparar o nome do GameObject (cada .name aloca uma string nova).
    private readonly List<GameObject> _standardPool = new List<GameObject>();
    private readonly List<GameObject> _infectedPool = new List<GameObject>();

    private void Start()
    {
        // Metade de cada tipo, como antes (alternava standard/infected).
        for (int i = 0; i < deadBodiesPoolSize; i++)
        {
            if (i % 2 == 0)
                CreateDeadBody(standardDeadMosquitoPrefab, _standardPool);
            else
                CreateDeadBody(infectedDeadMosquitoPrefab, _infectedPool);
        }
    }

    public void SpawnDeadMosquito(Vector3 position, Quaternion rotation, MosquitoType mosquitoType)
    {
        bool isInfected = mosquitoType == MosquitoType.Infected;
        List<GameObject> pool = isInfected ? _infectedPool : _standardPool;

        GameObject deadBody = null;
        for (int i = 0; i < pool.Count; i++)
        {
            if (!pool[i].activeSelf)
            {
                deadBody = pool[i];
                break;
            }
        }

        // Pool esgotado: cria mais um e já usa (antes o corpo novo só era usado na próxima morte).
        if (deadBody == null)
            deadBody = CreateDeadBody(isInfected ? infectedDeadMosquitoPrefab : standardDeadMosquitoPrefab, pool);

        deadBody.transform.SetPositionAndRotation(position, rotation);
        deadBody.SetActive(true);
    }

    private GameObject CreateDeadBody(GameObject prefab, List<GameObject> pool)
    {
        GameObject deadBody = Instantiate(prefab, transform);
        deadBody.SetActive(false);
        pool.Add(deadBody);
        return deadBody;
    }
}
