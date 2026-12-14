using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

/// <summary>
/// PUN prefab pool that lets network prefabs be organized in Resources subfolders.
/// PhotonNetwork.Instantiate only receives the prefab name (e.g. "Medkit"); the DefaultPool would do
/// Resources.Load("Medkit"), which only finds files at the Resources root. Here the name is looked up
/// at the root and then in each folder of <see cref="SearchFolders"/>, and the path found is passed
/// to the DefaultPool (which still takes care of caching and instantiating the inactive object).
/// Registered in <see cref="BootStrapper"/>.
/// </summary>
public class ResourcesPrefabPool : IPunPrefabPool
{
    /// <summary>Subfolders of Resources holding prefabs instantiated over the network.</summary>
    public static readonly string[] SearchFolders =
    {
        "Players",
        "Pickups",
        "Enemies",
        "DengueSources",
        "Projectiles",
        "Managers",
        "UI",
    };

    private readonly DefaultPool _defaultPool = new DefaultPool();
    private readonly Dictionary<string, string> _resolvedPaths = new Dictionary<string, string>();

    public GameObject Instantiate(string prefabId, Vector3 position, Quaternion rotation)
    {
        return _defaultPool.Instantiate(ResolvePath(prefabId), position, rotation);
    }

    public void Destroy(GameObject gameObject)
    {
        _defaultPool.Destroy(gameObject);
    }

    private string ResolvePath(string prefabId)
    {
        if (_resolvedPaths.TryGetValue(prefabId, out string path))
            return path;

        path = prefabId;
        if (Resources.Load<GameObject>(prefabId) == null)
        {
            foreach (string folder in SearchFolders)
            {
                string candidate = folder + "/" + prefabId;
                if (Resources.Load<GameObject>(candidate) != null)
                {
                    path = candidate;
                    break;
                }
            }
        }

        // If not found, return the id itself and the DefaultPool logs the usual error.
        _resolvedPaths[prefabId] = path;
        return path;
    }
}
