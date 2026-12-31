using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RallyCar.EditorTools
{
    /// <summary>Opens the game scene when the project starts on an empty, unsaved scene.</summary>
    [InitializeOnLoad]
    static class OpenGameScene
    {
        const string ScenePath = "Assets/RallyCar/Scenes/RallyCar.unity";
        const string DoneKey = "RallyCar.SceneOpened";

        static OpenGameScene() { EditorApplication.delayCall += OpenOnce; }

        static void OpenOnce()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(DoneKey, false)) return;
            SessionState.SetBool(DoneKey, true);
            Scene active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
