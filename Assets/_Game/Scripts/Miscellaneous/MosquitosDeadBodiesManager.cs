using System.Collections.Generic;
using _Game.Scripts;
using UnityEngine;

public class MosquitosDeadBodiesManager : SceneSingleton<MosquitosDeadBodiesManager>
{
    public GameObject standardDeadMosquitoPrefab;
    public GameObject infectedDeadMosquitoPrefab;
    public int deadBodiesPoolSize = 66;

    // One pool per type: that way there's no need to compare the GameObject name (each .name allocates a new string).
    private readonly List<GameObject> _standardPool = new List<GameObject>();
    private readonly List<GameObject> _infectedPool = new List<GameObject>();

    private void Start()
    {
        // Half of each type, as before (it alternated standard/infected).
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

        // Pool exhausted: create one more and use it right away (before, the new body was only used on the next death).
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
