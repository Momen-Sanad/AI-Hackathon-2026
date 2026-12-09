using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class DictionaryController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject dictionaryPanel;
    [SerializeField] private GameObject drawPanel;
    [SerializeField] private Button drawToggleButton;
    [SerializeField] private Button toggleButton;

    public bool IsOpen => dictionaryPanel != null && dictionaryPanel.activeSelf;

    public static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private void Awake()
    {
        if (dictionaryPanel != null)
        {
            dictionaryPanel.SetActive(false);
        }

        if (drawPanel != null)
        {
            drawPanel.SetActive(false);
        }

        if (toggleButton != null)
        {
            toggleButton.onClick.AddListener(ToggleDictionary);
        }
    }

    public void ToggleDictionary()
    {
        if (dictionaryPanel == null) return;

        bool nextState = !dictionaryPanel.activeSelf;
        dictionaryPanel.SetActive(nextState);

        if (!nextState)
        {
            if (drawPanel != null)
                drawPanel.SetActive(false);

            if (drawToggleButton != null)
                drawToggleButton.gameObject.SetActive(true);
        }
    }

    public void OpenDictionary()
    {
        if (dictionaryPanel == null) return;

        dictionaryPanel.SetActive(true);
    }

    public void CloseDictionary()
    {
        if (drawPanel != null)
            drawPanel.SetActive(false);

        if (drawToggleButton != null)
            drawToggleButton.gameObject.SetActive(true);

        if (dictionaryPanel == null) return;

        dictionaryPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(ToggleDictionary);
        }
    }
}