using UnityEditor;
using UnityEngine;

namespace DroneMaster.Station
{
    [CustomEditor(typeof(WorkshopModel))]
    public sealed class WorkshopModelEditor : Editor
    {
        private static readonly string[] Grades = { "C", "B", "A", "S" };
        private readonly GameObject[] variants = new GameObject[4];

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("등급별 모델 편집", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Prefab Mode에서 등급을 고르면 해당 모델만 켜집니다. 선택 버튼으로 Transform을 편집하세요. 게임에서는 연구 및 장착 상태에 맞춰 표시됩니다.", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying || EditorUtility.IsPersistent(target)))
            {
                DrawPart("frame", "기체");
                DrawPart("engine", "엔진");
                DrawPart("battery", "배터리");
                DrawPart("cameraModule", "카메라");
                DrawPart("payload", "부착물");
            }
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        private void DrawPart(string field, string title)
        {
            var part = serializedObject.FindProperty(field);
            int current = -1;
            for (int i = 0; i < Grades.Length; i++)
            {
                variants[i] = part.FindPropertyRelative(Grades[i]).FindPropertyRelative("root").objectReferenceValue as GameObject;
                if (!variants[i])
                {
                    EditorGUILayout.HelpBox($"{title} {Grades[i]} 모델을 연결하세요.", MessageType.Warning);
                    return;
                }
                if (variants[i].activeSelf) current = current == -1 ? i : -2;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(title, GUILayout.Width(56));
                int chosen = GUILayout.Toolbar(current < 0 ? -1 : current, Grades);
                if (chosen >= 0 && chosen != current)
                {
                    Undo.RecordObjects(variants, title + " 등급 전환");
                    for (int i = 0; i < variants.Length; i++)
                    {
                        variants[i].SetActive(i == chosen);
                        if (PrefabUtility.IsPartOfPrefabInstance(variants[i]))
                            PrefabUtility.RecordPrefabInstancePropertyModifications(variants[i]);
                    }
                    SceneView.RepaintAll();
                }
                using (new EditorGUI.DisabledScope(chosen < 0))
                    if (GUILayout.Button("선택", GUILayout.Width(48)))
                        Selection.activeGameObject = variants[chosen];
            }
        }
    }
}
