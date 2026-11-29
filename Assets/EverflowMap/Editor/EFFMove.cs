// Assets/EverflowMap/Editor/EFFMove.cs
// 메뉴: EVERFLOW > F 도약 꽃 옮기기 (돌 → 바위)
//
// [첫 번째 돌] 위에 도약 꽃(F flower bed: 꽃 모델 + 점프대 판정)을 올리고,
// [두 번째 바위] 꼭대기에 별을 올립니다. 꽃 조작 발판(F flower approach)도 같이 옮김.
// - 스크립트 연결된 오브젝트는 이름·연결 그대로, 위치만 이동
// - 바위에 콜라이더가 없으면 메시 콜라이더 추가 (밟을 수 있게)
// - 옛 돌 선반·나무·바위 장식은 끔(지우지 않음)
// - 점프 점검: 꽃 판에서 위로 5m 튀어 오름 → 바위 꼭대기까지 높이·거리 확인
// 전부 Ctrl+Z 가능.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Text;

public class EFFMove : EditorWindow
{
    GameObject stone, rock;
    bool hideOld = true, moveSteps = false;
    float starLift = 0.6f;
    string report = "";
    Vector2 scroll;

    const float JumpUp = 5f;        // EF1123World.jumpFlowerHeight
    const float MaxUp = 4.5f;       // 여유 두고 이 높이까지 OK
    const float MaxSide = 5.0f;     // 옆으로 이 거리까지 OK

    [MenuItem("EVERFLOW/F 도약 꽃 옮기기 (돌 → 바위)")]
    static void Open()
    {
        var w = GetWindow<EFFMove>(true, "F 도약 꽃 옮기기");
        w.minSize = new Vector2(420, 380);
        var sel = Selection.gameObjects;
        if (sel.Length >= 2) { w.stone = sel[0]; w.rock = sel[1]; }
    }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("첫 번째 돌(꽃 놓을 곳)과 두 번째 바위(별 놓을 곳)를 끌어다 넣으세요.", MessageType.Info);
        stone = (GameObject)EditorGUILayout.ObjectField("첫 번째 돌 (꽃)", stone, typeof(GameObject), true);
        rock = (GameObject)EditorGUILayout.ObjectField("두 번째 바위 (별)", rock, typeof(GameObject), true);
        starLift = EditorGUILayout.Slider("별 띄우는 높이", starLift, 0.3f, 1.5f);
        hideOld = EditorGUILayout.ToggleLeft("옛 돌 선반·앞 나무·바위 장식 끄기", hideOld);
        moveSteps = EditorGUILayout.ToggleLeft("별 먹으면 나오는 '돌아오는 계단'도 별 따라 같이 옮기기 (방향은 그대로)", moveSteps);
        EditorGUILayout.BeginHorizontal();
        GUI.enabled = stone && rock;
        if (GUILayout.Button("점검만", GUILayout.Height(26))) report = Plan(false);
        if (GUILayout.Button("옮기기", GUILayout.Height(26))) report = Plan(true);
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField(report, new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true });
        EditorGUILayout.EndScrollView();
    }

    string Plan(bool apply)
    {
        var sb = new StringBuilder();
        var bed = Find("F flower bed"); var surf = Find("F jump stand surface"); var appr = Find("F flower approach");
        var star = Find("F jump flower reward star");
        if (!bed || !surf || !appr || !star) return "F 퍼즐 오브젝트를 못 찾았어요 (F flower bed / F jump stand surface / F flower approach / F jump flower reward star).";

        if (apply) Undo.SetCurrentGroupName("F 도약 꽃 옮기기");
        EnsureCollider(stone, apply, sb); EnsureCollider(rock, apply, sb);
        Physics.SyncTransforms();

        // 꼭대기 점
        Vector3 top1 = Top(stone), top2 = Top(rock);
        sb.AppendLine($"첫 번째 돌 꼭대기: {top1.y:F2}   두 번째 바위 꼭대기: {top2.y:F2}");

        // 꽃: 꽃 판 윗면이 원래 bed 원점보다 얼마나 위인지 유지
        float padAbove = SurfaceTop(surf) - bed.position.y;
        Vector3 newBed = top1;
        Vector3 newPadTop = newBed + Vector3.up * padAbove;

        // 점프 점검
        float up = top2.y - newPadTop.y;
        float side = Vector2.Distance(new Vector2(newBed.x, newBed.z), new Vector2(top2.x, top2.z));
        bool okUp = up <= MaxUp, okSide = side <= MaxSide;
        sb.AppendLine($"점프: 꽃 판({newPadTop.y:F2}) → 바위 꼭대기  위로 {up:F2}m {(okUp ? "OK" : $"<color=#e05555>너무 높음 (최대 {MaxUp}m)</color>")}" +
                      $" / 옆으로 {side:F2}m {(okSide ? "OK" : $"<color=#e05555>너무 멂 (최대 {MaxSide}m)</color>")}");
        if (up < 1.2f) sb.AppendLine("<color=#e0a030>바위가 꽃 판보다 1.2m도 안 높아서 꽃 없이 그냥 점프로 올라갈 수 있어요.</color>");

        // 조작 발판: 꽃에서 바위 반대쪽으로 2m, 그 아래 땅이 꽃 높이와 1.5m 이상 다르면 꽃 자리로
        Vector3 away = new Vector3(newBed.x - top2.x, 0, newBed.z - top2.z).normalized;
        Vector3 cand = newBed + away * 2f;
        float g = Ground(cand, newBed.y + 2f);
        Vector3 newAppr = Mathf.Abs(g - newBed.y) <= 1.5f ? new Vector3(cand.x, g, cand.z) : newBed;
        sb.AppendLine($"꽃 조작 발판: {(newAppr == newBed ? "돌 위 꽃 자리 (주변 땅이 너무 낮거나 높음)" : "꽃 앞 2m 땅")}  높이 {newAppr.y:F2}");

        Vector3 newStar = top2 + Vector3.up * starLift;
        Vector3 starDelta = newStar - star.position;

        if (apply)
        {
            Move(bed, newBed); Move(appr, newAppr); Move(star, newStar);
            if (moveSteps) { var st = Find("F stone steps to west field"); if (st) { Undo.RecordObject(st, "F"); st.position += starDelta; sb.AppendLine("돌아오는 계단도 별 따라 이동 → 꼭 내려가지는지 확인하세요."); } }
            if (hideOld)
                foreach (var n in new[] { "F stone shelf", "F shelf front timber", "F ledge rock", "F rock under the stone shelf" })
                    foreach (var t in FindAll(n)) { Undo.RecordObject(t.gameObject, "F"); t.gameObject.SetActive(false); }
            sb.AppendLine("\n<b>옮겼어요.</b> 플레이해서: 돌 위에서 BLOOM → 꽃 위에서 Space → 바위에 닿는지 확인.");
            if (!moveSteps) sb.AppendLine("돌아오는 계단(별 먹으면 나타남)은 그대로예요. 바위에서 내려올 길을 따로 만들거나 계단을 옮겨 주세요.");
        }
        else sb.AppendLine("\n(점검만 했어요. '옮기기'를 누르면 적용)");
        return sb.ToString();
    }

    static void Move(Transform t, Vector3 p) { Undo.RecordObject(t, "F 도약 꽃 옮기기"); t.position = p; }

    static void EnsureCollider(GameObject g, bool apply, StringBuilder sb)
    {
        if (g.GetComponentsInChildren<Collider>().Length > 0) return;
        if (!apply) { sb.AppendLine($"{g.name}: 콜라이더 없음 → 옮기기 때 메시 콜라이더 추가"); return; }
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>())
        {
            var mc = Undo.AddComponent<MeshCollider>(mf.gameObject); mc.sharedMesh = mf.sharedMesh;
        }
        sb.AppendLine($"{g.name}: 메시 콜라이더 추가");
    }

    // 오브젝트의 가장 높은 밟는 점 (위에서 아래로 여러 점 쏴서 가장 높은 곳)
    static Vector3 Top(GameObject g)
    {
        var cols = g.GetComponentsInChildren<Collider>();
        var b = cols.Length > 0 ? cols[0].bounds : g.GetComponentInChildren<Renderer>().bounds;
        foreach (var c in cols) b.Encapsulate(c.bounds);
        Vector3 best = new Vector3(b.center.x, b.max.y, b.center.z); float bestY = float.NegativeInfinity;
        for (int i = 0; i <= 6; i++) for (int j = 0; j <= 6; j++)
        {
            var p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.15f + 0.7f * i / 6f), b.max.y + 2f, Mathf.Lerp(b.min.z, b.max.z, 0.15f + 0.7f * j / 6f));
            foreach (var h in Physics.RaycastAll(p, Vector3.down, b.size.y + 4f))
                if (cols.Contains(h.collider) && h.normal.y > 0.7f && h.point.y > bestY) { bestY = h.point.y; best = h.point; }
        }
        return best;
    }

    static float SurfaceTop(Transform surf)
    {
        var c = surf.GetComponent<Collider>();
        return c ? c.bounds.max.y : surf.position.y;
    }

    static float Ground(Vector3 p, float fromY)
    {
        if (Physics.Raycast(new Vector3(p.x, fromY + 3f, p.z), Vector3.down, out var h, 40f)) return h.point.y;
        foreach (var t in Terrain.activeTerrains) return t.SampleHeight(p) + t.transform.position.y;
        return p.y;
    }

    static Transform Find(string n) => FindAll(n).FirstOrDefault();
    static System.Collections.Generic.IEnumerable<Transform> FindAll(string n) =>
        Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == n);
}
