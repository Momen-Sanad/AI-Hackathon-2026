using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.IO;
#endif

[Serializable]
internal sealed class DictionaryDrawing
{
    public string id;
    public long createdAt;
    public string png;
    public string translation;
}

internal sealed class DictionaryStorage : MonoBehaviour
{
    [Serializable]
    private sealed class Data
    {
        public List<DictionaryDrawing> entries = new();
    }

    [Serializable]
    private sealed class Translation
    {
        public string id;
        public string translation;
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [Serializable]
    private sealed class Reply
    {
        public int requestId;
        public string error;
        public List<DictionaryDrawing> entries;
    }

    private readonly Dictionary<int, Action<Reply>> pending = new();
    private int nextRequestId;

    [DllImport("__Internal")]
    private static extern void VillageDictionaryQuery(string receiver, int requestId, string operation, string payload);

    private void Query(string operation, string payload, Action<Reply> completed)
    {
        int id = ++nextRequestId;
        pending.Add(id, completed);
        VillageDictionaryQuery(gameObject.name, id, operation, payload);
    }

    [Preserve]
    public void OnDictionaryStorageResult(string json)
    {
        var reply = JsonUtility.FromJson<Reply>(json);
        if (reply != null && pending.Remove(reply.requestId, out var completed))
            completed(reply);
    }
#else
    private static string SavePath => Path.Combine(Application.persistentDataPath, "village-dictionary.json");

    private static Data Read()
    {
        if (!File.Exists(SavePath))
            return new Data();

        var data = JsonUtility.FromJson<Data>(File.ReadAllText(SavePath));
        if (data?.entries == null)
            throw new InvalidDataException("The dictionary file could not be read.");
        return data;
    }

    private static void Write(Action<Data> edit, Action<string> completed)
    {
        string error = null;
        try
        {
            var data = Read();
            edit(data);
            Directory.CreateDirectory(Application.persistentDataPath);
            string temporary = SavePath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data));
            if (File.Exists(SavePath))
                File.Replace(temporary, SavePath, null);
            else
                File.Move(temporary, SavePath);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(exception.Message);
            error = "Local storage could not save this change.";
        }
        completed(error);
    }
#endif

    public void Load(Action<List<DictionaryDrawing>, string> completed)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Query("load", "", reply => completed(reply.entries, reply.error));
#else
        Data data;
        try
        {
            data = Read();
        }
        catch (Exception exception)
        {
            Debug.LogWarning(exception.Message);
            completed(null, "Local storage could not load the dictionary.");
            return;
        }
        completed(data.entries, null);
#endif
    }

    public void Add(DictionaryDrawing drawing, Action<string> completed)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Query("add", JsonUtility.ToJson(drawing), reply => completed(reply.error));
#else
        Write(data => data.entries.Add(drawing), completed);
#endif
    }

    public void SetTranslation(string id, string translation, Action<string> completed)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Query("translate", JsonUtility.ToJson(new Translation { id = id, translation = translation }),
            reply => completed(reply.error));
#else
        Write(data =>
        {
            var drawing = data.entries.Find(entry => entry.id == id);
            if (drawing == null)
                throw new InvalidDataException("This drawing could not be found.");
            drawing.translation = translation;
        }, completed);
#endif
    }
}
