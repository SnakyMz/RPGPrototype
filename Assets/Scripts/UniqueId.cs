using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public partial class UniqueId : MonoBehaviour
{
    [SerializeField] string id;
    public string Id => id;
    static readonly Dictionary<string, UniqueId> registry = new();
    public static IEnumerable<UniqueId> All => registry.Values;

    public static UniqueId Find(string id)
    {
        return registry.TryGetValue(id, out var u) ? u : null;
    }

    void OnEnable()
    {
        if (string.IsNullOrEmpty(id))
        {
            Debug.LogError($"UniqueId on '{name}' is empty. Use the component's context menu: Regenerate ID.", this);
            return;
        }

        if (registry.TryGetValue(id, out var other) && other != this)
        {
            Debug.LogError($"Duplicate UniqueId on '{name}' and '{other.name}'. Use Regenerate ID on one of them.", this);
            return;
        }

        registry[id] = this;
    }

    void OnDisable()
    {
        if (!string.IsNullOrEmpty(id) && registry.TryGetValue(id, out var u) && u == this)
            registry.Remove(id);
    }

#if UNITY_EDITOR
    void Reset() => Generate();

    void OnValidate()
    {
        // Only scene objects get IDs, never the prefab asset itself
        if (string.IsNullOrEmpty(id) && gameObject.scene.IsValid()) Generate();
    }

    [ContextMenu("Regenerate ID")]
    void Generate()
    {
        id = Guid.NewGuid().ToString("N");
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}