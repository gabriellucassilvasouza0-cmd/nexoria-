#if UNITY_EDITOR
using Nexoria.App;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nexoria.EditorTools
{
    public static class CreatePrototypeScene
    {
        [MenuItem("Nexoria/Criar cena do protótipo")]
        public static void Create()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject go = new GameObject("ArenaBootstrap");
            go.AddComponent<ArenaBootstrap>();
            System.IO.Directory.CreateDirectory("Assets/_Nexoria/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/_Nexoria/Scenes/Prototype_Arena.unity");
            AssetDatabase.Refresh();
            Debug.Log("Nexoria: cena criada em Assets/_Nexoria/Scenes/Prototype_Arena.unity. Aperte Play.");
        }
    }
}
#endif
