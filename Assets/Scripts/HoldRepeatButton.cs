using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

public class HoldRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private const float InitialDelay = 0.4f;
    private const float StartInterval = 0.18f;
    private const float MinimumInterval = 0.035f;
    private const float Acceleration = 0.82f;

    private Action _action;
    private Coroutine _repeatCoroutine;

    private void OnDisable()
    {
        StopRepeating();
    }

    public void Configure(Action action)
    {
        _action = action;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        StopRepeating();
        _action?.Invoke();
        _repeatCoroutine = StartCoroutine(RepeatRoutine());
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        StopRepeating();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        StopRepeating();
    }

    private IEnumerator RepeatRoutine()
    {
        yield return new WaitForSecondsRealtime(InitialDelay);
        float interval = StartInterval;
        while (true)
        {
            _action?.Invoke();
            yield return new WaitForSecondsRealtime(interval);
            interval = Mathf.Max(MinimumInterval, interval * Acceleration);
        }
    }

    private void StopRepeating()
    {
        if (_repeatCoroutine == null) return;
        StopCoroutine(_repeatCoroutine);
        _repeatCoroutine = null;
    }
}
