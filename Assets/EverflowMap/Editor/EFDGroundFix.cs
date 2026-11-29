// Assets/EverflowMap/Editor/EFDGroundFix.cs
// 메뉴: EVERFLOW > D 바람종 점검 · 땅에 맞추기
//
// [점검] D의 바람종·풍차 대상마다
//   - 조작 발판(wind mark)이 땅에서 얼마나 떠 있는지/묻혔는지
//   - 발판에 선 플레이어 눈높이에서 종까지 무엇이 가로막는지 (지형·벽 등)
//   - 발판 반경 안에 실제로 설 수 있는지
//   를 Console과 창에 표시. 문제 있는 줄을 누르면 그 오브젝트로 이동.
// [땅에 맞추기] 지형을 옮긴 뒤 붕 뜬 D 오브젝트를 땅에 내려놓음 (묶음째로, 서로 위치 관계 유지)
//   A 돌 바람막이 / B 계단 / C 안쪽 수로 / 뜰(담·문·풍차·별·바람받이 등) / D01 체크포인트
//   묶음 바닥 아래 지형 높이 중 가장 낮은 곳에 맞춤 → 절대 뜨지 않음 (일부가 살짝 묻힐 수는 있음)
// 전부 Ctrl+Z 가능.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;
using System.Text;

public class EFDGroundFix : EditorWindow
{
    const string DGroup = "D | Wind chime courtyard";
    static readonly string[] Separate = { "D A | Stone windbreak", "D B | Raised timber walk", "D C | Inner stone chime", "D01 Wind chime approach" };
    static readonly string[] Skip = { "DF | Garden paving and paths", "D | Windmill blade assembly close-up" };
    const float EyeHeight = 1.4f;

    class Row { public string text; public Object obj; public bool bad; }
    List<Row> rows = new List<Row>();
    Vector2 scroll;
    float sink = 0.05f;

    [MenuItem("EVERFLOW/D 바람종 점검 · 땅에 맞추기")]
    static void Open() { var w = GetWindow<EFDGroundFix>(true, "D 점검 · 땅에 맞추기"); w.minSize = new Vector2(520, 420); }

    void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("점검", GUILayout.Height(28))) Check();
        if (GUILayout.Button("땅에 맞추기 (D 묶음별)", GUILayout.Height(28))) Snap();
        EditorGUILayout.EndHorizontal();
        if (GUILayout.Button("뜨거나 묻힌 발판만 땅 높이로 고치기")) FixStations();
        sink = EditorGUILayout.Slider(new GUIContent("살짝 묻기(m)", "바닥 틈이 안 보이게 조금 더 내림"), sink, 0f, 0.3f);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var r in rows)
        {
            var st = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true };
            if (GUILayout.Button((r.bad ? "<color=#e05555>■</color> " : "<color=#5cb85c>■</color> ") + r.text, st) && r.obj)
            { Selection.activeObject = r.obj; SceneView.lastActiveSceneView?.FrameSelected(); }
        }
        EditorGUILayout.EndScrollView();
    }

    // ───────── 점검 ─────────
    void Check()
    {
        rows.Clear();
        var d = Find(DGroup);
        if (!d) { rows.Add(new Row { text = "D 그룹을 못 찾았어요.", bad = true }); return; }
        Physics.SyncTransforms();
        var targets = d.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m && m.GetType().Name == "EF1123Target").ToList();
        var log = new StringBuilder("[D 점검]\n");
        foreach (var t in targets)
        {
            var so = new SerializedObject(t);
            var station = so.FindProperty("station")?.objectReferenceValue as Transform;
            float radius = so.FindProperty("stationRadius")?.floatValue ?? 0f;
            string title = so.FindProperty("title")?.stringValue ?? t.name;
            string head = $"<b>{t.name}</b> ({title})";
            if (!station) { Add(head + " — 조작 발판(station)이 비어 있음", t, true, log); continue; }

            // 1) 발판 아래 땅
            float ground = GroundBelow(station.position, out string what);
            float gap = station.position.y - ground;
            bool floatBad = gap > 0.6f, buried = gap < -0.4f;
            Add($"{head}\n   발판 높이 {station.position.y:F2} / 아래 땅 {ground:F2} ({what}) → " +
                (floatBad ? $"<color=#e05555>{gap:F2}m 떠 있음</color> (플레이어가 판정 높이에 못 닿을 수 있음)" :
                 buried ? $"<color=#e05555>{-gap:F2}m 묻힘</color>" : $"차이 {gap:F2}m OK"), station, floatBad || buried, log);

            // 2) 시야: 발판 위 눈높이 → 종
            Vector3 eye = new Vector3(station.position.x, Mathf.Max(station.position.y, ground) + EyeHeight, station.position.z);
            Vector3 aim = t.transform.position;
            var hits = Physics.RaycastAll(eye, (aim - eye).normalized, Vector3.Distance(eye, aim), ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.transform.IsChildOf(t.transform) && !h.collider.transform.IsChildOf(station)
                            && !(t.transform.parent && h.collider.transform.IsChildOf(t.transform.parent) && h.distance > Vector3.Distance(eye, aim) - 1.2f))
                .OrderBy(h => h.distance).ToList();
            if (hits.Count > 0)
                Add($"   <color=#e05555>시야 막힘</color>: {string.Join(", ", hits.Take(3).Select(h => $"{h.collider.name}({h.distance:F1}m)"))}  — 이게 종을 가려서 FLOW가 안 나갈 수 있음",
                    hits[0].collider.gameObject, true, log);
            else Add($"   시야 OK (거리 {Vector3.Distance(eye, aim):F1}m)", t, false, log);

            // 3) 발판 반경 안에 설 자리가 있는지 (중심 + 반경 절반 4방향)
            int ok = 0;
            foreach (var o in new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var p = station.position + o * radius * 0.5f;
                float g = GroundBelow(p, out _);
                if (Mathf.Abs(g - station.position.y) < 1.0f) ok++;
            }
            if (ok < 2) Add($"   <color=#e05555>발판 반경({radius:F1}m) 안에 설 땅이 거의 없음</color> ({ok}/5)", station, true, log);
        }
        Debug.Log(log.ToString());
    }

    void Add(string s, Object o, bool bad, StringBuilder log)
    {
        rows.Add(new Row { text = s, obj = o, bad = bad });
        log.AppendLine((bad ? "✗ " : "✓ ") + System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", ""));
    }

    // 지형 + 콜라이더 중 가장 높은 땅 (위에서 아래로)
    static float GroundBelow(Vector3 p, out string what)
    {
        what = "없음"; float best = float.NegativeInfinity;
        var t = TerrainAt(p);
        if (t) { best = t.SampleHeight(p) + t.transform.position.y; what = "지형"; }
        var hits = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h.collider is TerrainCollider) continue;
            if (h.point.y > best && h.point.y < p.y + 0.6f) { best = h.point.y; what = h.collider.name; }
        }
        return float.IsNegativeInfinity(best) ? p.y : best;
    }

    static Terrain TerrainAt(Vector3 p)
    {
        foreach (var t in Terrain.activeTerrains)
        {
            var tp = t.transform.position; var s = t.terrainData.size;
            if (p.x >= tp.x && p.x <= tp.x + s.x && p.z >= tp.z && p.z <= tp.z + s.z) return t;
        }
        return null;
    }

    // ───────── 발판 높이만 고치기 ─────────
    void FixStations()
    {
        var d = Find(DGroup); if (!d) return;
        Undo.SetCurrentGroupName("D 발판 높이");
        int n = 0; var sb = new StringBuilder();
        foreach (var t in d.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m && m.GetType().Name == "EF1123Target"))
        {
            var station = new SerializedObject(t).FindProperty("station")?.objectReferenceValue as Transform;
            if (!station) continue;
            float g = GroundBelow(station.position, out _);
            float gap = station.position.y - g;
            if (Mathf.Abs(gap) < 0.15f) continue;
            Undo.RecordObject(station, "D 발판 높이");
            station.position = new Vector3(station.position.x, g, station.position.z);
            sb.AppendLine($"{station.name}: {(gap > 0 ? "내림" : "올림")} {Mathf.Abs(gap):F2}m"); n++;
        }
        Debug.Log("[D 발판 높이]\n" + sb);
        Check();
        rows.Insert(0, new Row { text = n == 0 ? "고칠 발판이 없어요." : $"발판 {n}개 높이 고침:\n" + sb });
    }

    // ───────── 땅에 맞추기 ─────────
    void Snap()
    {
        var d = Find(DGroup);
        if (!d) return;
        Undo.SetCurrentGroupName("D 땅에 맞추기");
        rows.Clear();
        var log = new StringBuilder("[D 땅에 맞추기]\n");

        // 묶음 만들기: 따로 움직일 묶음 + 나머지(뜰) 한 묶음
        var bundles = new List<(string name, List<Transform> items)>();
        foreach (var n in Separate)
        {
            var tr = d.Cast<Transform>().FirstOrDefault(c => c.name == n);
            if (tr) bundles.Add((n, new List<Transform> { tr }));
        }
        var yard = d.Cast<Transform>().Where(c => !Separate.Contains(c.name) && !Skip.Contains(c.name)).ToList();
        bundles.Add(("뜰 (담·문·풍차·별·바람받이 등)", yard));
        // 카메라 포즈는 뜰과 같이 움직임
        var cam = d.Cast<Transform>().FirstOrDefault(c => c.name == "D | Windmill blade assembly close-up");

        foreach (var (bn, items) in bundles)
        {
            // 바닥 = 보이는 것들(켜진 렌더러) 중 가장 낮은 곳.  발판만 있는 묶음이면 그 위치
            var rends = items.SelectMany(i => i.GetComponentsInChildren<Renderer>(false)).Where(r => r.enabled).ToList();
            float baseY; List<Vector3> pts = new List<Vector3>();
            if (rends.Count > 0)
            {
                var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                baseY = b.min.y;
                // 바닥 근처(아래 0.4m 안)의 렌더러들 발자국에서 지형 높이 샘플
                foreach (var r in rends.Where(r => r.bounds.min.y < baseY + 0.4f))
                {
                    var rb = r.bounds;
                    for (int ix = 0; ix <= 2; ix++) for (int iz = 0; iz <= 2; iz++)
                        pts.Add(new Vector3(Mathf.Lerp(rb.min.x, rb.max.x, ix / 2f), 0, Mathf.Lerp(rb.min.z, rb.max.z, iz / 2f)));
                }
            }
            else { baseY = items[0].position.y; pts.Add(items[0].position); }

            float ground = float.PositiveInfinity;
            foreach (var p in pts) { var t = TerrainAt(p); if (t) ground = Mathf.Min(ground, t.SampleHeight(p) + t.transform.position.y); }
            if (float.IsPositiveInfinity(ground)) { log.AppendLine($"- {bn}: 아래 지형 없음, 건너뜀"); continue; }

            float dy = ground - sink - baseY;
            if (Mathf.Abs(dy) < 0.02f) { log.AppendLine($"- {bn}: 이미 맞음"); rows.Add(new Row { text = $"{bn}: 이미 맞음" }); continue; }
            foreach (var i in items) { Undo.RecordObject(i, "D 땅에 맞추기"); i.position += Vector3.up * dy; }
            if (bn.StartsWith("뜰") && cam) { Undo.RecordObject(cam, "D 땅에 맞추기"); cam.position += Vector3.up * dy; }
            string msg = $"{bn}: {(dy > 0 ? "위로" : "아래로")} {Mathf.Abs(dy):F2}m (바닥 {baseY:F2} → 땅 {ground:F2})";
            log.AppendLine("- " + msg); rows.Add(new Row { text = msg, obj = items[0] });
        }
        Debug.Log(log.ToString());
        rows.Add(new Row { text = "→ 이제 '점검'을 눌러 종마다 발판·시야를 확인하세요." });
    }

    static Transform Find(string n) =>
        Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == n);
}
