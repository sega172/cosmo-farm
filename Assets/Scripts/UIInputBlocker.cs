using UnityEngine.EventSystems;

public static class UIInputBlocker
{
    public static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
