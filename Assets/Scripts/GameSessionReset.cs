using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameSessionReset
{
    private static bool _isResetting;
    private static int _sourceSceneHandle = -1;

    public static bool IsResetting => _isResetting;

    public static bool TryBegin(Scene sourceScene)
    {
        if (_isResetting || !sourceScene.IsValid()) return false;

        _isResetting = true;
        _sourceSceneHandle = sourceScene.handle;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        return true;
    }

    public static bool IsSaveBlockedFor(Component owner)
    {
        if (!_isResetting || owner == null) return false;
        Scene ownerScene = owner.gameObject.scene;
        return !ownerScene.IsValid() || ownerScene.handle == _sourceSceneHandle;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        _sourceSceneHandle = -1;
        _isResetting = false;
    }
}
