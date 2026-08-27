using System;

public class BuildingContextAction
{
    public string Label { get; }
    public bool Interactable { get; }
    public Action Action { get; }
    public bool CloseMenuAfterAction { get; }

    public BuildingContextAction(string label, Action action, bool interactable = true, bool closeMenuAfterAction = true)
    {
        Label = label;
        Action = action;
        Interactable = interactable;
        CloseMenuAfterAction = closeMenuAfterAction;
    }
}
