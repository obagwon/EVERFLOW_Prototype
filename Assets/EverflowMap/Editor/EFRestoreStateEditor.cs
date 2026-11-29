// Assets/EverflowMap/Editor/EFRestoreStateEditor.cs
// EFRestoreState Inspector 에 "전 상태 보기 / 후 상태 보기" 버튼 + 메뉴
using UnityEngine;
using UnityEditor;
using System.Linq;

[CustomEditor(typeof(EFRestoreState))]
public class EFRestoreStateEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var s = (EFRestoreState)target;
        if (GUILayout.Button("빈 칸 자동으로 채우기", GUILayout.Height(22))) AutoFill(s);
        GUILayout.Space(4);
        DrawDefaultInspector();
        GUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope())
        {
            GUI.backgroundColor = s.restored ? Color.white : new Color(1f, 0.85f, 0.6f);
            if (GUILayout.Button("전 상태 보기 (시든)", GUILayout.Height(30))) Set(s, false);
            GUI.backgroundColor = s.restored ? new Color(0.6f, 1f, 0.65f) : Color.white;
            if (GUILayout.Button("후 상태 보기 (회복)", GUILayout.Height(30))) Set(s, true);
            GUI.backgroundColor = Color.white;
        }
        if (GUILayout.Button("점검 (지형별로 뭐가 바뀌는지)")) Report(s);
        if (s.restored) EditorGUILayout.HelpBox("지금 '후' 상태예요. 씬 저장 전에 '전 상태 보기'로 돌려 두세요.\n꽃 디테일은 후 상태에서 칠하세요 (전 상태에선 안 보임).", MessageType.Warning);
        else if (s.flowerDetails != null && s.flowerDetails.Length > 0) EditorGUILayout.HelpBox("전 상태라 꽃 칠은 보관함에 들어가 있어요. 꽃을 칠하거나 고치려면 '후 상태 보기'를 먼저.\n(전 상태에서 새로 칠한 꽃도 다음에 '전 상태 보기'를 누르면 보관함으로 들어가요)", MessageType.Info);
    }

    [MenuItem("EVERFLOW/상태 보기: 전 (시든)")] static void MBefore() { var s = Find(); if (s) Set(s, false); }
    [MenuItem("EVERFLOW/상태 보기: 후 (회복)")] static void MAfter() { var s = Find(); if (s) Set(s, true); }
    static EFRestoreState Find()
    {
        var s = Object.FindFirstObjectByType<EFRestoreState>(FindObjectsInactive.Include);
        if (!s) EditorUtility.DisplayDialog("전/후 상태", "씬에 EFRestoreState 가 없어요.\n빈 오브젝트를 만들고 EFRestoreState 를 붙인 뒤 '빈 칸 자동으로 채우기'를 눌러 주세요.", "확인");
        return s;
    }

    static void Set(EFRestoreState s, bool after)
    {
        if (Application.isPlaying) { s.Apply(after); return; }
        if (!s.restoredLayer || !s.restoredLayer.name.Contains("restored")) MakeRestoredLayer(s);
        if (!s.stash) MakeStash(s);
        if (s.stash) Undo.RecordObject(s.stash, "상태");
        Undo.SetCurrentGroupName(after ? "후 상태 보기" : "전 상태 보기");
        Undo.RecordObject(s, "상태");
        foreach (var g in (s.afterOnly ?? new GameObject[0]).Concat(s.beforeOnly ?? new GameObject[0])) if (g) Undo.RecordObject(g, "상태");
        foreach (var rec in Object.FindObjectsByType<EFDryRecord>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { var r = rec.GetComponent<Renderer>(); if (r) Undo.RecordObject(r, "상태"); }
        var ts = EFRestoreState.AllTerrains();
        // 지형은 Undo 기록 안 함 (지형 전체를 통째로 복사해서 메모리가 터질 수 있음). 되돌리기는 '전 상태 보기' 버튼으로
        s.Apply(after);
        foreach (var t in ts) if (t.terrainData) { EditorUtility.SetDirty(t.terrainData); t.Flush(); }
        if (s.stash) { EditorUtility.SetDirty(s.stash); AssetDatabase.SaveAssetIfDirty(s.stash); }
        EditorUtility.SetDirty(s);
        SceneView.RepaintAll();
    }

    static void MakeStash(EFRestoreState s)
    {
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        const string path = "Assets/EverflowMap/EF_FlowerStash.asset";
        var st = AssetDatabase.LoadAssetAtPath<EFFlowerStash>(path);
        if (!st) { st = ScriptableObject.CreateInstance<EFFlowerStash>(); AssetDatabase.CreateAsset(st, path); AssetDatabase.SaveAssets(); }
        Undo.RecordObject(s, "보관함"); s.stash = st;
    }

    static void Report(EFRestoreState s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var t in EFRestoreState.AllTerrains())
        {
            var td = t.terrainData; if (!td) continue;
            var ls = td.terrainLayers;
            sb.AppendLine($"[{t.name}]  바닥 칸: " + string.Join(", ", ls.Select((l, i) => $"{i}:{(l ? l.name : "-")}")));
            var ps = td.detailPrototypes;
            sb.AppendLine("   디테일: " + string.Join(", ", ps.Select((p, i) => $"{i}:{(p.prototype ? p.prototype.name : p.prototypeTexture ? p.prototypeTexture.name : "-")}(h{p.maxHeight:0.##})")));
        }
        sb.AppendLine($"\nDry Layer: {(s.dryLayer ? s.dryLayer.name : "없음")} / Restored: {(s.restoredLayer ? s.restoredLayer.name : "없음")}");
        sb.AppendLine("Flower Details: " + string.Join(", ", (s.flowerDetails ?? new EFRestoreState.FlowerDetail[0]).Select(f => f.prefab ? f.prefab.name : f.texture ? f.texture.name : "빈 칸")));
        Debug.Log("[EFRestoreState 점검]\n" + sb);
        EditorUtility.DisplayDialog("전/후 상태 점검", sb.ToString(), "확인");
    }

    static void MakeRestoredLayer(EFRestoreState s)
    {
        var ls = EFRestoreState.AllTerrains().SelectMany(t => t.terrainData ? t.terrainData.terrainLayers : new TerrainLayer[0]).Where(l => l).Distinct().ToArray();
        var green = s.restoredLayer ? s.restoredLayer : ls.FirstOrDefault(l => l && l != s.dryLayer && l.name.ToLower().Contains("grass") && !l.name.ToLower().Contains("dry"));
        if (!green) { EditorUtility.DisplayDialog("전/후 상태", "초록 풀 레이어를 못 찾았어요. 'Restored Layer' 칸에 직접 넣어 주세요.", "확인"); return; }
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        string path = "Assets/EverflowMap/layer_ground_restored.terrainlayer";
        var l2 = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (!l2) { l2 = Object.Instantiate(green); AssetDatabase.CreateAsset(l2, path); }
        else EditorUtility.CopySerialized(green, l2);   // 넣어 둔 초록 레이어 내용으로 갱신
        l2.name = "layer_ground_restored"; EditorUtility.SetDirty(l2); AssetDatabase.SaveAssets();
        Undo.RecordObject(s, "회복 바닥"); s.restoredLayer = l2;
    }

    static void AutoFill(EFRestoreState s)
    {
        Undo.RecordObject(s, "자동 채우기");
        if (!s.terrain) s.terrain = Terrain.activeTerrain;
        if (!s.dryLayer) s.dryLayer = EFRestoreState.AllTerrains().SelectMany(t => t.terrainData ? t.terrainData.terrainLayers : new TerrainLayer[0]).FirstOrDefault(l => l && l.name.ToLower().Contains("dry"));
        if (!s.restoredLayer) s.restoredLayer = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/EverflowMap/layer_ground_restored.terrainlayer");
        if (!s.stash) MakeStash(s);
        // 풀 짝: 지형 디테일 목록에서 이름이 "_Dry" 로 끝나는 프리팹 → 같은 이름(_Dry 없음) 프리팹과 짝
        var pairs = (s.grass ?? new EFRestoreState.GrassPair[0]).Where(g => g != null && g.dry).ToList();
        foreach (var tt in EFRestoreState.AllTerrains()) if (tt.terrainData)
            foreach (var p in tt.terrainData.detailPrototypes)
            {
                var go = p.prototype; if (!go) continue;
                bool isDry = go.name.EndsWith("_Dry");
                var dry = isDry ? go : Prefab(go.name + "_Dry");
                var green = isDry ? Prefab(go.name.Substring(0, go.name.Length - 4)) : go;
                if (!dry || !green || dry == green || pairs.Any(x => x.dry == dry)) continue;
                var gp = new EFRestoreState.GrassPair { dry = dry, green = green };
                if (isDry) { gp.dryHealthy = p.healthyColor; gp.dryDry = p.dryColor; }
                else { gp.greenHealthy = p.healthyColor; gp.greenDry = p.dryColor; }
                pairs.Add(gp);
            }
        s.grass = pairs.ToArray();
        // 후 상태에만 보일 것: 이름에 flower/bloom/restored/꽃 이 들어간 최상위 그룹은 사용자가 직접 넣는 게 안전 → 비어 있으면 안내만
        EditorUtility.SetDirty(s);
        string miss = string.Join(", ", new (Object o, string n)[] { (s.terrain, "Terrain"), (s.dryLayer, "Dry Layer"), }.Where(x => !x.o).Select(x => x.n));
        string gl = s.grass.Length == 0 ? "풀 짝: 못 찾음 (지형 디테일에 _Dry 풀이 없어요)" : "풀 짝: " + string.Join(", ", s.grass.Select(g => $"{g.dry.name} ↔ {g.green.name}"));
        EditorUtility.DisplayDialog("전/후 상태", (miss == "" ? "채웠어요." : "못 찾은 칸: " + miss) + "\n" + gl +
            "\n\n'After Only'에 후 상태에만 보일 꽃 묶음 오브젝트를 넣어 주세요.\nRestored Layer 는 처음 '후 상태 보기'를 누를 때 초록 풀 레이어를 복사해 만들어요.", "확인");
    }
    static GameObject Prefab(string n) => AssetDatabase.FindAssets(n + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
        .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == n).Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).FirstOrDefault();
}
