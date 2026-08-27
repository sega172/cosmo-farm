using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DebugResetButton : MonoBehaviour
{
    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        if (_button != null) _button.onClick.AddListener(ResetProgress);
    }

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(ResetProgress);
    }

    public void ResetProgress()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        Scene activeScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(activeScene.name);
    }
}
