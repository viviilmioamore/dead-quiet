using System.Collections.Generic;
using UnityEngine;

// Hand-placed loot variants: the same loot can lie in one of several containers.
// On scene start only "activeCount" randomly chosen variants stay in the world.
public class LootVariantGroup : MonoBehaviour
{
    public List<GameObject> variants = new List<GameObject>();
    public int activeCount = 1;

    void Awake()
    {
        var pool = new List<GameObject>(variants);
        pool.RemoveAll(v => v == null);

        int keep = Mathf.Clamp(activeCount, 0, pool.Count);
        while (pool.Count > keep)
        {
            int i = Random.Range(0, pool.Count);
            pool[i].SetActive(false);
            pool.RemoveAt(i);
        }
    }
}
