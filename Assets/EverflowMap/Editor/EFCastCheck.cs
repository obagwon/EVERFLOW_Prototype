// Assets/EverflowMap/Editor/EFCastCheck.cs
// 메뉴: EVERFLOW > 능력 안 써질 때 점검 (플레이 중)
//
// 플레이 중에 캐릭터를 대상 앞에 세워 두고 '점검'을 누르면,
// 가장 가까운 능력 대상(EF1123Target) 기준으로 능력이 안 나가는 이유를 하나씩 보여 줍니다.
//   1) 능력 종류  2) 거리(10m)  3) 조작 발판 반경·높이  4) 시야(무엇이 가로막는지)
// Hierarchy에서 대상을 선택해 두면 그 대상을 점검.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;

public class EFCastCheck : EditorWindow
{
    string report = "플레이 중에 캐릭터를 대상 앞에 세우고 '점검'을 누르세요.";
    Vector2 scroll;
    static readonly string[] Abil = { "BLOOM", "FREEZE", "FLOW" };

    [MenuItem("EVERFLOW/능력 안 써질 때 점검 (플레이 중)")]
    static void Open() { var w = GetWindow<EFCastCheck>(true, "능력 점검"); w.minSize = new Vector2(440, 320); }

    void OnGUI()
    {
        if (GUILayout.Button("점검", GUILayout.Height(28))) report = Check();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField(report, new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true });
        EditorGUILayout.EndScrollView();
    }

    string Check()
    {
        if (!Application.isPlaying) return "<color=#e05555>플레이 중에만 점검할 수 있어요.</color>";
        var player = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(m => m.GetType().Name == "EFMapPlayer");
        if (!player) return "플레이어(EFMapPlayer)를 못 찾았어요.";
        var targets = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == "EF1123Target").ToList();
        MonoBehaviour tgt = null;
        if (Selection.activeGameObject) tgt = Selection.activeGameObject.GetComponentsInParent<MonoBehaviour>(true).FirstOrDefault(m => m.GetType().Name == "EF1123Target");
        Vector3 pp = player.transform.position;
        if (!tgt) tgt = targets.OrderBy(t => Vector3.Distance(t.transform.position, pp)).FirstOrDefault();
        if (!tgt) return "능력 대상이 없어요.";

        var so = new SerializedObject(tgt);
        int ability = so.FindProperty("ability").intValue;
        var station = so.FindProperty("station").objectReferenceValue as Transform;
        float radius = so.FindProperty("stationRadius").floatValue;
        int course = so.FindProperty("course").intValue, order = so.FindProperty("order").intValue;
        string title = so.FindProperty("title").stringValue;
        var sb = new StringBuilder($"<b>{tgt.name}</b> ({title})  필요한 능력: <b>{(ability >= 0 && ability < 3 ? Abil[ability] : ability.ToString())}</b>, 코스 {course} 단계 {order}\n\n");

        float dist = Vector3.Distance(pp, tgt.transform.position);
        sb.AppendLine(Line(dist <= 10f, $"거리 {dist:F1}m (10m 이내)"));

        if (station)
        {
            Vector3 sc = station.position + Vector3.up;
            float h = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(sc.x, sc.z));
            float v = Mathf.Abs(pp.y - sc.y);
            sb.AppendLine(Line(h <= radius, $"조작 발판까지 가로 {h:F2}m (반경 {radius:F2}m 이내)  발판 위치 ({station.position.x:F1}, {station.position.y:F1}, {station.position.z:F1})"));
            sb.AppendLine(Line(v <= 2.1f, $"조작 발판과 높이 차 {v:F2}m (2.1m 이내)"));
        }
        else sb.AppendLine("조작 발판 없음 (발판 조건 없음)");

        // 시야: 눈높이 → 대상, 대상 콜라이더/모델 중심 둘 다
        Vector3 eye = pp + Vector3.up * 1.0f;
        var aims = new System.Collections.Generic.List<(string, Vector3)> { ("대상 위치", tgt.transform.position) };
        var rs = tgt.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); aims.Add(("대상 모델 중심", b.center)); }
        foreach (var (lab, a) in aims)
        {
            var hits = Physics.RaycastAll(eye, (a - eye).normalized, Vector3.Distance(eye, a), ~0, QueryTriggerInteraction.Ignore)
                .Where(x => !x.collider.transform.IsChildOf(player.transform) && !x.collider.transform.IsChildOf(tgt.transform))
                .OrderBy(x => x.distance).ToList();
            sb.AppendLine(Line(hits.Count == 0, $"시야 → {lab}: " + (hits.Count == 0 ? "막힘 없음" :
                "막힘: " + string.Join(", ", hits.Take(3).Select(x => $"{Path(x.collider.transform)} ({x.distance:F1}m)")))));
        }
        sb.AppendLine("\n빨간 줄이 원인이에요. 모두 초록인데도 안 되면: 능력 종류 선택(1/2/3), 코스 순서(앞 단계 먼저), 이미 사용한 대상인지 확인.");
        return sb.ToString();
    }

    static string Line(bool ok, string s) => (ok ? "<color=#5cb85c>✓</color> " : "<color=#e05555>✗</color> ") + s;
    static string Path(Transform t) { var p = t.name; if (t.parent) p = t.parent.name + "/" + p; return p; }
}
