// Assets/EverflowMap/Editor/EFDecorCleaner.cs
// 메뉴: EVERFLOW > 장식 일괄 정리 (스크립트 연결 없는 것)
//
// 씬의 모든 스크립트(MonoBehaviour)가 칸에 넣어 쓰는 오브젝트를 찾아서 "보호"하고,
// 보호된 것과 그 부모·자식, 스크립트가 붙은 것, 플레이어·카메라·조명·지형 등을 뺀
// "보이기만 하는 장식"만 골라 끄거나 지웁니다.
// - 기본은 콜라이더 있는 것(밟는 바닥·벽·계단)도 보호. 필요하면 체크 해제
// - 범위: 씬 전체 / 선택한 오브젝트 아래만
// - 끄기(추천) → 플레이 확인 → 지우기.  둘 다 Ctrl+Z 가능
// ※ 스크립트가 "이름으로" 찾는 오브젝트는 잡을 수 없어서, 처음엔 '끄기'로 플레이 확인을 권장
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

public class EFDecorCleaner : EditorWindow
{
    bool onlySelection = false;
    bool keepColliders = true;
    bool keepInactive = true;
    Vector2 scroll;
    List<GameObject> found = new List<GameObject>();
    Dictionary<string, List<GameObject>> byRoot = new Dictionary<string, List<GameObject>>();
    Dictionary<string, bool> rootOn = new Dictionary<string, bool>();
    Dictionary<string, bool> rootFold = new Dictionary<string, bool>();
    int protectedCount;

    [MenuItem("EVERFLOW/장식 일괄 정리 (스크립트 연결 없는 것)")]
    static void Open() { var w = GetWindow<EFDecorCleaner>(true, "장식 일괄 정리"); w.minSize = new Vector2(460, 480); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("스크립트가 쓰는 오브젝트(+부모·자식)는 자동으로 보호돼요.\n처음엔 '끄기'로 플레이 확인 → 괜찮으면 '지우기'.", MessageType.Info);
        onlySelection = EditorGUILayout.ToggleLeft("선택한 오브젝트 아래만 (해제하면 씬 전체)", onlySelection);
        keepColliders = EditorGUILayout.ToggleLeft("콜라이더 있는 것은 남기기 (밟는 바닥·벽·계단 보호)", keepColliders);
        keepInactive = EditorGUILayout.ToggleLeft("꺼져 있는 것은 남기기 (나중에 켜질 수 있음)", keepInactive);
        if (GUILayout.Button("찾기", GUILayout.Height(26))) Scan();

        if (found.Count > 0)
        {
            EditorGUILayout.LabelField($"보호된 오브젝트 {protectedCount}개 / 정리 후보 {found.Count}개 (그룹별로 체크)");
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var kv in byRoot.OrderByDescending(k => k.Value.Count))
            {
                EditorGUILayout.BeginHorizontal();
                rootOn[kv.Key] = EditorGUILayout.ToggleLeft($"{kv.Key}  ({kv.Value.Count})", rootOn[kv.Key], GUILayout.Width(360));
                if (GUILayout.Button("보기", GUILayout.Width(50))) { Selection.objects = kv.Value.Where(g => g).ToArray(); }
                EditorGUILayout.EndHorizontal();
                rootFold[kv.Key] = EditorGUILayout.Foldout(rootFold[kv.Key], "목록");
                if (rootFold[kv.Key])
                    foreach (var g in kv.Value.Take(200))
                        if (g && GUILayout.Button(g.name, EditorStyles.miniLabel)) { Selection.activeGameObject = g; EditorGUIUtility.PingObject(g); }
            }
            EditorGUILayout.EndScrollView();
            var chosen = Chosen();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button($"끄기 ({chosen.Count})", GUILayout.Height(28))) Apply(chosen, false);
            GUI.color = new Color(1f, 0.75f, 0.75f);
            if (GUILayout.Button($"지우기 ({chosen.Count})", GUILayout.Height(28)))
                if (EditorUtility.DisplayDialog("장식 지우기", $"{chosen.Count}개 오브젝트(자식 포함)를 지울까요?\nCtrl+Z로 되돌릴 수 있어요.", "지우기", "취소"))
                    Apply(chosen, true);
            GUI.color = Color.white;
            EditorGUILayout.EndHorizontal();
        }
    }

    List<GameObject> Chosen() => byRoot.Where(kv => rootOn[kv.Key]).SelectMany(kv => kv.Value).Where(g => g).ToList();

    void Apply(List<GameObject> list, bool delete)
    {
        Undo.SetCurrentGroupName(delete ? "장식 지우기" : "장식 끄기");
        foreach (var g in list)
        {
            if (!g) continue;
            if (delete) Undo.DestroyObjectImmediate(g);
            else { Undo.RecordObject(g, "장식 끄기"); g.SetActive(false); }
        }
        found.Clear(); byRoot.Clear();
    }

    void Scan()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();

        // 1) 보호 대상
        var prot = new HashSet<Transform>();
        foreach (var t in all)
        {
            var g = t.gameObject;
            bool hard = g.GetComponents<MonoBehaviour>().Any(m => m != null)
                        || g.GetComponent<Camera>() || g.GetComponent<Light>() || g.GetComponent<Terrain>()
                        || g.GetComponent<CharacterController>() || g.GetComponent<Rigidbody>()
                        || g.GetComponent<AudioSource>()
                        || g.GetComponent<UnityEngine.Rendering.Volume>()
                        || g.GetComponent<Canvas>() || g.GetComponent<ReflectionProbe>() || g.GetComponent<LightProbeGroup>();
            if (hard) prot.Add(t);
            foreach (var m in g.GetComponents<MonoBehaviour>())
            {
                if (m == null) continue;
                var so = new SerializedObject(m); var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var o = it.objectReferenceValue;
                    Transform rt = o is GameObject go ? go.transform : o is Component c ? c.transform : null;
                    if (rt && rt.gameObject.scene == scene) prot.Add(rt);
                }
            }
        }
        protectedCount = prot.Count;

        bool Protected(Transform t)
        {
            // 자신·조상 중 보호 → 보호 (보호된 것 안의 모델)
            for (var p = t; p; p = p.parent) if (prot.Contains(p)) return true;
            // 자손 중 보호 → 보호 (지우면 같이 사라짐)
            foreach (var d in t.GetComponentsInChildren<Transform>(true)) if (prot.Contains(d)) return true;
            if (keepColliders && t.GetComponentsInChildren<Collider>(true).Length > 0) return true;
            if (keepInactive && !t.gameObject.activeInHierarchy) return true;
            return false;
        }

        // 2) 후보: 보이는 것(렌더러) 이 있고 보호 아님 → 가능한 한 위쪽 부모로 묶기
        IEnumerable<Transform> scope = all;
        if (onlySelection)
        {
            var sel = Selection.transforms;
            scope = all.Where(t => sel.Any(s => t != s && t.IsChildOf(s)));
        }
        var cand = new HashSet<Transform>(scope.Where(t => t.GetComponentsInChildren<Renderer>(true).Length > 0 && !Protected(t)));
        var tops = cand.Where(t => !(t.parent && cand.Contains(t.parent))).ToList();

        found = tops.Select(t => t.gameObject).ToList();
        byRoot.Clear(); rootOn.Clear(); rootFold.Clear();
        foreach (var t in tops)
        {
            var key = Group(t);
            if (!byRoot.ContainsKey(key)) { byRoot[key] = new List<GameObject>(); rootOn[key] = false; rootFold[key] = false; }
            byRoot[key].Add(t.gameObject);
        }
    }

    static string Group(Transform t)
    {
        // 최상위 바로 아래 그룹 이름으로 묶음 (예: "EVERFLOW | ... / D | Wind chime courtyard")
        var chain = new List<Transform>();
        for (var p = t; p; p = p.parent) chain.Insert(0, p);
        if (chain.Count == 1) return "(최상위) " + chain[0].name;
        if (chain.Count == 2) return chain[0].name;
        return chain[0].name + " / " + chain[1].name;
    }
}
