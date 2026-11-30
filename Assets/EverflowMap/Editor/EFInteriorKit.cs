// Assets/Editor/EFInteriorKit.cs
// 풍차 내부(inside_fan) 회색 박스 퍼즐 부품 → EF_InteriorPuzzleKit 모델로 교체 + 퍼즐 위치를 새 회랑에 맞게 옮김
//   메뉴: EVERFLOW/풍차 내부/1. 퍼즐 모델 적용 (회랑·굴뚝·루버·화분)
//         EVERFLOW/풍차 내부/2. 가운데 나무를 FE 나무로
//         EVERFLOW/풍차 내부/되돌리기 (원래 프로토타입 상태로)
// 오브젝트 이름은 그대로 두고 위치만 바꿔서 팀원 스크립트 연결은 안 깨짐. 한 번에 Ctrl+Z 로도 되돌릴 수 있음.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class EFInteriorKit
{
    const string KitModel = "EF_InteriorPuzzleKit";
    const string RootName = "EF Interior puzzle kit";
    const string MatDir = "Assets/EverflowMap/Materials";
    const int IgnoreRaycast = 2;   // EF1123World 의 조준·시야 레이캐스트는 레이어 2 를 무시함

    // ---- 모델과 같은 값 (wint/kit.py) ----
    const float CZ = 0.2f, DECK = 3.01f, END = 126f, SEED_Y = 4.2f;
    const float R_CRADLE = 3.8f, CRADLE_T = 0.5f, R_PIPE = 5.35f, R_DOOR = 4.64f, DOOR_Y = 4.2f, HINGE_T = -0.42f, DOOR_W = 0.78f;
    public static float DoorRestOpen = 45f;   // 기준 자세에서 받침 쪽으로 열린 각도. 팀원 스크립트가 양쪽으로 흔들어도 0~90° 안(틀 안 뚫음)에 있게
    static readonly Vector3 FlareOut = new Vector3(-2.868f, 9.980f, 4.148f);
    static readonly Vector3 CanopySocket = new Vector3(0f, 10.27f, CZ);
    const float TreeSink = 0.8f;                                                  // 밑동(이끼 부분)을 흙 속으로 묻는 깊이
    static readonly Vector3 TreeCenter = new Vector3(0f, 0.4f - TreeSink, CZ);
    const float TreeWidth = 6.4f;
    static float TreeHeight => 10.8f + TreeSink;                                 // 묻은 만큼 키워서 수관 높이는 그대로
    public static float TreeYaw = 45f;          // 나무 방향 (잎 발판 위로 잎이 덜 걸리는 쪽). 바꾸고 싶으면 다시 실행 후 나무 Y 회전만 돌려도 됨

    static Vector3 P(float r, float deg, float y)
    {
        float a = deg * Mathf.Deg2Rad;
        return new Vector3(r * Mathf.Cos(a), y, CZ + r * Mathf.Sin(a));
    }
    static Vector3 Radial(float deg) { float a = deg * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); }

    // ---------------------------------------------------------------- 찾기
    static List<Transform> All()
    {
        return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.gameObject.scene.IsValid()).ToList();
    }
    static Transform One(List<Transform> all, string name) => all.FirstOrDefault(t => t.name == name);
    static IEnumerable<Transform> Under(List<Transform> all, string parent, string child) =>
        all.Where(t => t.name == child && t.parent && t.parent.name == parent);

    // ---------------------------------------------------------------- 재질
    static Material FindMat(string name)
    {
        foreach (var g in AssetDatabase.FindAssets(name + " t:Material"))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (System.IO.Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Material>(p);
        }
        return null;
    }
    static void EnsureDir()
    {
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/EverflowMap", "Materials");
    }
    static Material MakeLit(string name, Color c, float metal, float smooth, bool glass = false)
    {
        var m = FindMat(name);
        if (m) return m;
        EnsureDir();
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(sh) { name = name };
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
        if (glass)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(m, MatDir + "/" + name + ".mat");
        return m;
    }
    static Dictionary<string, Material> Mats()
    {
        var windmill = FindMat("Windmill");
        var d = new Dictionary<string, Material>
        {
            ["Windmill"] = windmill,
            ["EF_WallBand"] = FindMat("EF_WallBand") ?? windmill,
            ["EF_Iron"] = MakeLit("EF_Iron", new Color(0.13f, 0.13f, 0.14f), 0.6f, 0.35f),
            ["EF_Copper"] = MakeLit("EF_Copper", new Color(0.72f, 0.40f, 0.22f), 0.75f, 0.55f),
            ["EF_Glass"] = MakeLit("EF_Glass", new Color(0.80f, 0.95f, 0.92f, 0.22f), 0f, 0.95f, true),
            ["EF_Soil"] = MakeLit("EF_Soil", new Color(0.20f, 0.14f, 0.09f), 0f, 0.1f),
        };
        return d;
    }
    static void AssignMats(GameObject go, Dictionary<string, Material> mats)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var arr = r.sharedMaterials;
            for (int i = 0; i < arr.Length; i++)
            {
                string n = arr[i] ? arr[i].name.Replace(" (Instance)", "") : "";
                foreach (var kv in mats) if (kv.Value && n.StartsWith(kv.Key)) { arr[i] = kv.Value; break; }
            }
            r.sharedMaterials = arr;
        }
    }

    // ---------------------------------------------------------------- 기록
    static EFInteriorKitRecord rec;
    static void Hide(Transform t)
    {
        if (!t) return;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            if (r.enabled) { Undo.RecordObject(r, "hide"); r.enabled = false; rec.hiddenRenderers.Add(r); }
        foreach (var c in t.GetComponentsInChildren<Collider>(true))
            if (c.enabled) { Undo.RecordObject(c, "hide"); c.enabled = false; rec.disabledColliders.Add(c); }
    }
    static void HideRenderersOnly(Transform t)
    {
        if (!t) return;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            if (r.enabled) { Undo.RecordObject(r, "hide"); r.enabled = false; rec.hiddenRenderers.Add(r); }
    }
    static void Remember(Transform t)
    {
        if (rec.moved.Contains(t)) return;
        rec.moved.Add(t); rec.oldParents.Add(t.parent); rec.oldPositions.Add(t.position); rec.oldRotations.Add(t.rotation);
    }
    static void MoveTo(Transform t, Vector3 world, List<string> missing, string label)
    {
        if (!t) { missing.Add(label); return; }
        Remember(t); Undo.RecordObject(t, "move"); t.position = world;
    }

    // 새 메시를 옛 렌더러 자리(부모 기준 상자)에 꽉 맞게
    static void FitInto(Transform holder, Mesh mesh, Renderer old)
    {
        var parent = holder.parent;
        var mf = old.GetComponent<MeshFilter>();
        var mb = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one);
        var m = parent.worldToLocalMatrix * old.transform.localToWorldMatrix;
        Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f;
        for (int i = 0; i < 8; i++)
        {
            var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            var p = m.MultiplyPoint3x4(c); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p);
        }
        Vector3 oc = (mn + mx) / 2, os = mx - mn, ns = mesh.bounds.size, nc = mesh.bounds.center;
        int[] no = new[] { 0, 1, 2 }.OrderBy(i => ns[i]).ToArray();
        int[] oo = new[] { 0, 1, 2 }.OrderBy(i => os[i]).ToArray();
        var cols = new Vector3[3]; var sc = Vector3.one;
        Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
        for (int k = 0; k < 3; k++) { cols[no[k]] = ax[oo[k]]; sc[no[k]] = os[oo[k]] / Mathf.Max(ns[no[k]], 1e-4f); }
        if (Vector3.Dot(Vector3.Cross(cols[0], cols[1]), cols[2]) < 0) cols[no[0]] = -cols[no[0]];
        var q = Quaternion.LookRotation(cols[2], cols[1]);
        holder.localRotation = q; holder.localScale = sc;
        holder.localPosition = oc - q * Vector3.Scale(sc, nc);
    }

    static GameObject NewMeshObject(string name, Mesh mesh, Material[] mats, Transform parent)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "create");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        rec.created.Add(go);
        return go;
    }

    // ================================================================ 1. 적용
    [MenuItem("EVERFLOW/풍차 내부/1. 퍼즐 모델 적용 (회랑·굴뚝·루버·화분)")]
    static void Apply()
    {
        var guid = AssetDatabase.FindAssets(KitModel + " t:Model").FirstOrDefault();
        if (guid == null) { EditorUtility.DisplayDialog("풍차 내부", KitModel + ".fbx 를 Assets 에 먼저 넣어 주세요.", "확인"); return; }
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));

        var all = All();
        if (One(all, RootName))
        {
            if (!EditorUtility.DisplayDialog("풍차 내부", "이미 적용되어 있어요. 원래대로 돌린 뒤 다시 적용할까요?", "다시 적용", "취소")) return;
            Revert(); all = All();
        }
        var need = new[] { "Swinging wooden vent", "Dandelion seed", "Wilted canopy | seed socket", "Roof vent | pale oak louvers" };
        var miss = need.Where(n => !One(all, n)).ToList();
        if (miss.Count > 0) { EditorUtility.DisplayDialog("풍차 내부", "이 씬에서 못 찾은 것:\n" + string.Join("\n", miss) + "\n\ninside_fan 씬을 열고 실행해 주세요.", "확인"); return; }

        Undo.IncrementCurrentGroup(); int grp = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("풍차 내부 퍼즐 모델 적용");
        var mats = Mats();
        var missing = new List<string>();

        // 루트 + 기록
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "kit");
        rec = root.AddComponent<EFInteriorKitRecord>();

        // 모델 놓기 (원점, 회전 0)
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Undo.RegisterCreatedObjectUndo(inst, "kit");
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        AssignMats(inst, mats);
        Mesh flapMesh = null, bladeMesh = null; Material[] flapMats = null, bladeMats = null;
        foreach (Transform c in inst.transform.Cast<Transform>().ToList())
        {
            var mf = c.GetComponent<MeshFilter>(); var mr = c.GetComponent<MeshRenderer>();
            if (c.name.StartsWith("Kit_VentFlap")) { flapMesh = mf.sharedMesh; flapMats = mr.sharedMaterials; Object.DestroyImmediate(c.gameObject); continue; }
            if (c.name.StartsWith("Kit_LouverBlade")) { bladeMesh = mf.sharedMesh; bladeMats = mr.sharedMaterials; Object.DestroyImmediate(c.gameObject); continue; }
            if (c.name.StartsWith("COL_"))
            {
                Object.DestroyImmediate(mr);
                c.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                Object.DestroyImmediate(mf);
                if (c.name.Contains("Rail")) c.gameObject.layer = IgnoreRaycast;   // 난간: 몸은 막고 능력 조준은 통과
                continue;
            }
            if (c.name.StartsWith("Kit_GlassChimney") && mr) mr.shadowCastingMode = ShadowCastingMode.Off;
            if (c.name.StartsWith("Kit_Cradle") || c.name.StartsWith("Kit_Duct"))
            {
                // 받침·환풍창 틀·관: 몸은 막되, 능력 조준/시야 검사(레이어 2 제외)는 통과하도록 Ignore Raycast
                c.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                c.gameObject.layer = IgnoreRaycast;
            }
        }

        // ---- 지붕 루버: 판자 → 새 날개 (회전 부모는 그대로라 열리는 동작 같음)
        int blades = 0;
        foreach (var blade in Under(all, "Opening roof louver", "Roof blade"))
        {
            var old = blade.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => !r.name.StartsWith("Kit_"));
            if (!old || !bladeMesh) continue;
            var nb = NewMeshObject("Kit_LouverBlade", bladeMesh, bladeMats, blade);
            FitInto(nb.transform, bladeMesh, old);
            HideRenderersOnly(old.transform);
            blades++;
        }

        // ---- 환풍창: 받침대(회전용 부모) 를 새로 만들고 그 밑으로 옮김
        var vent = One(all, "Swinging wooden vent");
        // 환풍창 문 = 나무 틀 세로대에 경첩이 달린 문짝 (0.78m). 닫힘 = 틀 앞면에 붙어 관 입구를 막음.
        //  흔들림은 기준 자세 양쪽으로 똑같이 오므로, 기준 자세를 받침 쪽으로 45° 열어 둠 → 0°(닫힘)~90° 사이에서만 움직임
        var rd = Radial(END);
        var tg = new Vector3(-rd.z, 0, rd.x);                          // 회랑 접선 (각도 커지는 쪽)
        float yaw = Mathf.Atan2(rd.x, rd.z) * Mathf.Rad2Deg;        // 로컬 +z → 관 쪽
        var mountRot = Quaternion.Euler(0, yaw - DoorRestOpen, 0);
        var pivot = P(R_DOOR, END, DOOR_Y) + tg * HINGE_T;            // 경첩 (틀 왼쪽 세로대)
        var flapCenter = P(R_DOOR, END, DOOR_Y);
        var mount = new GameObject("Vent mount (EF kit)");
        Undo.RegisterCreatedObjectUndo(mount, "kit"); rec.created.Add(mount);
        mount.transform.SetParent(vent.parent, false);
        mount.transform.position = pivot; mount.transform.rotation = mountRot;
        Remember(vent);
        Undo.SetTransformParent(vent, mount.transform, "vent");
        Undo.RecordObject(vent, "vent");
        vent.localPosition = Vector3.zero; vent.localRotation = Quaternion.identity;
        foreach (Transform c in vent) if (c.name == "Hinged airflow flap" || c.name == "Hinge target") HideRenderersOnly(c);
        if (flapMesh)
        {
            var nf = NewMeshObject("Kit_VentFlap", flapMesh, flapMats, vent);
            nf.transform.localPosition = Vector3.zero; nf.transform.localRotation = Quaternion.identity;
        }

        // ---- 씨앗·받침·퍼즐 지점
        var seed = P(R_CRADLE, END, SEED_Y) + tg * CRADLE_T;
        var elbow = P(R_PIPE, END, SEED_Y);
        MoveTo(One(all, "Dandelion seed"), seed, missing, "Dandelion seed");
        var cradle = One(all, "Dry seed cradle");
        MoveTo(cradle, P(R_CRADLE, END, DECK + 0.95f) + tg * CRADLE_T, missing, "Dry seed cradle"); HideRenderersOnly(cradle);
        MoveTo(One(all, "FLOW | seed at the funnel"), seed, missing, "FLOW | seed at the funnel");
        MoveTo(One(all, "FLOW | face along the balcony duct"), P(3.55f, END + 16, DECK), missing, "FLOW | face along the balcony duct");
        MoveTo(One(all, "FREEZE | swinging vent hinge"), pivot, missing, "FREEZE | swinging vent hinge");
        MoveTo(One(all, "Vent hinge reach"), P(3.6f, END + 22, DECK), missing, "Vent hinge reach");
        MoveTo(One(all, "Retry at wind balcony"), P(4.5f, 197, DECK), missing, "Retry at wind balcony");
        MoveTo(One(all, "Vent alignment status"), flapCenter + Vector3.up * 0.55f - rd * 0.35f, missing, "Vent alignment status");

        // ---- 수관(씨앗 꽂히는 곳) 을 탑 가운데로, 딸린 빛·입자도 같이
        var canopy = One(all, "Wilted canopy | seed socket");
        var delta = CanopySocket - canopy.position;
        MoveTo(canopy, CanopySocket, missing, "Wilted canopy | seed socket");
        foreach (var n in new[] { "Seed and petal drift", "Crown daylight", "Restored crown light" })
        {
            var t = One(all, n); if (t) MoveTo(t, t.position + delta, missing, n); else missing.Add(n);
        }
        var oldTree = One(all, "Twisting wind tree");
        if (oldTree) { MoveTo(oldTree, new Vector3(0, oldTree.position.y, CZ), missing, "Twisting wind tree"); HideRenderersOnly(oldTree); }

        // ---- 씨앗 경로 7점: 받침 → 관 꺾임 → 유리 굴뚝 → 나팔 → 수관
        var toSocket = CanopySocket - FlareOut; toSocket.y = 0; toSocket.Normalize();
        var wps = new[]
        {
            seed, elbow, elbow + Vector3.up * 0.75f, new Vector3(elbow.x, 7.4f, elbow.z), new Vector3(elbow.x, 9.45f, elbow.z),
            FlareOut + toSocket * 0.3f + Vector3.up * 0.1f, CanopySocket - toSocket * 0.45f + Vector3.up * 0.18f,
        };
        for (int i = 0; i < 7; i++) MoveTo(One(all, "Seed waypoint " + (i + 1)), wps[i], missing, "Seed waypoint " + (i + 1));

        // ---- 옛 회색 박스 숨기기 (지우지 않음)
        foreach (var t in Under(all, "Wind Garden | vent balcony", "Oak landing")) Hide(t);
        foreach (var t in Under(all, "Wind Garden | vent balcony", "Oak beam")) Hide(t);
        foreach (var t in Under(all, "Wind Garden | vent balcony", "Vent opening header")) Hide(t);
        foreach (var t in Under(all, "Seed route | visible elbow and openwork chimney", "Oak beam")) Hide(t);
        Hide(One(all, "Root planter"));
        foreach (var t in Under(all, "Botanical stone detail", "Carved planter border")) Hide(t);
        foreach (var t in Under(all, "Botanical stone detail", "Twisting root feet")) Hide(t);

        Undo.CollapseUndoOperations(grp);
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        EditorUtility.DisplayDialog("풍차 내부 퍼즐 모델",
            $"적용 완료!\n- 루버 날개 {blades}장 교체\n- 환풍창 덮개·씨앗 받침·구리 관·유리 굴뚝·회랑·화분\n- 퍼즐 지점·씨앗 경로 7점 이동\n- 옛 발판·들보·화분 숨김 {rec.hiddenRenderers.Count}개\n" +
            (missing.Count > 0 ? "\n못 찾은 것 (건너뜀):\n" + string.Join("\n", missing) : "") +
            "\n\n다음: 'EVERFLOW/풍차 내부/2. 가운데 나무를 FE 나무로'\n끝나면 Ctrl+S!", "확인");
    }

    // ================================================================ 2. 나무
    [MenuItem("EVERFLOW/풍차 내부/2. 가운데 나무를 FE 나무로")]
    static void Tree()
    {
        var all = All();
        var root = One(all, RootName);
        if (!root) { EditorUtility.DisplayDialog("풍차 내부", "먼저 '1. 퍼즐 모델 적용' 을 해 주세요.", "확인"); return; }
        rec = root.GetComponent<EFInteriorKitRecord>();
        var g = AssetDatabase.FindAssets("Deciduous_tree1 t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => System.IO.Path.GetFileNameWithoutExtension(p) == "Deciduous_tree1")
                ?? AssetDatabase.FindAssets("Deciduous_tree1 t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
        if (g == null) { EditorUtility.DisplayDialog("풍차 내부", "FE 에셋의 Deciduous_tree1 을 못 찾았어요.", "확인"); return; }

        Undo.IncrementCurrentGroup(); int grp = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("풍차 내부 나무");
        var old = root.Find("EF Interior tree");
        if (old) Undo.DestroyObjectImmediate(old.gameObject);

        var wrap = new GameObject("EF Interior tree");
        Undo.RegisterCreatedObjectUndo(wrap, "tree"); rec.created.Add(wrap);
        wrap.transform.SetParent(root, false);
        wrap.transform.position = TreeCenter; wrap.transform.rotation = Quaternion.Euler(0, TreeYaw, 0);
        var tree = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(g));
        Undo.RegisterCreatedObjectUndo(tree, "tree");
        tree.transform.SetParent(wrap.transform, false);
        tree.transform.localPosition = Vector3.zero;

        // 밑동 중심을 화분 가운데로, 크기: 폭 6.4m · 높이 10.8m
        var pts = new List<Vector3>();
        foreach (var mf in tree.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh || !mf.sharedMesh.isReadable) { var b = mf.GetComponent<Renderer>().bounds; pts.Add(b.min); pts.Add(b.max); continue; }
            var m = mf.transform.localToWorldMatrix;
            foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
        }
        if (pts.Count == 0) foreach (var r in tree.GetComponentsInChildren<Renderer>(true)) { pts.Add(r.bounds.min); pts.Add(r.bounds.max); }
        float minY = pts.Min(p => p.y), maxY = pts.Max(p => p.y), h = maxY - minY;
        var basePts = pts.Where(p => p.y < minY + 0.05f * h).ToList();
        var bc = new Vector3(basePts.Average(p => p.x), minY, basePts.Average(p => p.z));
        tree.transform.position += TreeCenter - bc;
        float w = Mathf.Max(pts.Max(p => p.x) - pts.Min(p => p.x), pts.Max(p => p.z) - pts.Min(p => p.z));
        wrap.transform.localScale = new Vector3(TreeWidth / w, TreeHeight / h, TreeWidth / w);
        foreach (var c in tree.GetComponentsInChildren<Collider>(true)) Undo.DestroyObjectImmediate(c);

        var dor = Undo.AddComponent<EFDryOnRestore>(wrap);
        var light = One(all, "Restored crown light");
        if (light) dor.restoredLight = light.GetComponent<Light>();

        Undo.CollapseUndoOperations(grp);
        Selection.activeGameObject = wrap;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(wrap.scene);
        EditorUtility.DisplayDialog("풍차 내부 나무",
            "FE Deciduous_tree1 을 탑 가운데에 놓았어요 (폭 6.4m, 높이 10.8m).\n\n" +
            "지금 'EF Interior tree' 가 선택되어 있어요.\n→ 메뉴 'EVERFLOW/시든 색으로 (나무 잎·연잎 등)' 에서 '선택한 것 시들게' 를 눌러 주세요.\n" +
            "→ 퍼즐을 끝내면 (Restored crown light 가 켜지면) 자동으로 초록 잎으로 돌아와요.\n\n끝나면 Ctrl+S!", "확인");
    }

    // ================================================================ 되돌리기
    [MenuItem("EVERFLOW/풍차 내부/되돌리기 (원래 프로토타입 상태로)")]
    static void RevertMenu()
    {
        if (!EditorUtility.DisplayDialog("풍차 내부", "퍼즐 모델을 빼고 옮긴 퍼즐 오브젝트를 원래 자리로 돌릴까요?", "되돌리기", "취소")) return;
        Revert();
    }
    static void Revert()
    {
        var all = All();
        var root = One(all, RootName);
        if (!root) return;
        var r = root.GetComponent<EFInteriorKitRecord>();
        Undo.IncrementCurrentGroup(); int grp = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("풍차 내부 되돌리기");
        if (r)
        {
            for (int i = r.moved.Count - 1; i >= 0; i--)
            {
                var t = r.moved[i]; if (!t) continue;
                if (t.parent != r.oldParents[i]) Undo.SetTransformParent(t, r.oldParents[i], "revert");
                Undo.RecordObject(t, "revert");
                t.position = r.oldPositions[i]; t.rotation = r.oldRotations[i];
            }
            foreach (var x in r.hiddenRenderers) if (x) { Undo.RecordObject(x, "revert"); x.enabled = true; }
            foreach (var x in r.disabledColliders) if (x) { Undo.RecordObject(x, "revert"); x.enabled = true; }
            foreach (var g in r.created) if (g && g.transform != root && !g.transform.IsChildOf(root)) Undo.DestroyObjectImmediate(g);
        }
        Undo.DestroyObjectImmediate(root.gameObject);
        Undo.CollapseUndoOperations(grp);
    }
}
