// Assets/EverflowMap/Editor/EFDKit.cs
// 메뉴: EVERFLOW > D 전체 모델 교체 (종·풍차·문)
//       EVERFLOW > D 전체 모델 교체 되돌리기
//
// EF_D_Kit.fbx 의 조각을 D 퍼즐 오브젝트 "아래"에 붙이고, 원래 기본 도형·늘어난 모델의 렌더러만 끕니다.
// - 퍼즐 오브젝트의 위치·회전·이름·스크립트 연결·콜라이더는 그대로 → 퍼즐 동작 그대로
// - 종 3개: 종 틀(Kit_BellFrame) → "D station N chime frame", 종(Kit_Bell) → 흔들리는 종 아래 (같이 흔들림)
// - 삼날 풍차: 날개(Kit_Blade) → "Windmill blade 1~3" (꺼져 있다가 종 울릴 때 켜짐), 허브 → 회전축, 받침·기둥 → 풍차 그룹
// - 바람받이 받침·받이 판, 미닫이문(문짝 → 움직이는 문 아래), 얇은 돌 문 머리 (옛 나무 문기둥은 숨김)
// - 조준할 때 강조되는 모델(aimModels)도 새 종·새 받이 판으로 바꿔 줌
// - 문 머리 위 보석 받침(둥근 홈 3개) + 꺼진 보석은 흐리게(켜지는 보석이 잘 보이게)
// 다시 누르면 이전 키트를 지우고 새로 붙임. 되돌리기 메뉴로 원상복구.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

public static class EFDKit
{
    const string DGroup = "D | Wind chime courtyard";
    const string Prefix = "EFKit_";

    [MenuItem("EVERFLOW/D 전체 모델 교체 (종·풍차·문)")]
    static void Apply()
    {
        var d = Find(null, DGroup);
        if (!d) { Msg("D 그룹을 못 찾았어요."); return; }
        var kit = AssetDatabase.FindAssets("EF_D_Kit t:Model").Select(AssetDatabase.GUIDToAssetPath)
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).FirstOrDefault(g => g && g.name == "EF_D_Kit");
        if (!kit) { Msg("EF_D_Kit.fbx 를 Assets 안에서 못 찾았어요."); return; }

        Undo.SetCurrentGroupName("D 전체 모델 교체");
        RemoveKit(d, false);

        // 키트를 잠깐 꺼내서 조각별 행렬 + 축 보정 계산
        var tmp = (GameObject)Object.Instantiate(kit);
        tmp.transform.position = Vector3.zero;
        var pieces = new Dictionary<string, (Mesh mesh, Material[] mats, Matrix4x4 m)>();
        var o = tmp.transform.position;
        Transform ax = Deep(tmp.transform, "AxisX"), ay = Deep(tmp.transform, "AxisY"), az = Deep(tmp.transform, "AxisZ");
        var B = Matrix4x4.identity;
        if (ax && ay && az)
        {
            B.SetColumn(0, (Vector4)(ax.position - o)); B.SetColumn(1, (Vector4)(ay.position - o)); B.SetColumn(2, (Vector4)(az.position - o));
            B.SetColumn(3, new Vector4(0, 0, 0, 1));
        }
        var C = B.inverse;
        foreach (var mf in tmp.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<MeshRenderer>();
            pieces[mf.name] = (mf.sharedMesh, mr.sharedMaterials.Select(MapMat).ToArray(), C * mf.transform.localToWorldMatrix);
        }
        Object.DestroyImmediate(tmp);
        string Need(string n) => pieces.ContainsKey(n) ? null : n;
        var missing = new[] { "Kit_BellFrame", "Kit_Bell", "Kit_Blade", "Kit_Hub", "Kit_WindmillTower", "Kit_Intake", "Kit_ReceiverPlate", "Kit_GateLeaves", "Kit_GateGuide", "Kit_GateHeader" }.Select(Need).Where(x => x != null).ToList();
        if (missing.Count > 0) { Msg("키트에 없는 조각: " + string.Join(", ", missing)); return; }

        var log = new List<string>();
        GameObject Attach(string piece, Transform parent)
        {
            var (mesh, mats, m) = pieces[piece];
            var go = new GameObject(Prefix + piece.Replace("Kit_", ""));
            Undo.RegisterCreatedObjectUndo(go, "D 키트");
            go.transform.SetParent(parent, false);
            Vector3 X = m.GetColumn(0), Y = m.GetColumn(1), Z = m.GetColumn(2);
            float det = Vector3.Dot(Vector3.Cross(X, Y), Z);
            go.transform.localPosition = m.GetColumn(3);
            go.transform.localRotation = Quaternion.LookRotation(Z.normalized, Y.normalized);
            go.transform.localScale = new Vector3(det < 0 ? -X.magnitude : X.magnitude, Y.magnitude, Z.magnitude);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return go;
        }

        // ── 종 3개 ──
        for (int n = 1; n <= 3; n++)
        {
            var frame = Find(d, $"D station {n} chime frame");
            if (!frame) { log.Add($"종 틀 {n} 없음"); continue; }
            foreach (var c in frame.Cast<Transform>().Where(c => c.name == "Wood header" || c.name == "Wood upright" || c.name == "Stone foot")) Hide(c);
            Attach("Kit_BellFrame", frame);
            var swing = frame.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("D swinging bell"));
            GameObject bell = null;
            if (swing)
            {
                foreach (var c in swing.Cast<Transform>().Where(c => !c.name.StartsWith(Prefix))) Hide(c);
                bell = Attach("Kit_Bell", swing);
            }
            var target = frame.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("D wind bell"));
            if (target && bell) SetAim(target, bell);
            log.Add($"종 {n}: 틀·종 교체");
        }

        // ── 삼날 풍차 ──
        var wm = Find(d, "D | Three-blade gate windmill");
        if (wm)
        {
            foreach (var nm in new[] { "Pedestal", "Timber upright", "West brace", "East brace", "Transfer timber", "Drive shaft" })
                foreach (var c in wm.Cast<Transform>().Where(c => c.name == nm)) Hide(c);
            Attach("Kit_WindmillTower", wm);
            var rotor = Find(wm, "Gate windmill rotor");
            if (rotor)
            {
                foreach (var c in rotor.Cast<Transform>().Where(c => c.name == "Ironwood hub" || c.name == "Axle cap" || c.name == "Hub face")) Hide(c);
                Attach("Kit_Hub", rotor);
                for (int n = 1; n <= 3; n++)
                {
                    var sock = Find(rotor, $"Blade socket {n}");
                    if (!sock) continue;
                    foreach (var c in sock.Cast<Transform>().Where(c => c.name == "Socket housing" || c.name == "Empty socket")) Hide(c);
                    var blade = Find(sock, $"Windmill blade {n}");
                    if (blade)
                    {
                        foreach (var c in blade.Cast<Transform>().Where(c => !c.name.StartsWith(Prefix))) Hide(c);
                        Attach("Kit_Blade", blade);
                    }
                }
            }
            var mount = Find(wm, "Gate wind intake mount");
            if (mount)
            {
                foreach (var c in mount.Cast<Transform>().Where(c => c.name == "Wind vane shaft" || c.name == "Intake base")) Hide(c);
                Attach("Kit_Intake", mount);
                var recv = Find(mount, "D gate wind receiver");
                if (recv)
                {
                    foreach (var c in recv.Cast<Transform>().Where(c => c.name == "Wind receiver plate")) Hide(c);
                    var plate = Attach("Kit_ReceiverPlate", recv);
                    SetAim(recv, plate);
                }
            }
            log.Add("삼날 풍차: 날개 3·허브·기둥·바람받이 교체");
        }

        // ── 문 ──
        var gate = Find(d, "D sliding timber gate");
        if (gate) { foreach (Transform c in gate) if (!c.name.StartsWith(Prefix)) Hide(c); Attach("Kit_GateLeaves", gate); }
        // 문 기둥: 돌담이 이미 문틀 역할이라 새 기둥은 안 붙이고 옛 나무 기둥만 숨김 (돌담과 겹침 방지)
        foreach (var gd in d.Cast<Transform>().Where(c => c.name == "D timber gate guide"))
            foreach (Transform c in gd) if (!c.name.StartsWith(Prefix)) Hide(c);
        var head = Find(d, "D gate header");
        if (head)
        {
            foreach (Transform c in head) if (!c.name.StartsWith(Prefix)) Hide(c);
            Attach("Kit_GateHeader", head);
            if (pieces.ContainsKey("Kit_GemHolder")) Attach("Kit_GemHolder", head);
        }
        // 꺼진 보석(dark socket)은 흐리게 → 종을 울려 켜지는 보석(lit crystal)이 확 눈에 띄게
        int dimmed = 0;
        foreach (var sock in d.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("dark socket")))
            foreach (var r in sock.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<EFKitDimmed>()) continue;
                var dm = Undo.AddComponent<EFKitDimmed>(r.gameObject); dm.originals = r.sharedMaterials;
                Undo.RecordObject(r, "D 키트"); r.sharedMaterials = r.sharedMaterials.Select(Dim).ToArray(); dimmed++;
            }
        if (dimmed > 0) log.Add($"꺼진 보석 {dimmed}개 흐리게");
        log.Add("문: 문짝·돌 머리 교체 (옛 나무 문기둥은 숨김)");

        Msg("D 모델 교체 완료\n- " + string.Join("\n- ", log) + "\n\n원래 오브젝트는 렌더러만 꺼졌어요(콜라이더·스크립트 그대로).\n담·바람막이·수로는 '늘어난 돌·나무 모델 고치기'로 같이 정리하세요.");
    }

    [MenuItem("EVERFLOW/D 전체 모델 교체 되돌리기")]
    static void Revert()
    {
        var d = Find(null, DGroup); if (!d) return;
        Undo.SetCurrentGroupName("D 모델 교체 되돌리기");
        RemoveKit(d, true);
        Msg("되돌렸어요.");
    }

    static void RemoveKit(Transform d, bool restore)
    {
        foreach (var t in d.GetComponentsInChildren<Transform>(true).Where(t => t && t.name.StartsWith(Prefix)).ToList())
            if (t) Undo.DestroyObjectImmediate(t.gameObject);
        if (!restore) return;
        foreach (var dm in d.GetComponentsInChildren<EFKitDimmed>(true).ToList())
        {
            var r = dm.GetComponent<Renderer>();
            if (r && dm.originals != null) { Undo.RecordObject(r, "되돌리기"); r.sharedMaterials = dm.originals; }
            Undo.DestroyObjectImmediate(dm);
        }
        foreach (var h in d.GetComponentsInChildren<EFKitHidden>(true).ToList())
        {
            foreach (var r in h.renderers) if (r) { Undo.RecordObject(r, "되돌리기"); r.enabled = true; }
            if (h.aimOwner && h.aimBackup != null)
            {
                var so = new SerializedObject(h.aimOwner); var p = so.FindProperty("aimModels");
                if (p != null) { p.arraySize = h.aimBackup.Length; for (int i = 0; i < h.aimBackup.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = h.aimBackup[i]; so.ApplyModifiedProperties(); }
            }
            Undo.DestroyObjectImmediate(h);
        }
    }

    // 렌더러만 끄고 기록
    static void Hide(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !r.name.StartsWith(Prefix)).ToArray();
        if (rs.Length == 0) return;
        var h = t.GetComponent<EFKitHidden>();
        if (h == null) h = Undo.AddComponent<EFKitHidden>(t.gameObject);
        h.renderers = (h.renderers ?? new Renderer[0]).Concat(rs).Distinct().ToArray();
        foreach (var r in rs) { Undo.RecordObject(r, "D 키트"); r.enabled = false; }
    }

    // 조준 강조 모델을 새 모델로
    static void SetAim(Transform targetGo, GameObject model)
    {
        var tgt = targetGo.GetComponents<MonoBehaviour>().FirstOrDefault(m => m && m.GetType().Name == "EF1123Target");
        if (!tgt) return;
        var so = new SerializedObject(tgt); var p = so.FindProperty("aimModels");
        if (p == null || !p.isArray) return;
        var backup = Enumerable.Range(0, p.arraySize).Select(i => p.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        var h = targetGo.GetComponent<EFKitHidden>();
        if (h == null) h = Undo.AddComponent<EFKitHidden>(targetGo.gameObject);
        if (h.aimBackup == null || h.aimBackup.Length == 0) { h.aimOwner = tgt; h.aimBackup = backup; }
        Object sample = backup.FirstOrDefault(x => x);
        Object val = sample is GameObject ? (Object)model : sample is Transform ? model.transform : sample is Renderer || sample == null ? model.GetComponent<Renderer>() : (Object)model;
        Undo.RecordObject(tgt, "D 키트");
        p.arraySize = 1; p.GetArrayElementAtIndex(0).objectReferenceValue = val;
        so.ApplyModifiedProperties();
    }

    // 흐린(꺼진) 보석 재질: 색 40%, 발광 끔
    static Material Dim(Material m)
    {
        if (!m) return m;
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap/Materials")) AssetDatabase.CreateFolder("Assets/EverflowMap", "Materials");
        string path = $"Assets/EverflowMap/Materials/{m.name}_Dim.mat";
        var d = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (d) return d;
        d = new Material(m);
        foreach (var prop in new[] { "_BaseColor", "_Color" })
            if (d.HasProperty(prop)) { var c = d.GetColor(prop); d.SetColor(prop, new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.4f, c.a)); }
        if (d.HasProperty("_EmissionColor")) d.SetColor("_EmissionColor", Color.black);
        d.DisableKeyword("_EMISSION");
        AssetDatabase.CreateAsset(d, path);
        return d;
    }

    static Material MapMat(Material m)
    {
        string n = m ? m.name.ToLower() : "";
        if (n.Contains("bronze")) return Bronze();
        if (n.Contains("wood")) return ByTexture("WoodenWall", "EF_WoodenWall") ?? m;
        if (n.Contains("windmill")) return ByTexture("Windmill", "EF_D_Stone") ?? m;
        return m;
    }

    static Material ByTexture(string texName, string fallbackName)
    {
        var tex = AssetDatabase.FindAssets(texName + " t:Texture2D").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == texName)
            .Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).FirstOrDefault();
        if (!tex) return null;
        foreach (var g in AssetDatabase.FindAssets("t:Material"))
        {
            var mm = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (mm && mm.mainTexture == tex && mm.shader && mm.shader.name.Contains("Universal")) return mm;
        }
        return MakeMat(fallbackName, tex);
    }

    static Material Bronze()
    {
        const string path = "Assets/EverflowMap/Materials/EF_Bronze.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = MakeMat("EF_Bronze", null);
        m.SetColor("_BaseColor", new Color(0.42f, 0.29f, 0.14f)); m.SetFloat("_Metallic", 0.85f); m.SetFloat("_Smoothness", 0.55f);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
        return m;
    }

    static Material MakeMat(string name, Texture2D tex)
    {
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap/Materials")) AssetDatabase.CreateFolder("Assets/EverflowMap", "Materials");
        string path = $"Assets/EverflowMap/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (tex) m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", 0.15f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Transform Find(Transform root, string n)
    {
        if (root == null)
            return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == n);
        return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
    }
    static Transform Deep(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
    static void Msg(string m) => EditorUtility.DisplayDialog("D 모델 교체", m, "확인");
}
