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
    public static float DoorRestOpen = 0f;    // 팀원 스크립트(opensInward)가 받침 쪽으로만 열어 주므로 기준 자세 = 닫힘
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
    static Material LeafMat()
    {
        var m = FindMat("EF_StepLeaf");
        if (m) return m;
        m = MakeLit("EF_StepLeaf", Color.white, 0f, 0.25f);
        var tex = AssetDatabase.FindAssets("EF_StepLeaf t:Texture2D").Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();
        if (tex) { m.SetTexture("_BaseMap", tex); m.mainTexture = tex; EditorUtility.SetDirty(m); }
        else Debug.LogWarning("EF_StepLeaf.png 를 Assets 에 넣으면 잎 발판 재질에 텍스처가 붙어요 (EF_StepLeaf.mat 의 Base Map).");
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
            ["EF_StepLeaf"] = LeafMat(),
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
            if (!EditorUtility.DisplayDialog("풍차 내부", "이미 적용되어 있어요. 원래대로 돌린 뒤 다시 적용할까요?\n(손으로 옮기거나 크기를 바꾼 키트 부품은 처음 값으로 돌아가요)", "다시 적용", "취소")) return;
            refFixes = CaptureKitRefs(One(all, RootName));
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
        Mesh flapMesh = null, bladeMesh = null, leafMesh = null, foldMesh = null; Material[] flapMats = null, bladeMats = null, leafMats = null;
        foreach (Transform c in inst.transform.Cast<Transform>().ToList())
        {
            var mf = c.GetComponent<MeshFilter>(); var mr = c.GetComponent<MeshRenderer>();
            if (c.name.StartsWith("Kit_VentFlap")) { flapMesh = mf.sharedMesh; flapMats = mr.sharedMaterials; Object.DestroyImmediate(c.gameObject); continue; }
            if (c.name.StartsWith("Kit_LouverBlade")) { bladeMesh = mf.sharedMesh; bladeMats = mr.sharedMaterials; Object.DestroyImmediate(c.gameObject); continue; }
            if (c.name == "Kit_StepLeafFolded") { foldMesh = mf.sharedMesh; Object.DestroyImmediate(c.gameObject); continue; }
            if (c.name == "Kit_StepLeaf") { leafMesh = mf.sharedMesh; leafMats = mr.sharedMaterials; Object.DestroyImmediate(c.gameObject); continue; }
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

        int leaves = ApplyStepLeaves(all, leafMesh, foldMesh, leafMats, missing);

        // ---- 옛 회색 박스 숨기기 (지우지 않음)
        foreach (var t in Under(all, "Wind Garden | vent balcony", "Oak landing")) Hide(t);
        foreach (var t in Under(all, "Wind Garden | vent balcony", "Oak beam")) Hide(t);
        foreach (var t in Under(all, "Wind Garden | vent balcony", "Vent opening header")) Hide(t);
        foreach (var t in Under(all, "Seed route | visible elbow and openwork chimney", "Oak beam")) Hide(t);
        Hide(One(all, "Root planter"));
        foreach (var t in Under(all, "Botanical stone detail", "Carved planter border")) Hide(t);
        foreach (var t in Under(all, "Botanical stone detail", "Twisting root feet")) Hide(t);

        RestoreKitRefs(refFixes); refFixes = null;
        SyncAimCache(out _);
        Undo.CollapseUndoOperations(grp);
        Selection.activeGameObject = root;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
        EditorUtility.DisplayDialog("풍차 내부 퍼즐 모델",
            $"적용 완료!\n- 루버 날개 {blades}장, 잎 발판 {leaves}장 교체 (+ 줄기)\n- 환풍창 덮개·씨앗 받침·구리 관·유리 굴뚝·회랑·화분\n- 퍼즐 지점·씨앗 경로 7점 이동\n- 옛 발판·들보·화분 숨김 {rec.hiddenRenderers.Count}개\n" +
            (missing.Count > 0 ? "\n못 찾은 것 (건너뜀):\n" + string.Join("\n", missing) : "") +
            "\n\n다음: 'EVERFLOW/풍차 내부/2. 가운데 나무를 FE 나무로'\n끝나면 Ctrl+S!", "확인");
    }


    // 잎 발판: 연잎 → 큰 나무잎 (펴진 모습이 발판 충돌 상자와 딱 맞게) + 접힌 잎은 줄기 끝으로
    static int ApplyStepLeaves(List<Transform> all, Mesh leafMesh, Mesh foldMesh, Material[] leafMats, List<string> missing)
    {
    int leaves = 0;
    var stems = new Dictionary<string, Vector3>();
    foreach (var pair in new[] { ("01 lower leaf", "01 lower leaf | playable top", "Folded golden leaf at the entry"),
                                 ("02 upper leaf", "02 upper leaf | playable top", "Second folded leaf") })
    {
        var mover = One(all, pair.Item1); var top = One(all, pair.Item2);
        if (!mover || !top || !leafMesh) { missing.Add(pair.Item1); continue; }
        var box = top.GetComponent<BoxCollider>();
        Vector3 c = top.TransformPoint(box ? box.center : Vector3.zero);
        Vector3 sz = box ? Vector3.Scale(box.size, top.lossyScale) : new Vector3(2, 0.24f, 1.7f);
        float L = Mathf.Max(sz.x, sz.z), W = Mathf.Min(Mathf.Min(sz.x, sz.z), 0.8f * L);
        bool alongX = sz.x >= sz.z;
        var dPos = c + Vector3.up * (sz.y / 2 - 0.03f);
        var dRot = top.rotation * Quaternion.Euler(0, alongX ? 180 : 90, 0);
        // 잎 밑동(가운데 잎맥 시작 = 줄기 끝). 잎이 여기서부터 자라 나오게 움직이는 오브젝트의 중심을 밑동으로 옮김
        var baseDir = dRot * Vector3.left;
        var basePt = c + baseDir * (L / 2 - 0.04f) + Vector3.up * (sz.y / 2 - 0.05f);
        MoveTo(mover, basePt, missing, pair.Item1);
        // 펴진 자세의 부모 행렬 (EF1123Motion: 위치+offset, 회전*turn, 크기*openScale)
        Vector3 turn = Vector3.zero, offs = Vector3.zero, os = Vector3.one;
        var mot = mover.GetComponents<MonoBehaviour>().FirstOrDefault(m => m && m.GetType().Name == "EF1123Motion");
        if (mot)
        {
            var so = new SerializedObject(mot);
            turn = so.FindProperty("turn").vector3Value; offs = so.FindProperty("offset").vector3Value; os = so.FindProperty("openScale").vector3Value;
        }
        var pm = mover.parent ? mover.parent.localToWorldMatrix : Matrix4x4.identity;
        var openW = pm * Matrix4x4.TRS(mover.localPosition + offs, mover.localRotation * Quaternion.Euler(turn), Vector3.Scale(mover.localScale, os));
        float ps = openW.lossyScale.x;
        var nl = NewMeshObject("Kit_StepLeaf", leafMesh, leafMats, mover);
        nl.transform.localPosition = openW.inverse.MultiplyPoint3x4(dPos);
        nl.transform.localRotation = Quaternion.Inverse(openW.rotation) * dRot;
        nl.transform.localScale = new Vector3(L, 1, W / 0.9f) / ps;
        foreach (var oldR in mover.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("EF_Lotus")).ToList()) SwapRefs(oldR, nl.GetComponent<Renderer>());
        foreach (Transform ch in mover) if (ch.name.StartsWith("EF_Lotus")) HideRenderersOnly(ch);
        stems[pair.Item3] = basePt;
        leaves++;
        // 접힌 잎 (BLOOM 전 모습) → 줄기 끝으로 옮기고 접힌 나무잎으로
        var fold = One(all, pair.Item3);
        if (fold && foldMesh)
        {
            MoveTo(fold, stems[pair.Item3], missing, pair.Item3);
            var oldFoldR = fold.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("EF_Lotus")).ToList();
            foreach (Transform ch in fold) if (ch.name.StartsWith("EF_Lotus")) HideRenderersOnly(ch);
            var nf2 = NewMeshObject("Kit_StepLeafFolded", foldMesh, leafMats, fold);
            foreach (var oldR in oldFoldR) SwapRefs(oldR, nf2.GetComponent<Renderer>());   // BLOOM 조준(aimModels) 을 새 잎으로
            float fs = 0.9f / Mathf.Max(fold.lossyScale.x, 1e-3f);
            nf2.transform.localRotation = Quaternion.identity;
            nf2.transform.localScale = Vector3.one * fs;
            nf2.transform.localPosition = new Vector3(0.5f * fs, 0, 0);   // 접힌 잎의 밑동이 줄기 끝에 오게
        }
    }

        return leaves;
    }


    // ---- 팀원 스크립트가 키트 부품을 가리키는 연결 (예: FREEZE 조준 aimModels → Kit_VentFlap) 을 다시 적용 후에도 유지
    class RefFix { public Object owner; public string prop; public string path; public System.Type type; }
    static List<RefFix> refFixes;
    static string HierPath(Transform t)
    {
        var parts = new List<string>();
        for (; t; t = t.parent) parts.Insert(0, t.name + "[" + t.GetSiblingIndex() + "]");
        return string.Join("/", parts);
    }
    static List<RefFix> CaptureKitRefs(Transform root)
    {
        var res = new List<RefFix>();
        if (!root) return res;
        var r = root.GetComponent<EFInteriorKitRecord>();
        var kitGos = new HashSet<GameObject>(root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject));
        if (r) foreach (var g in r.created) if (g) foreach (var t in g.GetComponentsInChildren<Transform>(true)) kitGos.Add(t.gameObject);
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!mb || kitGos.Contains(mb.gameObject) || mb is EFInteriorKitRecord) continue;
            var so = new SerializedObject(mb); var it = so.GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || !it.objectReferenceValue) continue;
                var v = it.objectReferenceValue;
                var g = v is Component c ? c.gameObject : v as GameObject;
                if (g && kitGos.Contains(g)) res.Add(new RefFix { owner = mb, prop = it.propertyPath, path = HierPath(g.transform), type = v.GetType() });
            }
        }
        return res;
    }
    static void RestoreKitRefs(List<RefFix> fixes)
    {
        if (fixes == null || fixes.Count == 0) return;
        var map = All().GroupBy(HierPath).ToDictionary(g => g.Key, g => g.First());
        int ok = 0;
        foreach (var f in fixes)
        {
            if (!f.owner || !map.TryGetValue(f.path, out var t)) continue;
            Object v = f.type == typeof(GameObject) ? (Object)t.gameObject : (f.type == typeof(Transform) ? t : t.GetComponent(f.type));
            if (!v) continue;
            var so = new SerializedObject(f.owner); var p = so.FindProperty(f.prop);
            if (p == null) continue;
            p.objectReferenceValue = v; so.ApplyModifiedProperties(); ok++;
        }
        Debug.Log($"[풍차 내부] 팀원 스크립트 연결 {ok}/{fixes.Count}개 다시 이음");
    }

    // ================================================================ 3. 잎 발판만 (다른 건 그대로)
    [MenuItem("EVERFLOW/풍차 내부/3. 잎 발판·줄기만 적용 (나머지 그대로)")]
    static void LeavesOnly()
    {
        var all = All();
        var root = One(all, RootName);
        if (!root) { EditorUtility.DisplayDialog("풍차 내부", "먼저 '1. 퍼즐 모델 적용' 을 해 주세요.", "확인"); return; }
        if (all.Any(t => t.name == "Kit_StepLeaf" || t.name == "Kit_StepStems")) { EditorUtility.DisplayDialog("풍차 내부", "잎 발판이 이미 적용되어 있어요.", "확인"); return; }
        var guid = AssetDatabase.FindAssets(KitModel + " t:Model").FirstOrDefault();
        if (guid == null) { EditorUtility.DisplayDialog("풍차 내부", KitModel + ".fbx 를 못 찾았어요.", "확인"); return; }
        var meshes = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Mesh>().ToList();
        Mesh leaf = meshes.FirstOrDefault(m => m.name == "Kit_StepLeaf"), fold = meshes.FirstOrDefault(m => m.name == "Kit_StepLeafFolded"), stem = meshes.FirstOrDefault(m => m.name == "Kit_StepStems");
        if (!leaf || !stem) { EditorUtility.DisplayDialog("풍차 내부", "FBX 에 잎 발판 메시가 없어요. 새 EF_InteriorPuzzleKit.fbx 로 덮어썼는지 확인해 주세요.", "확인"); return; }
        rec = root.GetComponent<EFInteriorKitRecord>();
        Undo.IncrementCurrentGroup(); int grp = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("풍차 내부 잎 발판");
        var mats = new[] { LeafMat() };
        var missing = new List<string>();
        var parent = root.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith(KitModel)) ?? root;
        var sg = new GameObject("Kit_StepStems");
        Undo.RegisterCreatedObjectUndo(sg, "stems");
        sg.transform.SetParent(parent, false);
        sg.AddComponent<MeshFilter>().sharedMesh = stem;
        sg.AddComponent<MeshRenderer>().sharedMaterials = mats;
        int n = ApplyStepLeaves(all, leaf, fold, mats, missing);
        Undo.CollapseUndoOperations(grp);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        var tree = root.Find("EF Interior tree");
        var dor = tree ? tree.GetComponent<EFDryOnRestore>() : null;
        var also = All().Where(t => t.name == "Kit_StepLeaf" || t.name == "Kit_StepLeafFolded" || t.name == "Kit_StepStems").Select(t => t.gameObject).ToArray();
        if (dor) { Undo.RecordObject(dor, "also"); dor.alsoRestore = also; }
        Selection.objects = also;
        SyncAimCache(out _);
        EditorUtility.DisplayDialog("풍차 내부 잎 발판",
            $"잎 발판 {n}장 + 줄기 적용 (다른 부품·위치는 그대로)\n" + (missing.Count > 0 ? "\n못 찾은 것:\n" + string.Join("\n", missing) + "\n" : "") +
            "\n지금 잎·줄기가 선택되어 있어요 → 'EVERFLOW/시든 색으로' 에서 '선택한 것 시들게'\n끝나면 Ctrl+S!", "확인");
    }


    // 씬의 모든 스크립트에서 oldObj 를 가리키는 칸을 newObj 로 바꿈 (팀원 조준 aimModels 등)
    static int SwapRefs(Object oldObj, Object newObj)
    {
        if (!oldObj || !newObj) return 0;
        int n = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!mb || mb is EFInteriorKitRecord) continue;                 // 내 기록(숨긴 목록)은 건드리지 않음
            var so = new SerializedObject(mb); var it = so.GetIterator(); bool ch = false;
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == oldObj) { it.objectReferenceValue = newObj; ch = true; n++; }
            if (ch) { Undo.RecordObject(mb, "swap ref"); so.ApplyModifiedProperties(); }
        }
        return n;
    }

    // ================================================================ 4. 잎 발판 조준 다시 잇기 (3번을 이미 한 씬용)
    [MenuItem("EVERFLOW/풍차 내부/4. 잎 발판 BLOOM 조준 고치기")]
    static void FixLeafAim()
    {
        var all = All(); int n = 0;
        Undo.IncrementCurrentGroup(); int grp = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("잎 발판 조준");
        foreach (var name in new[] { "Folded golden leaf at the entry", "Second folded leaf", "01 lower leaf", "02 upper leaf" })
        {
            var t = One(all, name); if (!t) continue;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            var nr = rs.FirstOrDefault(r => r.name.StartsWith("Kit_StepLeaf"));
            if (!nr) continue;
            foreach (var oldR in rs.Where(r => r.name.StartsWith("EF_Lotus"))) n += SwapRefs(oldR, nr);
        }
        // 이전 버전이 실수로 바꿔 놓은 기록(숨긴 목록)을 원래 연잎으로 되돌림
        int fixedRec = 0;
        var rt = One(all, RootName); var r = rt ? rt.GetComponent<EFInteriorKitRecord>() : null;
        if (r)
        {
            Undo.RecordObject(r, "fix record");
            for (int i = 0; i < r.hiddenRenderers.Count; i++)
            {
                var x = r.hiddenRenderers[i];
                if (!x || !x.name.StartsWith("Kit_StepLeaf") || !x.transform.parent) continue;
                var lotus = x.transform.parent.GetComponentsInChildren<Renderer>(true).FirstOrDefault(y => y.name.StartsWith("EF_Lotus"));
                if (lotus) { r.hiddenRenderers[i] = lotus; fixedRec++; }
            }
        }
        Undo.CollapseUndoOperations(grp);
        if (n + fixedRec > 0) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("풍차 내부", (n > 0 ? $"BLOOM 조준 연결 {n}개를 새 잎으로 옮겼어요.\n" : "조준 연결은 이미 새 잎을 가리키고 있어요.\n") +
            (fixedRec > 0 ? $"되돌리기 기록 {fixedRec}칸도 바로잡았어요.\n" : "") + "Ctrl+S!", "확인");
    }


    // ================================================================ 5. 조준 메시 캐시 갱신
    // 팀원 EF1123World 는 조준할 때 'Model Aim Meshes' 캐시(EFV2TargetMeshCache)에 복사해 둔 메시를 씀.
    // 조준 대상(aimModels)의 메시가 캐시에 없으면 조준이 안 됨 → 없는 것만 꼭짓점·삼각형을 복사해 추가.
    [MenuItem("EVERFLOW/풍차 내부/5. 조준 메시 캐시 갱신 (새 모델 조준되게)")]
    static void SyncAimCacheMenu()
    {
        int n = SyncAimCache(out string msg);
        EditorUtility.DisplayDialog("풍차 내부", msg, "확인");
    }
    static int SyncAimCache(out string msg)
    {
        Object cache = null;
        var meshes = new List<Mesh>();
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!mb) continue;
            var so = new SerializedObject(mb);
            var c = so.FindProperty("modelAimMeshes");
            if (c != null && c.objectReferenceValue && !cache) cache = c.objectReferenceValue;
            var am = so.FindProperty("aimModels");
            if (am == null || !am.isArray) continue;
            for (int i = 0; i < am.arraySize; i++)
            {
                var r = am.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                var mf = r ? r.GetComponent<MeshFilter>() : null;
                if (mf && mf.sharedMesh && !meshes.Contains(mf.sharedMesh)) meshes.Add(mf.sharedMesh);
            }
        }
        if (!cache) { msg = "이 씬에서 'Model Aim Meshes' 캐시를 못 찾았어요."; return 0; }
        var cso = new SerializedObject(cache);
        var entries = cso.FindProperty("entries");
        if (entries == null) { msg = "캐시 구조가 예상과 달라요 (entries 없음)."; return 0; }
        var have = new HashSet<Object>();
        for (int i = 0; i < entries.arraySize; i++) have.Add(entries.GetArrayElementAtIndex(i).FindPropertyRelative("source").objectReferenceValue);
        int added = 0; var names = new List<string>();
        foreach (var m0 in meshes)
        {
            if (have.Contains(m0)) continue;
            var m = ReadableMesh(m0);
            if (!m) { names.Add(m0.name + " (읽기 실패)"); continue; }
            var v = m.vertices; var t = m.triangles;
            int k = entries.arraySize; entries.arraySize = k + 1;
            var e = entries.GetArrayElementAtIndex(k);
            e.FindPropertyRelative("source").objectReferenceValue = m0;
            var pv = e.FindPropertyRelative("vertices"); pv.arraySize = v.Length;
            for (int i = 0; i < v.Length; i++) pv.GetArrayElementAtIndex(i).vector3Value = v[i];
            var pt = e.FindPropertyRelative("triangles"); pt.arraySize = t.Length;
            for (int i = 0; i < t.Length; i++) pt.GetArrayElementAtIndex(i).intValue = t[i];
            added++; names.Add(m0.name);
        }
        if (added > 0) { cso.ApplyModifiedProperties(); EditorUtility.SetDirty(cache); AssetDatabase.SaveAssets(); }
        msg = added > 0 ? $"조준 메시 캐시({cache.name})에 {added}개 추가:\n" + string.Join("\n", names) + "\n\n플레이해서 조준 확인!"
                        : "조준 대상 메시가 이미 전부 캐시에 있어요." + (names.Count > 0 ? "\n" + string.Join("\n", names) : "");
        return added;
    }
    // FBX 메시는 보통 Read/Write 꺼져 있음 → 켜서 다시 읽음 (작은 메시라 켜 둬도 괜찮음)
    static Mesh ReadableMesh(Mesh m)
    {
        if (m.isReadable) return m;
        var path = AssetDatabase.GetAssetPath(m);
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (!imp) return null;
        if (!imp.isReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(x => x.name == m.name && x.isReadable);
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
        // 잎 발판·줄기도 나무와 같이 시들고 같이 살아나게
        var also = All().Where(t => t.name == "Kit_StepLeaf" || t.name == "Kit_StepLeafFolded" || t.name == "Kit_StepStems").Select(t => t.gameObject).ToArray();
        dor.alsoRestore = also;

        Undo.CollapseUndoOperations(grp);
        Selection.objects = new Object[] { wrap }.Concat(also).ToArray();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(wrap.scene);
        EditorUtility.DisplayDialog("풍차 내부 나무",
            "FE Deciduous_tree1 을 탑 가운데에 놓았어요 (폭 6.4m, 높이 10.8m).\n\n" +
            "지금 나무 + 잎 발판 + 줄기가 선택되어 있어요.\n→ 메뉴 'EVERFLOW/시든 색으로 (나무 잎·연잎 등)' 에서 '선택한 것 시들게' 를 눌러 주세요.\n" +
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
            foreach (var g in r.created)                                     // 조준 연결을 원래 연잎으로 되돌린 뒤 지움
            {
                if (!g || !g.name.StartsWith("Kit_StepLeaf") || !g.transform.parent) continue;
                var lotus = g.transform.parent.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name.StartsWith("EF_Lotus"));
                if (lotus) SwapRefs(g.GetComponent<Renderer>(), lotus);
            }
            foreach (var g in r.created) if (g && g.transform != root && !g.transform.IsChildOf(root)) Undo.DestroyObjectImmediate(g);
        }
        Undo.DestroyObjectImmediate(root.gameObject);
        Undo.CollapseUndoOperations(grp);
    }
}
