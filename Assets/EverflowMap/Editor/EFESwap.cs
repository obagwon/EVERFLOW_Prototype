// Assets/EverflowMap/Editor/EFESwap.cs
// 메뉴: EVERFLOW > E 나무·바위·시소 교체
//
// ① 나무·바위: 자작나무(Birch_tree2) → 참나무, 분홍 수정 바위(CrystalRock_1) → 평범한 바위
//    - 새 프리팹을 같은 자리·같은 방향에 놓고, 크기는 원래 것 높이(바위는 가장 긴 변)에 맞춤
//    - 원래 오브젝트는 지우지 않고 렌더러만 끄고 메시 콜라이더만 끔
//      → 거품 착지점(E birch landing)·발판용 박스 콜라이더 등 덧붙인 것은 그대로 동작
// ② 시소(다리): Stone ramp model / Axle model / Masonry pivot / Float barrel / Wooden connecting rod
//    - EF_E_Seesaw.fbx 조각을 원래 모델 크기(바운딩 박스)에 맞춰 같은 부모 아래 붙임 → 시소가 기울면 같이 움직임
//    - 원래 모델은 렌더러만 끔 (콜라이더·스크립트 그대로)
// 되돌리기 버튼으로 둘 다 원상복구.
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

public class EFESwap : EditorWindow
{
    const string Prefix = "EFKit_";
    const string MeshDir = "Assets/EverflowMap/KitMeshes";
    GameObject oldTree, newTree, oldRock, newRock;

    [MenuItem("EVERFLOW/E 나무·바위·시소 교체")]
    static void Open() { var w = GetWindow<EFESwap>(true, "E 나무·바위·시소 교체"); w.minSize = new Vector2(420, 330); w.AutoFill(); }

    void AutoFill()
    {
        if (!oldTree) oldTree = FindGo("Birch_tree2");
        if (!oldRock) oldRock = FindGo("CrystalRock_1");
        if (!newTree) newTree = LoadPrefab("Oak_tree1");
        if (!newRock) newRock = LoadPrefab("Rock1");
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("① 나무·바위 바꾸기", EditorStyles.boldLabel);
        oldTree = (GameObject)EditorGUILayout.ObjectField("바꿀 나무", oldTree, typeof(GameObject), true);
        newTree = (GameObject)EditorGUILayout.ObjectField("  → 새 나무 프리팹", newTree, typeof(GameObject), false);
        oldRock = (GameObject)EditorGUILayout.ObjectField("바꿀 바위", oldRock, typeof(GameObject), true);
        newRock = (GameObject)EditorGUILayout.ObjectField("  → 새 바위 프리팹", newRock, typeof(GameObject), false);
        EditorGUILayout.HelpBox("참나무는 Oak_tree1/2/3, 바위는 Rock1/Rock3 등 원하는 프리팹으로 바꿔 넣어도 돼요.", MessageType.None);
        if (GUILayout.Button("나무·바위 교체", GUILayout.Height(26)))
        {
            Undo.SetCurrentGroupName("E 나무·바위 교체");
            var log = new List<string>();
            if (oldTree && newTree) log.Add(Swap(oldTree, newTree, true));
            if (oldRock && newRock) log.Add(Swap(oldRock, newRock, false));
            Msg(string.Join("\n", log));
        }
        GUILayout.Space(10);
        EditorGUILayout.LabelField("② 돌 시소(다리) 다시 만들기", EditorStyles.boldLabel);
        if (GUILayout.Button("시소 모델 교체", GUILayout.Height(26))) Seesaw();
        GUILayout.Space(16);
        if (GUILayout.Button("되돌리기 (나무·바위·시소 전부)")) Revert();
    }

    // ───────── ① 교체 ─────────
    string Swap(GameObject old, GameObject prefab, bool isTree)
    {
        if (old.GetComponent<EFSwapRecord>()) return $"{old.name}: 이건 이미 새로 넣은 오브젝트예요.";
        if (Object.FindObjectsByType<EFSwapRecord>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(r => r.original == old))
            return $"{old.name}: 이미 교체돼 있어요 (되돌리기 후 다시).";
        var oldR = OwnRenderers(old);
        if (oldR.Length == 0) return $"{old.name}: 렌더러가 없어요.";
        Bounds ob = WorldBounds(oldR);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.transform.parent);
        Undo.RegisterCreatedObjectUndo(go, "E 교체");
        go.name = prefab.name + " (E 교체)";
        go.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
        go.transform.localScale = Vector3.one;
        var nb = WorldBounds(go.GetComponentsInChildren<Renderer>());
        float k = isTree ? ob.size.y / Mathf.Max(0.01f, nb.size.y)
                         : Max(ob.size) / Mathf.Max(0.01f, Max(nb.size));
        go.transform.localScale = Vector3.one * k;
        // 바닥 높이 맞추기 (원래 것 아래끝 = 새 것 아래끝)
        nb = WorldBounds(go.GetComponentsInChildren<Renderer>());
        go.transform.position += Vector3.up * (ob.min.y - nb.min.y);
        if (!isTree)  // 바위는 가운데도 맞춤
            go.transform.position += new Vector3(ob.center.x - nb.center.x, 0, ob.center.z - nb.center.z);

        // 콜라이더: 새 것에 없으면 메시 콜라이더 (나무는 잎 제외)
        if (!go.GetComponentsInChildren<Collider>().Any())
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (isTree && r.sharedMaterials.Any(m => m && (m.name.ToLower().Contains("leaf") || m.name.ToLower().Contains("leaves") || m.name.ToLower().Contains("foliage")))) continue;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                Undo.AddComponent<MeshCollider>(r.gameObject).sharedMesh = mf.sharedMesh;
            }

        // 원래 것: 프리팹에서 온 렌더러만 끄고 메시 콜라이더만 끔
        var rec = Undo.AddComponent<EFSwapRecord>(go);
        rec.original = old; rec.hiddenRenderers = oldR;
        rec.disabledColliders = old.GetComponentsInChildren<MeshCollider>(true).Where(c => c.enabled).ToArray();
        foreach (var r in oldR) { Undo.RecordObject(r, "E 교체"); r.enabled = false; }
        foreach (var c in rec.disabledColliders) { Undo.RecordObject(c, "E 교체"); c.enabled = false; }

        string extra = "";
        var added = old.GetComponentsInChildren<Transform>(true).Where(t => t != old.transform && PrefabUtility.IsAddedGameObjectOverride(t.gameObject)).Select(t => t.name).ToList();
        if (added.Count > 0) extra = $"\n   (덧붙인 것 그대로 둠: {string.Join(", ", added)})";
        return $"{old.name} → {go.name}  크기 ×{k:F2}{extra}";
    }

    static Renderer[] OwnRenderers(GameObject old) =>
        old.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !(PrefabUtility.IsPartOfPrefabInstance(old) && PrefabUtility.IsAddedGameObjectOverride(r.gameObject))).ToArray();

    // ───────── ② 시소 ─────────
    enum Fit { Slab, Cyl, Box }
    static readonly (string model, string piece, Fit fit, Vector3 nominal)[] SeesawParts =
    {
        ("Stone ramp model",      "Kit_SeesawSlab", Fit.Slab, new Vector3(1.2f, 0.32f, 4.65f)),
        ("Axle model",            "Kit_Axle",       Fit.Cyl,  new Vector3(0.5f, 0.5f, 3.0f)),
        ("Masonry pivot",         "Kit_Pivot",      Fit.Box,  new Vector3(1.0f, 1.0f, 0.7f)),
        ("Float barrel",          "Kit_Float",      Fit.Cyl,  new Vector3(0.75f, 0.75f, 1.0f)),
        ("Wooden connecting rod", "Kit_Rod",        Fit.Cyl,  new Vector3(0.14f, 0.14f, 2.0f)),
    };

    void Seesaw()
    {
        var kit = AssetDatabase.FindAssets("EF_E_Seesaw t:Model").Select(AssetDatabase.GUIDToAssetPath)
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).FirstOrDefault(g => g && g.name == "EF_E_Seesaw");
        if (!kit) { Msg("EF_E_Seesaw.fbx 를 Assets 안에서 못 찾았어요."); return; }
        var meshes = KitMeshes(kit);
        if (meshes == null) return;

        Undo.SetCurrentGroupName("E 시소 교체");
        var log = new List<string>();
        foreach (var (modelName, piece, fit, nom) in SeesawParts)
        {
            var model = FindGo(modelName);
            if (!model) { log.Add($"{modelName}: 없음"); continue; }
            var F = model.transform.parent;
            foreach (var t in F.Cast<Transform>().Where(t => t.name.StartsWith(Prefix)).ToList()) Undo.DestroyObjectImmediate(t.gameObject);
            var rs = model.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled || r.GetComponentInParent<EFKitHidden>()).ToArray();
            var h0 = model.GetComponent<EFKitHidden>();
            if (h0 && h0.renderers != null) rs = rs.Concat(h0.renderers.Where(r => r)).Distinct().ToArray();
            if (rs.Length == 0) { log.Add($"{modelName}: 렌더러 없음"); continue; }

            // F 의 회전만 쓴 좌표계에서 원래 모델 범위
            var M = Matrix4x4.TRS(F.position, F.rotation, Vector3.one); var Mi = M.inverse;
            var b = LocalBounds(rs, Mi);
            Vector3 s = b.size, c = b.center;
            Vector3[] axF = { F.right, F.up, F.forward };
            int v = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(Vector3.Dot(axF[i], Vector3.up))).First();
            float sgn = Mathf.Sign(Vector3.Dot(axF[v], Vector3.up));

            int zAx, yAx; float ySign = 1; Vector3 want;   // want = 조각 축(x,y,z)별 실제 크기
            Vector3 pos = c;
            if (fit == Fit.Cyl)
            {
                zAx = Enumerable.Range(0, 3).OrderByDescending(i => s[i]).First();
                yAx = zAx != v ? v : Enumerable.Range(0, 3).First(i => i != zAx); ySign = zAx != v ? sgn : 1;
                int xa = 3 - zAx - yAx; float d = (s[xa] + s[yAx]) / 2f;
                want = new Vector3(d, d, s[zAx]);
            }
            else
            {
                var hz = Enumerable.Range(0, 3).Where(i => i != v).OrderByDescending(i => s[i]).ToArray();
                yAx = v; ySign = sgn;
                if (fit == Fit.Slab)
                {
                    zAx = hz[0];
                    want = new Vector3(s[hz[1]], nom.y, s[hz[0]]);
                    pos[v] = c[v] + sgn * s[v] / 2f;          // 판 윗면 = 원래 모델 윗면
                }
                else
                {
                    zAx = hz[1];                               // 받침대: 넓은 쪽 = 조각 X
                    want = new Vector3(s[hz[0]], s[v], s[hz[1]]);
                }
            }
            int xAx = 3 - zAx - yAx;
            Vector3 Z = Vector3.zero; Z[zAx] = 1; Vector3 Y = Vector3.zero; Y[yAx] = ySign;
            var rot = Quaternion.LookRotation(Z, Y);
            Vector3 X = rot * Vector3.right; int xIdx = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(X[i])).First();

            var go = new GameObject(Prefix + piece.Replace("Kit_", ""));
            Undo.RegisterCreatedObjectUndo(go, "E 시소");
            go.transform.SetParent(F, false);
            go.transform.position = M.MultiplyPoint3x4(pos);
            go.transform.rotation = F.rotation * rot;
            Vector3 ls = F.lossyScale;
            go.transform.localScale = new Vector3(
                want.x / nom.x / Mathf.Abs(ls[xIdx]),
                want.y / nom.y / Mathf.Abs(ls[yAx]),
                want.z / nom.z / Mathf.Abs(ls[zAx]));
            var (mesh, mats) = meshes[piece];
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;

            var h = model.GetComponent<EFKitHidden>();
            if (h == null) h = Undo.AddComponent<EFKitHidden>(model);
            h.renderers = (h.renderers ?? new Renderer[0]).Concat(rs).Distinct().ToArray();
            foreach (var r in rs) { Undo.RecordObject(r, "E 시소"); r.enabled = false; }
            log.Add($"{modelName}: 교체 ({want.x:F2} × {want.y:F2} × {want.z:F2} m)");
        }
        AssetDatabase.SaveAssets();
        Msg("시소 교체\n- " + string.Join("\n- ", log) + "\n\n원래 모델은 렌더러만 꺼졌어요(콜라이더·스크립트 그대로).");
    }

    // 키트 조각 메시를 "조각 기준 좌표"로 구워서 저장 (FBX 축 보정 포함)
    Dictionary<string, (Mesh, Material[])> KitMeshes(GameObject kit)
    {
        var tmp = (GameObject)Instantiate(kit); tmp.transform.position = Vector3.zero; tmp.transform.rotation = Quaternion.identity; tmp.transform.localScale = Vector3.one;
        Transform ax = Deep(tmp.transform, "AxisX"), ay = Deep(tmp.transform, "AxisY"), az = Deep(tmp.transform, "AxisZ");
        var B = Matrix4x4.identity;
        if (ax && ay && az) { B.SetColumn(0, ax.position); B.SetColumn(1, ay.position); B.SetColumn(2, az.position); B.SetColumn(3, new Vector4(0, 0, 0, 1)); }
        var C = B.inverse;
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/EverflowMap", "KitMeshes");
        var res = new Dictionary<string, (Mesh, Material[])>();
        foreach (var mf in tmp.GetComponentsInChildren<MeshFilter>())
        {
            var m = C * mf.transform.localToWorldMatrix;
            var src = mf.sharedMesh;
            var me = new Mesh { name = mf.name };
            me.indexFormat = src.indexFormat;
            me.vertices = src.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
            var nm = m.inverse.transpose;
            me.normals = src.normals.Select(n => nm.MultiplyVector(n).normalized).ToArray();
            me.uv = src.uv;
            me.subMeshCount = src.subMeshCount;
            bool flip = m.determinant < 0;
            for (int i = 0; i < src.subMeshCount; i++)
            {
                var tri = src.GetTriangles(i);
                if (flip) for (int t = 0; t < tri.Length; t += 3) { var x = tri[t]; tri[t] = tri[t + 1]; tri[t + 1] = x; }
                me.SetTriangles(tri, i);
            }
            me.RecalculateBounds(); me.RecalculateTangents();
            string path = $"{MeshDir}/E_{mf.name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old) { EditorUtility.CopySerialized(me, old); me = old; } else AssetDatabase.CreateAsset(me, path);
            res[mf.name] = (me, mf.GetComponent<MeshRenderer>().sharedMaterials.Select(MapMat).ToArray());
        }
        DestroyImmediate(tmp);
        var miss = SeesawParts.Select(p => p.piece).Where(p => !res.ContainsKey(p)).ToList();
        if (miss.Count > 0) { Msg("키트에 없는 조각: " + string.Join(", ", miss)); return null; }
        return res;
    }

    // ───────── 되돌리기 ─────────
    void Revert()
    {
        Undo.SetCurrentGroupName("E 교체 되돌리기");
        int n = 0;
        foreach (var rec in Object.FindObjectsByType<EFSwapRecord>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList())
        {
            foreach (var r in rec.hiddenRenderers ?? new Renderer[0]) if (r) { Undo.RecordObject(r, "되돌리기"); r.enabled = true; }
            foreach (var c in rec.disabledColliders ?? new Collider[0]) if (c) { Undo.RecordObject(c, "되돌리기"); c.enabled = true; }
            Undo.DestroyObjectImmediate(rec.gameObject); n++;
        }
        foreach (var (modelName, _, _, _) in SeesawParts)
        {
            var model = FindGo(modelName); if (!model) continue;
            foreach (var t in model.transform.parent.Cast<Transform>().Where(t => t.name.StartsWith(Prefix)).ToList()) { Undo.DestroyObjectImmediate(t.gameObject); n++; }
            var h = model.GetComponent<EFKitHidden>();
            if (h) { foreach (var r in h.renderers ?? new Renderer[0]) if (r) { Undo.RecordObject(r, "되돌리기"); r.enabled = true; } Undo.DestroyObjectImmediate(h); }
        }
        Msg($"{n}개 되돌렸어요.");
    }

    // ───────── 도우미 ─────────
    static Bounds WorldBounds(IEnumerable<Renderer> rs)
    {
        Bounds b = default; bool first = true;
        foreach (var r in rs) { if (!r) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        return b;
    }
    static Bounds LocalBounds(IEnumerable<Renderer> rs, Matrix4x4 Mi)
    {
        var pts = new List<Vector3>();
        foreach (var r in rs)
        {
            var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            var mb = mf.sharedMesh.bounds; var w = r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                pts.Add(Mi.MultiplyPoint3x4(w.MultiplyPoint3x4(p)));
            }
        }
        var b = new Bounds(pts[0], Vector3.zero); foreach (var p in pts) b.Encapsulate(p); return b;
    }
    static float Max(Vector3 v) => Mathf.Max(v.x, Mathf.Max(v.y, v.z));
    static GameObject FindGo(string n) =>
        Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == n).Select(t => t.gameObject).FirstOrDefault();
    static GameObject LoadPrefab(string n) =>
        AssetDatabase.FindAssets(n + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == n).Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)).FirstOrDefault();
    static Transform Deep(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
    static void Msg(string m) => EditorUtility.DisplayDialog("E 교체", m, "확인");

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
}
