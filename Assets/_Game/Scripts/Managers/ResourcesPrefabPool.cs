using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

/// <summary>
/// Prefab pool do PUN que permite organizar os prefabs de rede em subpastas de Resources.
/// O PhotonNetwork.Instantiate recebe só o nome do prefab (ex.: "Medkit"); o DefaultPool faria
/// Resources.Load("Medkit"), que só acha arquivos na raiz de Resources. Aqui o nome é procurado
/// na raiz e depois em cada pasta de <see cref="SearchFolders"/>, e o caminho encontrado é passado
/// para o DefaultPool (que continua cuidando do cache e de instanciar o objeto inativo).
/// Registrado no <see cref="BootStrapper"/>.
/// </summary>
public class ResourcesPrefabPool : IPunPrefabPool
{
    /// <summary>Subpastas de Resources onde ficam prefabs instanciados pela rede.</summary>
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

        // Se não achar, devolve o próprio id e o DefaultPool loga o erro de sempre.
        _resolvedPaths[prefabId] = path;
        return path;
    }
}
