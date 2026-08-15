using UnityEngine;

[ExecuteInEditMode] // Чтобы работало и в редакторе без запуска игры
public class RotateShader6Sided : MonoBehaviour
{
    [Header("Настройки вращения скайбокса")]
    [SerializeField] private float rotationSpeed = 10f; // Скорость вращения (градусов в секунду)
    [SerializeField] private string rotationPropertyName = "_Rotation"; // Имя параметра в шейдере

    private float currentRotation = 0f;

    private void Start()
    {
        // Проверяем, что скайбокс вообще установлен
        if (RenderSettings.skybox == null)
        {
            Debug.LogWarning("Скайбокс не установлен в Render Settings!");
            enabled = false;
            return;
        }

        // Проверяем, что у скайбокса есть нужный параметр
        if (!RenderSettings.skybox.HasFloat(rotationPropertyName))
        {
            Debug.LogWarning($"В шейдере скайбокса нет параметра с именем '{rotationPropertyName}'!");
            enabled = false;
        }
    }

    private void Update()
    {
        if (RenderSettings.skybox == null) return;

        // Увеличиваем угол со временем
        currentRotation += rotationSpeed * Time.deltaTime;

        // Зацикливаем значение в диапазоне 0-360
        if (currentRotation >= 360f)
        {
            currentRotation -= 360f;
        }
        else if (currentRotation < 0f)
        {
            currentRotation += 360f;
        }

        // Применяем значение к скайбоксу
        RenderSettings.skybox.SetFloat(rotationPropertyName, currentRotation);
    }

    // Метод для установки вращения вручную (например, по кнопке)
    public void SetRotation(float angle)
    {
        currentRotation = Mathf.Repeat(angle, 360f);
        if (RenderSettings.skybox != null)
        {
            RenderSettings.skybox.SetFloat(rotationPropertyName, currentRotation);
        }
    }

    // Метод для паузы/возобновления вращения
    public void ToggleRotation(bool active)
    {
        enabled = active;
    }

    // Сброс вращения в 0
    public void ResetRotation()
    {
        currentRotation = 0f;
        if (RenderSettings.skybox != null)
        {
            RenderSettings.skybox.SetFloat(rotationPropertyName, 0f);
        }
    }

    private void OnDestroy()
    {
        // Опционально: сбрасываем вращение при выгрузке сцены
        if (RenderSettings.skybox != null)
        {
            RenderSettings.skybox.SetFloat(rotationPropertyName, 0f);
        }
    }
}