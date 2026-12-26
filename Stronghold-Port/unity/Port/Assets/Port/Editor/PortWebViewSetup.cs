// 生成 WebView PoC 场景：相机 + PortWebViewPoC（内嵌 Web 端页面）。
//
// 菜单：Stronghold/WebView/重建 PoC 场景
// 批处理：Unity.exe -batchmode -nographics -quit -projectPath unity/Port \
//           -executeMethod Stronghold.Port.Editor.PortWebViewSetup.Build
using Stronghold.Port.WebView;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortWebViewSetup
    {
        const string ScenePath = "Assets/Port/Scenes/PortWebView.unity";

        [MenuItem("Stronghold/WebView/重建 PoC 场景")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Camera", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.028f, 0.047f, 1f);

            var go = new GameObject("PortWebViewPoC");
            go.AddComponent<PortWebViewPoC>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            // 产品入口：WebView 场景启用；原生 Port 场景保留但禁用（仅开发可见）
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene("Assets/Port/Scenes/Port.unity", false),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("PORT WEBVIEW OK (" + ScenePath + ")");
        }
    }
}
