using MoreMountains.Feedbacks;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Find a specific pooler in a list.
/// </summary>

public class HandlePoolerList : MonoBehaviour
{
    [SerializeField] private GameObject bulletPoolObject;

    [SerializeField] private List<MMMiniObjectPooler> poolers = new();


    private void Awake()
    {
        FillPoolList();
    }


    private void FillPoolList()
    {
        if (bulletPoolObject) poolers.AddRange(bulletPoolObject.GetComponents<MMMiniObjectPooler>());
    }

    public MMMiniObjectPooler GetPooler(string gameObjName, bool optional = false)
    {
        foreach (var pooler in poolers)
        {
            if (pooler && pooler.GameObjectToPool && pooler.GameObjectToPool.name == gameObjName)
            {
                return pooler;
            }
        }
        if (!optional) Debug.LogError("nao achou a pooler " + gameObjName);
        return null;
    }
}
