using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EcoQuest
{
    // Moves the girl on the Login screen down so she stands lower on the grass (same as the Ending).
    public static class LowerLoginGirl
    {
        const string LoginPath = "Assets/_EcoQuest/Scenes/Login.unity";
        const float NewY = -2.85f;

        [MenuItem("EcoQuest/Lower Login Girl")]
        static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string back = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(LoginPath, OpenSceneMode.Single);
            var girl = GameObject.Find("Tayin_Idle");
            if (girl == null) { Debug.LogWarning("Tayin_Idle not found in Login."); return; }
            Undo.RecordObject(girl.transform, "Lower Login Girl");
            var p = girl.transform.position;
            girl.transform.position = new Vector3(p.x, NewY, p.z);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Login girl moved to y " + NewY);
            if (!string.IsNullOrEmpty(back) && back != LoginPath) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
        }
    }
}
