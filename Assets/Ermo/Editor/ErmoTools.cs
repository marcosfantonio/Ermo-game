using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ermo.Editor
{
    public static class ErmoTools
    {
        [MenuItem("Ermo/Open Meadow Scene")]
        public static void OpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Ermo/Scenes/Sitios.unity");
        }

        [MenuItem("Ermo/Select World Settings")]
        public static void SelectSettings()
        {
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<WorldSettings>("Assets/Ermo/Settings/MeadowWorld.asset");
        }
    }
}
