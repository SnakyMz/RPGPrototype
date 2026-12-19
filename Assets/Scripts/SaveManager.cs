using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class SaveEntry
{
    public string id;
    public string key;
    public string json;
}

[Serializable]
public class SaveFile
{
    public int version;
    public string scene;
    public string savedAt;
    public List<SaveEntry> entries = new();
}

[Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
public static partial class SaveManager
{
    public const int CurrentVersion = 1;

    public static event Action Saved;
    public static event Action Loaded;

    // Each blocker returns null if saving is fine, or a reason string if not.
    static readonly List<Func<string>> blockers = new();
    static SaveFile pending;     // set while waiting for a scene to load

    static string PathFor(int slot)
    {
        return Path.Combine(Application.persistentDataPath, $"save_{slot}.json");
    }

    // ------------------------------------------------------------ Gate

    public static void RegisterBlocker(Func<string> blocker)
    {
        if (!blockers.Contains(blocker)) blockers.Add(blocker);
    }

    public static void UnregisterBlocker(Func<string> blocker) => blockers.Remove(blocker);

    public static bool CanSave(out string reason)
    {
        foreach (var b in blockers)
        {
            reason = b();
            if (reason != null) return false;
        }
        reason = null;
        return true;
    }

    // ------------------------------------------------------------ Save

    public static bool Save(int slot, bool ignoreGate = false)
    {
        if (!ignoreGate && !CanSave(out string reason))
        {
            Debug.Log($"Can't save: {reason}");
            return false;
        }

        var file = new SaveFile
        {
            version = CurrentVersion,
            scene = SceneManager.GetActiveScene().name,
            savedAt = DateTime.Now.ToString("s"),
        };

        foreach (var uid in UniqueId.All)
        {
            foreach (var s in uid.GetComponents<ISaveable>())
            {
                file.entries.Add(new SaveEntry { id = uid.Id, key = s.SaveKey, json = s.CaptureState() });
            }
        }

        // Write to a temp file first, so a crash mid-write can't corrupt the old save
        string path = PathFor(slot);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(file, true));
        if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
        else File.Move(tmp, path);

        Debug.Log($"Saved {file.entries.Count} entries to {path}");
        Saved?.Invoke();
        return true;
    }

    // ------------------------------------------------------------ Load

    public static bool HasSave(int slot)
    {
        return File.Exists(PathFor(slot));
    }

    public static bool Load(int slot)
    {
        string path = PathFor(slot);
        if (!File.Exists(path)) { Debug.LogWarning("No save in slot " + slot); return false; }

        SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
        if (file == null) { Debug.LogError("Save file unreadable."); return false; }
        if (file.version > CurrentVersion) { Debug.LogError("Save is from a newer game version."); return false; }

        Migrate(file);

        if (file.scene != SceneManager.GetActiveScene().name)
        {
            pending = file;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.LoadScene(file.scene);
            return true;
        }

        Apply(file);
        return true;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (pending == null) return;
        var file = pending;
        pending = null;
        Apply(file);
    }

    static void Apply(SaveFile file)
    {
        // Pass 1: restore every component's own data
        foreach (var e in file.entries)
        {
            var uid = UniqueId.Find(e.id);
            if (uid == null)
            {
                Debug.LogWarning($"Save references missing object {e.id} (runtime-spawned objects come later).");
                continue;
            }

            foreach (var s in uid.GetComponents<ISaveable>())
            {
                if (s.SaveKey == e.key) { s.RestoreState(e.json); break; }
            }
        }

        // Pass 2: now that everything exists, let components reconnect references
        foreach (var uid in UniqueId.All)
            foreach (var p in uid.GetComponents<ISaveablePostLoad>())
                p.OnAfterLoad();

        Debug.Log("Load complete.");
        Loaded?.Invoke();
    }

    // Upgrade old saves step by step as the format changes
    static void Migrate(SaveFile file)
    {
        // if (file.version == 1) { ...change entries...; file.version = 2; }
    }
}