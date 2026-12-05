using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

// Lives in the gameplay scene. Each prefab or generated view has its own bounded pool.
public sealed class GameplayPool : MonoBehaviour
{
    private static GameplayPool _instance;
    private readonly Dictionary<object, object> _pools = new Dictionary<object, object>();
    private sealed class Lease
    {
        public Action Return;
        public bool Active;
    }

    private readonly Dictionary<GameObject, Lease> _leases = new Dictionary<GameObject, Lease>();
    private readonly Dictionary<GameObject, float> _deadlines = new Dictionary<GameObject, float>();
    private readonly List<GameObject> _ready = new List<GameObject>();
    private Transform _storage;

    private static GameplayPool Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new GameObject("Gameplay pools").AddComponent<GameplayPool>();
                _instance._storage = new GameObject("Inactive instances").transform;
                _instance._storage.SetParent(_instance.transform, false);
                _instance._storage.gameObject.SetActive(false);
            }
            return _instance;
        }
    }

    public static T Spawn<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        where T : Component
    {
        GameplayPool host = Instance;
        if (!host._pools.TryGetValue(prefab, out object entry))
        {
            entry = host.CreatePrefabPool(prefab);
        }
        T item = host.Rent((ObjectPool<T>)entry, parent);
        item.transform.localScale = prefab.transform.localScale;
        item.transform.SetPositionAndRotation(position, rotation);
        item.gameObject.SetActive(true);
        return item;
    }

    public static T RentView<T>(object key, Func<Transform, T> create, Transform parent = null)
        where T : Component
    {
        GameplayPool host = Instance;
        if (!host._pools.TryGetValue(key, out object entry))
        {
            entry = host.CreatePool(key, create);
        }
        T item = host.Rent((ObjectPool<T>)entry, parent);
        item.gameObject.SetActive(true);
        return item;
    }

    private ObjectPool<T> CreatePrefabPool<T>(T prefab) where T : Component
    {
        return CreatePool(prefab, storage => Instantiate(prefab, storage, false));
    }

    private ObjectPool<T> CreatePool<T>(object key, Func<Transform, T> create) where T : Component
    {
        ObjectPool<T> pool = null;
        pool = new ObjectPool<T>(() =>
        {
            T item = create(_storage);
            item.gameObject.SetActive(false);
            _leases.Add(item.gameObject, new Lease { Return = () => pool.Release(item) });
            return item;
        }, actionOnRelease: item =>
        {
            item.gameObject.SetActive(false);
            item.transform.SetParent(_storage, false);
        }, actionOnDestroy: item =>
        {
            // The editor can clear its registered pools after unloading the scene.
            if (item != null)
            {
                _leases.Remove(item.gameObject);
                Destroy(item.gameObject);
            }
        }, maxSize: 64);
        _pools.Add(key, pool);
        return pool;
    }

    private T Rent<T>(ObjectPool<T> pool, Transform parent) where T : Component
    {
        T rented = pool.Get();
        while (rented == null)
        {
            rented = pool.Get();
        }
        GameObject root = rented.gameObject;
        rented.transform.SetParent(parent != null ? parent : transform, false);
        _leases[root].Active = true;
        return rented;
    }

    public static void Release(GameObject item, float delay = 0f)
    {
        if (item == null)
        {
            return;
        }
        GameplayPool host = _instance;
        if (host == null || !host._leases.TryGetValue(item, out Lease lease))
        {
            Destroy(item, delay);
            return;
        }
        if (!lease.Active)
        {
            return;
        }

        float deadline = Time.time + delay;
        if (!host._deadlines.TryGetValue(item, out float previous) || deadline < previous)
        {
            host._deadlines[item] = deadline;
        }
        if (delay <= 0f)
        {
            // Defer reuse until the current hit, tween callback or collection loop has finished.
            item.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        foreach (var scheduled in _deadlines)
        {
            if (scheduled.Key == null || Time.time >= scheduled.Value)
            {
                _ready.Add(scheduled.Key);
            }
        }
        foreach (GameObject item in _ready)
        {
            _deadlines.Remove(item);
            if (_leases.TryGetValue(item, out Lease lease))
            {
                lease.Active = false;
                if (item != null)
                {
                    lease.Return();
                }
                else
                {
                    _leases.Remove(item);
                }
            }
        }
        _ready.Clear();
    }
}
