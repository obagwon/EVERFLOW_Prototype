// Assets/EverflowMap/Editor/EFEKit.cs
// 메뉴: EVERFLOW > E 레버·수문 철띠 모델 교체
//       EVERFLOW > E 레버·수문 철띠 모델 교체 되돌리기
//
// EF_E_Kit.fbx 조각을 E 퍼즐 오브젝트 "아래"에 붙이고, 원래 큐브·구의 렌더러만 끕니다.
// - E interaction | unlock spring : 나무 받침 + 쇠 받침틀 (Lever oak footing / Lever metal socket 숨김)
// - E lever pivot                 : 손잡이 (Lever oak handle / Lever rounded grip 숨김) → 레버가 꺾일 때 같이 움직임
// - E upper sluice | sliding gate : 앞뒤 철띠·리벳·줄고리 (Sluice strap ×2 숨김) → 수문이 올라갈 때 같이 움직임
// 위치·이름·스크립트 연결·콜라이더·줄 연결점(rope attachment)은 그대로.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

public static class EFEKit
{
    const string Prefix = "EFKit_";
    static readonly string[] Roots = { "E interaction | unlock spring", "E upper sluice | sliding gate" };

    [MenuItem("EVERFLOW/E 레버·수문 철띠 모델 교체")]
    static void Apply()
    {
        var lever = Find(null, Roots[0]); var gate = Find(null, Roots[1]);
        if (!lever && !gate) { Msg("E 레버·수문 오브젝트를 못 찾았어요."); return; }
        var kit = AssetDatabase.FindAssets("EF_E_Kit t:Model").Select(AssetDatabase.GUIDToAssetPath)
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).FirstOrDefault(g => g && g.name == "EF_E_Kit");
        if (!kit) { Msg("EF_E_Kit.fbx 를 Assets 안에서 못 찾았어요."); return; }

        Undo.SetCurrentGroupName("E 모델 교체");
        if (lever) RemoveKit(lever, false);
        if (gate) RemoveKit(gate, false);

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
        var missing = new[] { "Kit_LeverBase", "Kit_LeverArm", "Kit_GateStraps" }.Where(n => !pieces.ContainsKey(n)).ToList();
        if (missing.Count > 0) { Msg("키트에 없는 조각: " + string.Join(", ", missing)); return; }

        var log = new List<string>();
        GameObject Attach(string piece, Transform parent)
        {
            var (mesh, mats, m) = pieces[piece];
            var go = new GameObject(Prefix + piece.Replace("Kit_", ""));
            Undo.RegisterCreatedObjectUndo(go, "E 키트");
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

        if (lever)
        {
            foreach (var c in lever.Cast<Transform>().Where(c => c.name == "Lever oak footing" || c.name == "Lever metal socket")) Hide(c);
            Attach("Kit_LeverBase", lever);
            var pivot = Find(lever, "E lever pivot");
            if (pivot)
            {
                foreach (var c in pivot.Cast<Transform>().Where(c => c.name == "Lever oak handle" || c.name == "Lever rounded grip")) Hide(c);
                Attach("Kit_LeverArm", pivot);
                log.Add("레버: 받침·손잡이 교체");
            }
            else log.Add("레버: 받침만 교체 (E lever pivot 없음)");
        }
        if (gate)
        {
            foreach (var c in gate.Cast<Transform>().Where(c => c.name == "Sluice strap")) Hide(c);
            Attach("Kit_GateStraps", gate);
            log.Add("수문: 철띠 교체");
        }
        Msg("E 모델 교체 완료\n- " + string.Join("\n- ", log) + "\n\n원래 큐브·구는 렌더러만 꺼졌어요(콜라이더·스크립트 그대로).");
    }

    [MenuItem("EVERFLOW/E 레버·수문 철띠 모델 교체 되돌리기")]
    static void Revert()
    {
        Undo.SetCurrentGroupName("E 모델 교체 되돌리기");
        foreach (var n in Roots) { var r = Find(null, n); if (r) RemoveKit(r, true); }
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
        foreach (var r in rs) { Undo.RecordObject(r, "E 키트"); r.enabled = false; }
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
        Undo.RecordObject(tgt, "E 키트");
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
        if (n.Contains("iron")) return Iron();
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

    static Material Iron()
    {
        const string path = "Assets/EverflowMap/Materials/EF_Iron.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = MakeMat("EF_Iron", null);
        m.SetColor("_BaseColor", new Color(0.17f, 0.17f, 0.18f)); m.SetFloat("_Metallic", 0.8f); m.SetFloat("_Smoothness", 0.45f);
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
    static void Msg(string m) => EditorUtility.DisplayDialog("E 모델 교체", m, "확인");
}
