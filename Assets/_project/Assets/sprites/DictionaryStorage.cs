using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
internal sealed class DictionaryDrawing
{
    public string id;
    public long createdAt;
    public string png;
    public string translation;
}

/// <summary>The words of this game. They are only in memory, so every game starts with an empty dictionary.</summary>
internal sealed class DictionaryStorage : MonoBehaviour
{
    private static readonly List<DictionaryDrawing> Entries = new();

    internal static IReadOnlyList<DictionaryDrawing> Now => Entries;

    /// <summary>Counts every change, so that a saved game notices them.</summary>
    internal static int Changes { get; private set; }

    /// <summary>A new game begins.</summary>
    internal static void Clear() => Entries.Clear();

    /// <summary>Earlier versions kept the words in a file.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Begin()
    {
        Clear();
#if !UNITY_WEBGL || UNITY_EDITOR
        try
        {
            File.Delete(Path.Combine(Application.persistentDataPath, "village-dictionary.json"));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("The old dictionary file is still there: " + exception.Message);
        }
#endif
    }

    public void Load(Action<List<DictionaryDrawing>, string> completed) => completed(new List<DictionaryDrawing>(Entries), null);

    public void Add(DictionaryDrawing drawing, Action<string> completed)
    {
        Entries.Add(drawing);
        Changes++;
        completed(null);
    }

    public void SetTranslation(string id, string translation, Action<string> completed)
    {
        var drawing = Entries.Find(entry => entry.id == id);
        if (drawing != null)
            drawing.translation = translation;
        Changes++;
        completed(drawing == null ? "This drawing could not be found." : null);
    }
}
