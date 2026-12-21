using System.Collections.Generic;
using UnityEngine;

public class DictionaryScenePriority : MonoBehaviour
{
    [SerializeField] private Transform dictionaryPanelRoot;
    [SerializeField] private int loweredSortingOrder = -100;

    private struct CanvasSnapshot
    {
        public Canvas canvas;
        public bool wasEnabled;
        public bool hadOverride;
        public int sortingOrder;
    }

    private readonly List<CanvasSnapshot> snapshots = new();
    private bool wasOpen;

    private void LateUpdate()
    {
        bool isOpen = DictionaryController.IsAnyOpen;

        if (isOpen && !wasOpen)
            LowerOtherCanvases();
        else if (!isOpen && wasOpen)
            RestoreCanvases();

        wasOpen = isOpen;
    }

    private void LowerOtherCanvases()
    {
        snapshots.Clear();
        var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            var c = canvases[i];
            if (!c) continue;

            if (dictionaryPanelRoot && (c.transform == dictionaryPanelRoot || c.transform.IsChildOf(dictionaryPanelRoot) || dictionaryPanelRoot.IsChildOf(c.transform)))
                continue;

            snapshots.Add(new CanvasSnapshot
            {
                canvas = c,
                wasEnabled = c.enabled,
                hadOverride = c.overrideSorting,
                sortingOrder = c.sortingOrder
            });

            c.overrideSorting = true;
            c.sortingOrder = loweredSortingOrder;
            c.enabled = false;
        }
    }

    private void RestoreCanvases()
    {
        for (int i = 0; i < snapshots.Count; i++)
        {
            var s = snapshots[i];
            if (!s.canvas) continue;

            s.canvas.overrideSorting = s.hadOverride;
            s.canvas.sortingOrder = s.sortingOrder;
            s.canvas.enabled = s.wasEnabled;
        }
        snapshots.Clear();
    }

    private void OnDisable()
    {
        if (wasOpen)
        {
            RestoreCanvases();
            wasOpen = false;
        }
    }
}
