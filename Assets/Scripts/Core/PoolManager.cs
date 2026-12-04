using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkPasture
{
    /// <summary>
    /// Generic pre-warmed object pool manager keyed by component type.
    /// Eliminates runtime Instantiate/Destroy allocations on combat paths.
    /// </summary>
    public class PoolManager : MonoBehaviour
    {
        private readonly Dictionary<Type, Queue<Component>> pools = new Dictionary<Type, Queue<Component>>();
        private readonly Dictionary<Type, Func<Component>> factories = new Dictionary<Type, Func<Component>>();
        private readonly Dictionary<Type, int> maxSizes = new Dictionary<Type, int>();
        private readonly Dictionary<Type, int> totalCreated = new Dictionary<Type, int>();
        private readonly Dictionary<Type, Transform> containers = new Dictionary<Type, Transform>();

        /// <summary>
        /// Registers a component type pool and pre-warms initial inactive instances.
        /// </summary>
        public void RegisterPool<T>(Func<T> factory, int initialSize, int maxSize) where T : Component
        {
            if (factory == null)
            {
                Debug.LogError("[PoolManager] Cannot register pool with null factory.");
                return;
            }

            Type key = typeof(T);
            if (pools.ContainsKey(key))
            {
                return;
            }

            int clampedMax = Mathf.Max(1, maxSize);
            int clampedInitial = Mathf.Clamp(initialSize, 0, clampedMax);

            var containerGo = new GameObject($"Pool_{key.Name}");
            containerGo.transform.SetParent(transform, false);

            var queue = new Queue<Component>(clampedMax);
            pools[key] = queue;
            factories[key] = () => factory();
            maxSizes[key] = clampedMax;
            totalCreated[key] = 0;
            containers[key] = containerGo.transform;

            for (int i = 0; i < clampedInitial; i++)
            {
                T instance = CreatePooledInstance<T>(key);
                if (instance == null)
                {
                    break;
                }

                instance.gameObject.SetActive(false);
                queue.Enqueue(instance);
            }
        }

        /// <summary>
        /// Returns true if a pool has been registered for component type T.
        /// </summary>
        public bool HasPool<T>() where T : Component
        {
            return pools.ContainsKey(typeof(T));
        }

        /// <summary>
        /// Retrieves an active instance at the requested pose, expanding up to maxSize if empty.
        /// Returns null safely if the cap has been reached.
        /// </summary>
        public T Get<T>(Vector3 position, Quaternion rotation) where T : Component
        {
            Type key = typeof(T);
            if (!pools.TryGetValue(key, out Queue<Component> queue))
            {
                Debug.LogWarning($"[PoolManager] Pool for {key.Name} is not registered.");
                return null;
            }

            Component item = null;
            while (queue.Count > 0 && item == null)
            {
                item = queue.Dequeue();
            }

            if (item == null)
            {
                if (totalCreated[key] >= maxSizes[key])
                {
                    return null;
                }

                item = CreatePooledInstance<T>(key);
                if (item == null)
                {
                    return null;
                }
            }

            Transform tr = item.transform;
            tr.SetPositionAndRotation(position, rotation);
            item.gameObject.SetActive(true);
            return item as T;
        }

        /// <summary>
        /// Deactivates an instance and returns it to its registered pool.
        /// </summary>
        public void Release<T>(T instance) where T : Component
        {
            if (instance == null)
            {
                return;
            }

            Type key = typeof(T);
            if (!pools.TryGetValue(key, out Queue<Component> queue))
            {
                instance.gameObject.SetActive(false);
                return;
            }

            if (!instance.gameObject.activeSelf)
            {
                return;
            }

            instance.gameObject.SetActive(false);
            if (containers.TryGetValue(key, out Transform container))
            {
                instance.transform.SetParent(container, false);
            }

            queue.Enqueue(instance);
        }

        private T CreatePooledInstance<T>(Type key) where T : Component
        {
            if (!factories.TryGetValue(key, out Func<Component> factory))
            {
                return null;
            }

            Component created = factory();
            if (created == null)
            {
                return null;
            }

            if (containers.TryGetValue(key, out Transform container))
            {
                created.transform.SetParent(container, false);
            }

            totalCreated[key] = totalCreated[key] + 1;
            return created as T;
        }
    }
}
