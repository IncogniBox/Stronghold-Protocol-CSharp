// unity/Port/Assets/Port/Editor/PortUguiSetup.cs
//
// 生成 uGUI 元界面预览场景 PortUgui.unity：相机 + EventSystem + PortMetaUgui。
//
// 菜单：Stronghold/UI/重建 uGUI 元界面
// 批处理：Unity.exe -batchmode -nographics -quit -projectPath unity/Port \
//           -executeMethod Stronghold.Port.Editor.PortUguiSetup.Build
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Stronghold.Port.Editor
{
    public static class PortUguiSetup
    {
        const string ScenePath = "Assets/Port/Scenes/PortUgui.unity";

        [MenuItem("Stronghold/UI/重建 uGUI 元界面")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Camera", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.028f, 0.047f, 1f);
            cam.orthographic = true;

            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            var uiGo = new GameObject("PortMetaUgui", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            uiGo.AddComponent<PortMetaUgui>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene("Assets/Port/Scenes/Port.unity", OpenSceneMode.Single);
            Debug.Log("PORT UGUI OK (" + ScenePath + ")");
        }
    }
}
