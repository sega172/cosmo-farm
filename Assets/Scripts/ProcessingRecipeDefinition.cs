using UnityEngine;

[CreateAssetMenu(fileName = "ProcessingRecipe", menuName = "CosmoFarm/ProcessingRecipe")]
public class ProcessingRecipeDefinition : ScriptableObject
{
    [SerializeField] private string _recipeId;
    [SerializeField] private string _displayName;
    [SerializeField] private ProcessingInputType _inputType;
    [SerializeField] private string _cropId;
    [SerializeField] private int _inputAmount = 5;
    [SerializeField] private int _biofuelOutput = 2;
    [SerializeField] private float _processingDuration = 12f;

    public string RecipeId => _recipeId;
    public string DisplayName => _displayName;
    public ProcessingInputType InputType => _inputType;
    public string CropId => _cropId;
    public int InputAmount => Mathf.Max(1, _inputAmount);
    public int BiofuelOutput => Mathf.Max(1, _biofuelOutput);
    public float ProcessingDuration => Mathf.Max(0.1f, _processingDuration);
}
