// Assets/EverflowMap/Editor/EFRetile.cs
// 메뉴: EVERFLOW > 늘어난 돌·나무 모델 고치기
//
// 팀원이 돌벽·나무 모델을 크게 늘려서 쓴 곳(텍스처가 늘어나 흐릿함)을
// "같은 자리·같은 크기의 상자"로 바꾸고, 텍스처는 늘어나지 않게 반복해서 입힙니다.
// - 돌 (재질이 Windmill)      → Windmill.png 풍차 입구 발판의 밝은 큰 돌 영역 반복
// - 나무 기둥 (Beam 등)       → FE WoodenWall.png 세로 기둥 판 영역, 결은 긴 방향으로
// - 판자 (Plank 등)           → FE WoodenWall.png 가로 판자 영역 (WoodenWall_Stairs 와 같은 재질)
// - 오브젝트 위치·회전·크기·이름·스크립트 연결은 그대로, 메시(+메시 콜라이더)만 교체
// - 원래 메시·재질은 EFRetileBackup 에 저장 → "되돌리기" 가능 (Ctrl+Z 도 됨)
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

public class EFRetile : EditorWindow
{
    enum Kind { Skip, Stone, Beam, Plank }

    // Windmill.png(2048) 안 영역 (px, 왼쪽 위 기준) + 그 영역이 덮는 실제 크기(m)
    struct Region { public float x0, y0, x1, y1, w, h; public bool grainV; }
    // 풍차 입구 발판의 밝은 큰 돌 (가로·세로 이음매 없이 반복되는 구간, 세로 주기 249px)
    static readonly Region STONE = new Region { x0 = 1858, y0 = 680, x1 = 2036, y1 = 929, w = 1.20f, h = 1.60f };
    // 나무: FE WoodenWall.png (WoodenWall_Stairs 와 같은 텍스처)
    static readonly Region BEAM  = new Region { x0 = 1902, y0 = 1075, x1 = 2040, y1 = 1440, w = 0.30f, h = 0.80f, grainV = true };  // 세로 기둥 판
    static readonly Region PLANK = new Region { x0 = 10, y0 = 1309, x1 = 641, y1 = 1505, w = 2.40f, h = 0.75f };                    // 가로 판자 3장
    const float TEXN = 2048f;
    const string MeshDir = "Assets/EverflowMap/RetileMeshes";

    bool doStone = true, doWood = true, doPrimitives = false;
    bool onlySelected = false; Kind forceKind = Kind.Stone;
    string lastReport = "";
    float minStretch = 1.6f;
    List<(Renderer r, Kind k, float st)> found = new List<(Renderer, Kind, float)>();
    Vector2 scroll;

    [MenuItem("EVERFLOW/늘어난 돌·나무 모델 고치기")]
    static void Open() { var w = GetWindow<EFRetile>(true, "늘어난 모델 고치기"); w.minSize = new Vector2(440, 440); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Hierarchy에서 그룹(예: D | Wind chime courtyard, West | Jump flower)을 선택하고 '찾기'.\n오브젝트 위치·이름·스크립트 연결은 그대로, 모양(메시)만 바뀌어요.", MessageType.Info);
        doStone = EditorGUILayout.ToggleLeft("돌 (Windmill 재질)", doStone);
        doWood = EditorGUILayout.ToggleLeft("나무 기둥·판자 (이름에 Beam / Plank / Timber / Wood)", doWood);
        doPrimitives = EditorGUILayout.ToggleLeft("기본 도형(큐브)도 포함 — 이름으로 돌/나무 판단", doPrimitives);
        GUILayout.Space(4);
        onlySelected = EditorGUILayout.ToggleLeft("선택한 오브젝트만 그대로 고치기 (아래 조건·이름 무시)", onlySelected, EditorStyles.boldLabel);
        if (onlySelected) forceKind = (Kind)EditorGUILayout.EnumPopup("  무엇으로", forceKind);
        minStretch = EditorGUILayout.Slider(new GUIContent("늘어난 정도 기준", "가로세로높이 크기 비율이 이 이상인 것만"), minStretch, 1f, 5f);
        if (GUILayout.Button("찾기", GUILayout.Height(26))) Scan();

        if (found.Count == 0 && lastReport != "") EditorGUILayout.HelpBox(lastReport, MessageType.Warning);
        if (found.Count > 0)
        {
            EditorGUILayout.LabelField($"고칠 대상 {found.Count}개  (돌 {found.Count(f => f.k == Kind.Stone)}, 기둥 {found.Count(f => f.k == Kind.Beam)}, 판자 {found.Count(f => f.k == Kind.Plank)})");
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.Height(220));
            foreach (var f in found)
                if (f.r && GUILayout.Button($"[{f.k}] {Path(f.r.transform)}  ×{f.st:F0}", EditorStyles.miniLabel))
                { Selection.activeGameObject = f.r.gameObject; EditorGUIUtility.PingObject(f.r.gameObject); }
            EditorGUILayout.EndScrollView();
            if (GUILayout.Button("고치기", GUILayout.Height(30))) Apply();
        }
        GUILayout.Space(8);
        if (GUILayout.Button("선택한 것 아래 전부 되돌리기")) RevertSelection();
    }

    // ───────── 찾기 ─────────
    void Scan()
    {
        found.Clear(); lastReport = "";
        var roots = Selection.transforms;
        if (roots.Length == 0) { EditorUtility.DisplayDialog("늘어난 모델", "Hierarchy에서 그룹을 먼저 선택해 주세요.", "확인"); return; }
        var wm = WindmillMat();
        int nAll = 0, nDone = 0, nPrim = 0, nKind = 0, nLow = 0, nNoMesh = 0;
        if (onlySelected)
        {
            foreach (var t in roots)
            {
                var r = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>();
                if (!r || !mf || !mf.sharedMesh) { nNoMesh++; continue; }
                if (r.GetComponent<EFRetileBackup>()) { nDone++; continue; }
                Vector3 s0 = Abs(r.transform.lossyScale);
                found.Add((r, forceKind == Kind.Skip ? Kind.Stone : forceKind, Mathf.Max(s0.x, Mathf.Max(s0.y, s0.z))));
            }
            if (found.Count == 0) lastReport = $"선택 {roots.Length}개 중 고칠 게 없어요.  메시 없음 {nNoMesh} · 이미 고침 {nDone}\n(부모 그룹이 아니라 모델이 붙은 오브젝트 자체를 선택해야 해요)";
            return;
        }
        foreach (var r in roots.SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)).Distinct())
        {
            nAll++;
            var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) { nNoMesh++; continue; }
            if (r.GetComponent<EFRetileBackup>()) { nDone++; continue; }                       // 이미 고침
            string mesh = mf.sharedMesh.name, nm = r.name + " " + (r.transform.parent ? r.transform.parent.name : "");
            bool prim = mesh == "Cube";
            Kind k = Kind.Skip;
            string low = (nm + " " + mesh).ToLower();
            bool woodTex = r.sharedMaterials.Any(m => m && m.mainTexture && m.mainTexture.name.Contains("WoodenWall"));
            bool isWood = woodTex || low.Contains("oak") || low.Contains("handle") || low.Contains("log") || low.Contains("beam") || low.Contains("plank") || low.Contains("timber") || low.Contains("wood") || low.Contains("joist") || low.Contains("batten") || low.Contains("brace");
            bool isStone = r.sharedMaterials.Any(m => m && wm && m == wm) || low.Contains("stone") || low.Contains("wall");
            if (prim && !doPrimitives) { nPrim++; continue; }
            if (doWood && isWood) k = low.Contains("plank") || low.Contains("tread") || low.Contains("deck") ? Kind.Plank : Kind.Beam;
            else if (doStone && isStone) k = Kind.Stone;
            if (k == Kind.Skip) { nKind++; continue; }
            Vector3 size = Vector3.Scale(mf.sharedMesh.bounds.size, Abs(r.transform.lossyScale));
            float mn = Mathf.Max(1e-3f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            Vector3 s = Abs(r.transform.lossyScale);
            float st = Mathf.Max(s.x, Mathf.Max(s.y, s.z)) / Mathf.Max(1e-3f, Mathf.Min(s.x, Mathf.Min(s.y, s.z)));
            float sMax = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            if (st < minStretch && sMax < minStretch) { nLow++; continue; }
            found.Add((r, k, Mathf.Max(st, sMax)));
        }
        if (found.Count == 0)
            lastReport = $"모델 {nAll}개를 봤는데 고칠 대상이 없어요.\n· 큐브라서 뺌 {nPrim}  (→ '기본 도형도 포함' 체크)\n· 돌/나무로 판단 못 함 {nKind}  (→ '선택한 오브젝트만' 사용)\n· 덜 늘어나서 뺌 {nLow}  (→ 기준 낮추기)\n· 이미 고침 {nDone} · 메시 없음 {nNoMesh}";
    }

    // ───────── 고치기 ─────────
    void Apply()
    {
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        if (!AssetDatabase.IsValidFolder(MeshDir)) AssetDatabase.CreateFolder("Assets/EverflowMap", "RetileMeshes");
        var wm = WindmillMat(); var wd = WoodMat();
        if (!wm || !wd) { EditorUtility.DisplayDialog("늘어난 모델", (wm ? "" : "Windmill 재질을 못 찾았어요.\n") + (wd ? "" : "WoodenWall 텍스처/재질을 못 찾았어요."), "확인"); return; }
        Undo.SetCurrentGroupName("늘어난 모델 고치기");
        int n = 0;
        foreach (var (r, k, _) in found)
        {
            if (!r) continue;
            var mf = r.GetComponent<MeshFilter>();
            var old = mf.sharedMesh;
            var mesh = Build(old.bounds, Abs(r.transform.lossyScale), r.transform, k);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{MeshDir}/{Safe(r.name)}_{k}.asset");
            AssetDatabase.CreateAsset(mesh, path);

            var bk = Undo.AddComponent<EFRetileBackup>(r.gameObject);
            bk.originalMesh = old; bk.originalMaterials = r.sharedMaterials;
            Undo.RecordObject(mf, "모델 고치기"); mf.sharedMesh = mesh;
            Undo.RecordObject(r, "모델 고치기"); r.sharedMaterials = new[] { k == Kind.Stone ? wm : wd };
            var mc = r.GetComponent<MeshCollider>();
            if (mc && mc.sharedMesh == old) { Undo.RecordObject(mc, "모델 고치기"); mc.sharedMesh = mesh; }
            n++;
        }
        AssetDatabase.SaveAssets();
        found.Clear();
        EditorUtility.DisplayDialog("늘어난 모델", $"{n}개 고쳤어요.\n되돌리기: Ctrl+Z 또는 '선택한 것 아래 전부 되돌리기'", "확인");
    }

    void RevertSelection()
    {
        Undo.SetCurrentGroupName("늘어난 모델 되돌리기");
        int n = 0;
        foreach (var bk in Selection.transforms.SelectMany(t => t.GetComponentsInChildren<EFRetileBackup>(true)).ToList())
        {
            var r = bk.GetComponent<MeshRenderer>(); var mf = bk.GetComponent<MeshFilter>(); var mc = bk.GetComponent<MeshCollider>();
            var cur = mf.sharedMesh;
            Undo.RecordObject(mf, "되돌리기"); mf.sharedMesh = bk.originalMesh;
            Undo.RecordObject(r, "되돌리기"); r.sharedMaterials = bk.originalMaterials;
            if (mc && mc.sharedMesh == cur) { Undo.RecordObject(mc, "되돌리기"); mc.sharedMesh = bk.originalMesh; }
            Undo.DestroyObjectImmediate(bk); n++;
        }
        EditorUtility.DisplayDialog("늘어난 모델", $"{n}개 되돌렸어요.", "확인");
    }

    // ───────── 메시 만들기: 원래 메시 범위의 상자, 면을 텍스처 한 칸 크기로 잘라 UV 반복 ─────────
    static Mesh Build(Bounds b, Vector3 scale, Transform t, Kind k)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>(); var nrm = new List<Vector3>();
        Vector3 S = scale;
        // 실제 크기(m) 기준 축 길이
        Vector3 size = Vector3.Scale(b.size, S);
        int longAx = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
        // 월드 위쪽에 가장 가까운 로컬 축
        Vector3[] ax = { t.right, t.up, t.forward };
        int upAx = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(Vector3.Dot(ax[i], Vector3.up))).First();

        for (int fa = 0; fa < 3; fa++)          // 면의 법선 축
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                int a, c;   // a = 텍스처 가로(u), c = 텍스처 세로(v) 에 쓸 로컬 축
                var others = Enumerable.Range(0, 3).Where(i => i != fa).ToArray();
                Region R = k == Kind.Stone ? STONE : k == Kind.Beam ? BEAM : PLANK;
                if (k == Kind.Beam)
                {   // 결(v) = 긴 축
                    if (others.Contains(longAx)) { c = longAx; a = others.First(i => i != longAx); }
                    else { a = others[0]; c = others[1]; }        // 끝면
                }
                else if (k == Kind.Plank)
                {   // 판자 결(u) = 긴 축
                    if (others.Contains(longAx)) { a = longAx; c = others.First(i => i != longAx); }
                    else { a = others[0]; c = others[1]; }
                }
                else
                {   // 돌: 옆면은 v = 위쪽 축, 윗면/아랫면은 긴 쪽이 u
                    if (others.Contains(upAx)) { c = upAx; a = others.First(i => i != upAx); }
                    else { a = size[others[0]] >= size[others[1]] ? others[0] : others[1]; c = others.First(i => i != a); }
                }
                float La = size[a], Lc = size[c];
                // 칸 경계 (실제 m), 면마다 시작 위치를 조금씩 밀어서 반복이 덜 보이게
                float offA = Hash(t, fa * 2 + (sgn > 0 ? 1 : 0)) * R.w, offC = (k == Kind.Stone ? 0f : Hash(t, 7 + fa) * R.h);
                var ca = Cuts(La, R.w, offA); var cc = Cuts(Lc, R.h, offC);
                Vector3 n = Vector3.zero; n[fa] = sgn;
                for (int i = 0; i < ca.Count - 1; i++)
                    for (int j = 0; j < cc.Count - 1; j++)
                    {
                        float a0 = ca[i], a1 = ca[i + 1], c0 = cc[j], c1 = cc[j + 1];
                        float ta = Mathf.Floor((a0 + a1) * 0.5f / R.w - offA / R.w) * R.w + offA;
                        float tc = Mathf.Floor((c0 + c1) * 0.5f / R.h - offC / R.h) * R.h + offC;
                        Vector2 UV(float pa, float pc)
                        {
                            float fu = Mathf.Clamp01((pa - ta) / R.w), fv = Mathf.Clamp01((pc - tc) / R.h);
                            float px = Mathf.Lerp(R.x0, R.x1, R.grainV ? fu : fu);
                            float py = Mathf.Lerp(R.y1, R.y0, fv);
                            return new Vector2(px / TEXN, 1f - py / TEXN);
                        }
                        Vector3 P(float pa, float pc)
                        {
                            Vector3 p = Vector3.zero;
                            p[fa] = sgn > 0 ? b.max[fa] : b.min[fa];
                            p[a] = b.min[a] + pa / S[a];
                            p[c] = b.min[c] + pc / S[c];
                            return p;
                        }
                        int v0 = verts.Count;
                        verts.Add(P(a0, c0)); verts.Add(P(a1, c0)); verts.Add(P(a1, c1)); verts.Add(P(a0, c1));
                        uvs.Add(UV(a0, c0)); uvs.Add(UV(a1, c0)); uvs.Add(UV(a1, c1)); uvs.Add(UV(a0, c1));
                        for (int q = 0; q < 4; q++) nrm.Add(n);
                        // 바깥을 보게 감기 방향 결정
                        Vector3 e1 = verts[v0 + 1] - verts[v0], e2 = verts[v0 + 2] - verts[v0];
                        bool outward = Vector3.Dot(Vector3.Cross(e1, e2), n) > 0;
                        // Unity: Cross(b-a, c-a) 가 바깥을 향하면 앞면
                        if (outward) tris.AddRange(new[] { v0, v0 + 1, v0 + 2, v0, v0 + 2, v0 + 3 });
                        else         tris.AddRange(new[] { v0, v0 + 2, v0 + 1, v0, v0 + 3, v0 + 2 });
                    }
            }
        var m = new Mesh { name = "Retile_" + k };
        if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0); m.SetNormals(nrm);
        m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }

    static List<float> Cuts(float L, float step, float off)
    {
        var c = new List<float> { 0f };
        float x = off % step; if (x <= 0.001f) x += step;
        for (; x < L - 0.001f; x += step) c.Add(x);
        c.Add(L);
        return c;
    }

    static float Hash(Transform t, int salt)
    {
        unchecked { int h = t.GetInstanceID() * 73856093 ^ salt * 19349663; return (h & 0xffff) / 65535f; }
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
    static string Path(Transform t) { var p = t.name; for (var q = t.parent; q && q.parent; q = q.parent) p = q.name + "/" + p; return p; }

    static Material WoodMat()
    {
        var tex = AssetDatabase.FindAssets("WoodenWall t:Texture2D").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == "WoodenWall")
            .Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p)).FirstOrDefault();
        if (!tex) return null;
        foreach (var g in AssetDatabase.FindAssets("t:Material"))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m && m.mainTexture == tex && m.shader && m.shader.name.Contains("Universal")) return m;
        }
        const string path = "Assets/EverflowMap/Materials/EF_WoodenWall.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            if (!AssetDatabase.IsValidFolder("Assets/EverflowMap/Materials")) AssetDatabase.CreateFolder("Assets/EverflowMap", "Materials");
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    static Material WindmillMat()
    {
        return AssetDatabase.FindAssets("Windmill t:Material").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == "Windmill")
            .OrderByDescending(p => p.Contains("FantasyEnvironments"))
            .Select(p => AssetDatabase.LoadAssetAtPath<Material>(p)).FirstOrDefault();
    }
}
