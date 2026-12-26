// unity/Port/Assets/Port/Editor/PortUiSetup.cs
//
// 生成 UI Toolkit 元界面所需的资产并挂进 Port.unity：
//   Assets/Port/UI/UnityDefaultRuntimeTheme.tss   （默认运行时主题，文本资产）
//   Assets/Port/UI/PortPanelSettings.asset        （PanelSettings，1920×1080 缩放）
//   Port.unity 增加 PortMetaUi 物体（UIDocument + PortMetaUi）
//
// 菜单：Stronghold/UI/重建元界面 (P1)
// 批处理：Unity.exe -batchmode -nographics -quit -projectPath unity/Port \
//           -executeMethod Stronghold.Port.Editor.PortUiSetup.Build
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stronghold.Port.Editor
{
    public static class PortUiSetup
    {
        const string UiDir = "Assets/Port/UI";
        const string ThemePath = UiDir + "/UnityDefaultRuntimeTheme.tss";
        const string PanelPath = UiDir + "/PortPanelSettings.asset";
        const string ScenePath = "Assets/Port/Scenes/Port.unity";
        const string UiScenePath = "Assets/Port/Scenes/PortUi.unity";

        [MenuItem("Stronghold/UI/重建元界面 (P1)")]
        public static void Build()
        {
            Directory.CreateDirectory(UiDir);
            if (!File.Exists(ThemePath))
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null)
            {
                Debug.LogError("[PortUiSetup] 主题导入失败：" + ThemePath);
                return;
            }

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.sortingOrder = 100;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();

            // 1) 主场景：元界面覆盖在战斗演示之上（ESC 收起）
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var go = GameObject.Find("PortMetaUi");
            if (go == null) go = new GameObject("PortMetaUi");
            var doc = Attach(go, panel);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            // 2) 独立元界面场景：只放 UI，方便单独查看 / 截图
            var uiScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.028f, 0.047f, 1f);
            cam.orthographic = true;
            var uiGo = new GameObject("PortMetaUi");
            Attach(uiGo, panel);
            EditorSceneManager.SaveScene(uiScene, UiScenePath);

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("PORT UI OK (" + ScenePath + " + " + UiScenePath + ", panel="
                + (doc.panelSettings != null ? doc.panelSettings.name : "null") + ")");
        }

        static UIDocument Attach(GameObject go, PanelSettings panel)
        {
            var doc = go.GetComponent<UIDocument>();
            if (doc == null) doc = go.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            // 直接赋值在批处理里偶发不落盘，再用 SerializedObject 写一遍（字段名 m_PanelSettings）。
            var so = new SerializedObject(doc);
            var prop = so.FindProperty("m_PanelSettings");
            if (prop != null)
            {
                prop.objectReferenceValue = panel;
                var order = so.FindProperty("m_SortingOrder");
                if (order != null) order.intValue = 100;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (go.GetComponent<PortMetaUi>() == null) go.AddComponent<PortMetaUi>();
            return doc;
        }
    }
}
