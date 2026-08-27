using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class TechnologyModifier
{
    public TechnologyModifierType modifierType;
    public float multiplier = 1f;
}

[CreateAssetMenu(fileName = "TechnologyDefinition", menuName = "CosmoFarm/TechnologyDefinition")]
public class TechnologyDefinition : ScriptableObject
{
    [SerializeField] private string _technologyId;
    [SerializeField] private string _displayName;
    [SerializeField, TextArea] private string _description;
    [SerializeField] private float _cost = 50f;
    [SerializeField] private List<TechnologyModifier> _modifiers = new List<TechnologyModifier>();

    public string TechnologyId => _technologyId;
    public string DisplayName => _displayName;
    public string Description => _description;
    public float Cost => Mathf.Max(0f, _cost);
    public IReadOnlyList<TechnologyModifier> Modifiers => _modifiers;
}
