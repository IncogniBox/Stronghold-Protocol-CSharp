// unity/Port/Assets/Port/Editor/PortUiShot.cs
//
// 元界面截图：进 Play，让 PortMetaUi 把面板渲染到 RenderTexture 并写成 port-ui.png，然后退出。
//
//   Unity.exe -batchmode -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortUiShot.Run
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortUiShot
    {
        public static void Run()
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            var outPath = Path.Combine(root, "port-ui.png");
            if (File.Exists(outPath)) File.Delete(outPath);

            EditorSceneManager.OpenScene("Assets/Port/Scenes/PortUi.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;

            bool asked = false;
            double start = EditorApplication.timeSinceStartup;
            EditorApplication.CallbackFunction tick = null;
            tick = () =>
            {
                if (!EditorApplication.isPlaying)
                {
                    EditorApplication.update -= tick;
                    bool ok = File.Exists(outPath) && new FileInfo(outPath).Length > 1000;
                    Debug.Log(ok ? "PORT UI SHOT OK" : "PORT UI SHOT MISSING");
                    EditorApplication.Exit(ok ? 0 : 1);
                    return;
                }

                if (!asked)
                {
                    var ui = Object.FindObjectOfType<PortMetaUi>();
                    if (ui != null)
                    {
                        asked = true;
                        ui.CaptureForEditor(outPath, () => EditorApplication.isPlaying = false);
                    }
                }

                if (EditorApplication.timeSinceStartup - start > 60)
                {
                    EditorApplication.update -= tick;
                    Debug.LogError("PORT UI SHOT TIMEOUT");
                    EditorApplication.Exit(1);
                }
            };
            EditorApplication.update += tick;
        }
    }
}
