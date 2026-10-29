using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InfinityCreating.EditorTools
{
    public static class SetupScene
    {
        /// <summary>Creates Assets/Scenes/Main.unity with a camera + the Game bootstrap.</summary>
        public static void Create()
        {
            if (!Directory.Exists("Assets/Scenes")) Directory.CreateDirectory("Assets/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<AudioListener>();

            var gameGo = new GameObject("Game");
            gameGo.AddComponent<Game>();

            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");

            var list = new EditorBuildSettingsScene[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true)
            };
            EditorBuildSettings.scenes = list;

            Debug.Log("[Infinity/Creating] scene created: Assets/Scenes/Main.unity");
        }
    }
}
