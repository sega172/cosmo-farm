using System.Text;
using TMPro;
using UnityEngine;

public class EventUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _eventsText;
    [SerializeField] private GameObject _panelRoot;

    private bool _isSubscribed;

    private void OnEnable()
    {
        Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Start()
    {
        Subscribe();
        RefreshUI();
    }

    private void Subscribe()
    {
        if (_isSubscribed || EventManager.Instance == null) return;

        EventManager.Instance.OnEventsUpdated += RefreshUI;
        _isSubscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_isSubscribed || EventManager.Instance == null) return;

        EventManager.Instance.OnEventsUpdated -= RefreshUI;
        _isSubscribed = false;
    }

    private void RefreshUI()
    {
        if (_eventsText == null || EventManager.Instance == null) return;

        var activeEvents = EventManager.Instance.ActiveEvents;
        if (activeEvents.Count == 0)
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
            _eventsText.text = string.Empty;
            return;
        }

        if (_panelRoot != null) _panelRoot.SetActive(true);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("<b>АКТИВНЫЕ СОБЫТИЯ</b>");

        for (int i = 0; i < activeEvents.Count; i++)
        {
            var evt = activeEvents[i];
            if (evt.Config == null) continue;

            string categoryTag = evt.Config.Category == EventCategory.Mars ? "[МАРС]" : "[КОСМОС]";
            string color = !string.IsNullOrEmpty(evt.Config.ColorHex) ? evt.Config.ColorHex : "#FF9500";

            sb.AppendLine($"<color={color}>{categoryTag} <b>{evt.Config.Title}</b> ({Mathf.CeilToInt(evt.TimeRemaining)}с)</color>");
            sb.AppendLine($"<size=85%>{evt.Config.Description}</size>");
        }

        _eventsText.text = sb.ToString();
    }
}
