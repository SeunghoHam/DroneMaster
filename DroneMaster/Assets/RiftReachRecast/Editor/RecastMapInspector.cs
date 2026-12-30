using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace RiftReachRecast.Editor
{
    [CustomEditor(typeof(RecastMapImporter))]
    public sealed class RecastMapInspector : ScriptedImporterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("RIFT REACH   /   RECAST", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("detail"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("staticHeadquarters"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("displayDrones"));
            EditorGUILayout.HelpBox("Detail은 LOD 전환 거리와 원경 그림자를 바꿉니다. 실제 기지와 기체를 별도로 배치하면 아래 두 항목을 끄세요. Apply는 이 맵을 참조하는 모든 씬에 반영됩니다.",MessageType.Info);
            serializedObject.ApplyModifiedProperties();
            ApplyRevertGUI();
        }
    }
}
