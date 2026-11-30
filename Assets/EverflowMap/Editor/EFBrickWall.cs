// Assets/EverflowMap/Editor/EFBrickWall.cs
// 메뉴: EVERFLOW > 돌벽 벽돌 쌓기 (모서리 맞춤)
//
// 상자 모양 돌 오브젝트(벽·받침·기둥 등)를 "진짜 벽돌로 쌓은 것처럼" 다시 텍스처링합니다.
//   - 옆면: 벽돌 줄(단)이 바닥에서 위까지 딱 맞게, 벽돌 길이는 면 길이에 딱 맞게 조금씩 늘이고 줄여서
//           모서리에서 벽돌이 잘리지 않음. 네 면을 한 바퀴 이어서 매핑 → 모서리에서 줄이 이어지고
//           한 단 걸러 벽돌이 모서리를 감싸는 실제 쌓기(엇갈려 쌓기) 모양
//   - 윗면·아랫면: 큰 판석(갓돌)
//   - 텍스처: EF_StoneBrick.png / EF_StoneCap.png (+ _normal) — 풍차 돌 색에서 뽑은 이음매 없는 텍스처
//   - 원래 메시·재질은 EFRetileBackup 에 저장 → '되돌리기'
using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

public class EFBrickWall : EditorWindow
{
    float brickLen = 0.8f, courseH = 0.4f, capTile = 1.4f, bright = 1f;
    bool children = true, topJoin = true;
    const string Dir = "Assets/EverflowMap/Brick";
    const int TexBricks = 4, TexCourses = 8;   // 텍스처 한 장 = 벽돌 4장 × 8단

    [MenuItem("EVERFLOW/돌벽 벽돌 쌓기 (모서리 맞춤)")]
    static void Open() { var w = GetWindow<EFBrickWall>(true, "돌벽 벽돌 쌓기"); w.minSize = new Vector2(380, 300); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Hierarchy 에서 돌 오브젝트(또는 그 묶음)를 선택 → '벽돌로 쌓기'.\n상자 모양으로 다시 만들고 모서리에 맞춰 벽돌을 붙여요.\n(콜라이더·위치·스크립트 연결은 그대로)", MessageType.Info);
        brickLen = EditorGUILayout.Slider("벽돌 길이 (m)", brickLen, 0.2f, 1.2f);
        courseH = EditorGUILayout.Slider("벽돌 높이 (m)", courseH, 0.1f, 0.6f);
        capTile = EditorGUILayout.Slider("윗면 판석 크기 (m, 2장 기준)", capTile, 0.5f, 4f);
        bright = EditorGUILayout.Slider("밝기 (재질 색)", bright, 0.5f, 2.5f);
        children = EditorGUILayout.ToggleLeft("선택한 것 아래 오브젝트도 전부", children);
        topJoin = EditorGUILayout.ToggleLeft("벽 윗면을 옆면 맨 윗단 돌과 이어지게 (끄면 큰 판석)", topJoin);
        var list = Targets();
        EditorGUILayout.LabelField($"바뀔 오브젝트: {list.Count}개");
        GUILayout.Space(6);
        GUI.enabled = list.Count > 0;
        if (GUILayout.Button("벽돌로 쌓기 (다시 누르면 새 설정으로)", GUILayout.Height(30))) Apply(list);
        if (GUILayout.Button("선택한 것 원래대로")) Revert(list);
        GUI.enabled = true;
        if (GUILayout.Button("밝기만 바꾸기")) { var (b, c) = Mats(); SetBright(b); SetBright(c); }
    }

    List<MeshFilter> Targets()
    {
        var sel = Selection.transforms;
        var res = new List<MeshFilter>();
        foreach (var t in sel)
        {
            if (children) res.AddRange(t.GetComponentsInChildren<MeshFilter>(true));
            else { var mf = t.GetComponent<MeshFilter>(); if (mf) res.Add(mf); }
        }
        return res.Where(m => m && m.GetComponent<MeshRenderer>() && m.sharedMesh && !m.name.StartsWith("EFKit_")).Distinct().ToList();
    }

    void Apply(List<MeshFilter> list)
    {
        var (brick, cap) = Mats();
        if (!brick || !cap) return;
        if (!AssetDatabase.IsValidFolder(Dir + "/Meshes")) AssetDatabase.CreateFolder(Dir, "Meshes");
        Undo.SetCurrentGroupName("벽돌로 쌓기");
        foreach (var mf in list)
        {
            var r = mf.GetComponent<MeshRenderer>();
            var bk = mf.GetComponent<EFRetileBackup>();
            if (!bk) { bk = Undo.AddComponent<EFRetileBackup>(mf.gameObject); bk.originalMesh = mf.sharedMesh; bk.originalMaterials = r.sharedMaterials; }
            var src = bk.originalMesh ? bk.originalMesh : mf.sharedMesh;
            var mesh = Build(src.bounds, mf.transform);
            string path = $"{Dir}/Meshes/Brick_{Safe(mf.name)}_{mf.GetInstanceID() & 0xFFFFFF:X}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old) { EditorUtility.CopySerialized(mesh, old); mesh = old; } else AssetDatabase.CreateAsset(mesh, path);
            Undo.RecordObject(mf, "벽돌"); mf.sharedMesh = mesh;
            Undo.RecordObject(r, "벽돌"); r.sharedMaterials = new[] { brick, cap };
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("벽돌 쌓기", $"{list.Count}개를 벽돌로 쌓았어요.\n색이 다르면 '밝기'를 조절하고 '밝기만 바꾸기'.", "확인");
    }

    void Revert(List<MeshFilter> list)
    {
        Undo.SetCurrentGroupName("벽돌 되돌리기"); int n = 0;
        foreach (var mf in list)
        {
            var bk = mf.GetComponent<EFRetileBackup>(); if (!bk) continue;
            var r = mf.GetComponent<MeshRenderer>();
            Undo.RecordObject(mf, "되돌리기"); mf.sharedMesh = bk.originalMesh;
            Undo.RecordObject(r, "되돌리기"); r.sharedMaterials = bk.originalMaterials;
            Undo.DestroyObjectImmediate(bk); n++;
        }
        EditorUtility.DisplayDialog("벽돌 쌓기", $"{n}개를 원래대로 돌렸어요.", "확인");
    }

    // ───────── 메시 ─────────
    Mesh Build(Bounds b, Transform t)
    {
        Vector3 S = t.lossyScale; S = new Vector3(Mathf.Abs(S.x), Mathf.Abs(S.y), Mathf.Abs(S.z));
        Vector3 size = Vector3.Scale(b.size, S);                       // 실제 크기 (m)
        Vector3[] ax = { t.right, t.up, t.forward };
        int up = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(Vector3.Dot(ax[i], Vector3.up))).First();
        bool upNeg = Vector3.Dot(ax[up], Vector3.up) < 0;
        var hz = Enumerable.Range(0, 3).Where(i => i != up).ToArray();
        int h0 = hz[0], h1 = hz[1];

        var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>();
        var sides = new List<int>(); var caps = new List<int>();
        Vector3 Pt(float a0, float a1, float y)           // 로컬 좌표: h0, h1 를 0~1, y 를 0~1
        {
            var p = b.min; p[h0] += a0 * b.size[h0]; p[h1] += a1 * b.size[h1];
            float yy = upNeg ? 1 - y : y; p[up] += yy * b.size[up]; return p;
        }
        void Quad(List<int> tris, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3, Vector3 n)
        {
            int v = V.Count;
            V.Add(p0); V.Add(p1); V.Add(p2); V.Add(p3); U.Add(t0); U.Add(t1); U.Add(t2); U.Add(t3);
            for (int i = 0; i < 4; i++) N.Add(n);
            bool outward = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) > 0;   // EFRetile 과 같은 규칙
            if (outward) tris.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
            else tris.AddRange(new[] { v, v + 2, v + 1, v, v + 3, v + 2 });
        }

        // 옆면 4개: 한 바퀴 돌며 u(벽돌 수)를 이어 붙임
        //   맨 윗단 = 텍스처 맨 윗줄(합친 긴 돌 없음)에 오도록 v 를 맞춤 → 윗면 돌과 이음매가 딱 맞음
        float H = size[up];
        int courses = Mathf.Max(1, Mathf.RoundToInt(H / courseH));
        float vTop = 1f, vBot = 1f - courses / (float)TexCourses;
        var corners = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        var counts = new int[4]; var starts = new float[4];
        float u = 0;
        for (int f = 0; f < 4; f++)
        {
            Vector2 c0 = corners[f], c1 = corners[(f + 1) % 4];
            float len = Mathf.Abs(c1.x - c0.x) * size[h0] + Mathf.Abs(c1.y - c0.y) * size[h1];
            int bricks = Mathf.Max(1, Mathf.RoundToInt(len / brickLen));
            counts[f] = bricks; starts[f] = u;
            float u0 = u / TexBricks, u1 = (u + bricks) / TexBricks;
            Vector3 n = Vector3.zero;
            if (f == 0) n[h1] = -1; else if (f == 1) n[h0] = 1; else if (f == 2) n[h1] = 1; else n[h0] = -1;
            Quad(sides, Pt(c0.x, c0.y, 0), Pt(c1.x, c1.y, 0), Pt(c1.x, c1.y, 1), Pt(c0.x, c0.y, 1),
                 new Vector2(u0, vBot), new Vector2(u1, vBot), new Vector2(u1, vTop), new Vector2(u0, vTop), n);
            u += bricks;
        }
        Vector3 nu = Vector3.zero; nu[up] = upNeg ? -1 : 1;
        // 윗면: 벽(한쪽이 길면) → 맨 윗단 돌의 윗면이 그대로 보이게 (이음매가 옆면 맨 윗단과 이어짐)
        //       기둥·받침(거의 정사각) → 큰 판석
        bool wallLike = Mathf.Max(size[h0], size[h1]) >= 1.4f * Mathf.Min(size[h0], size[h1]);
        if (wallLike && topJoin)
        {
            float v0 = 1f - 1f / TexCourses, v1 = 1f;
            Vector2 T(float a0, float a1)
            {
                if (size[h0] >= size[h1]) return new Vector2((starts[0] + a0 * counts[0]) / TexBricks, Mathf.Lerp(v1, v0, a1));   // 앞면(0번) 따라
                return new Vector2((starts[1] + a1 * counts[1]) / TexBricks, Mathf.Lerp(v1, v0, a0));                              // 오른쪽면(1번) 따라
            }
            Quad(sides, Pt(0, 0, 1), Pt(1, 0, 1), Pt(1, 1, 1), Pt(0, 1, 1), T(0, 0), T(1, 0), T(1, 1), T(0, 1), nu);
        }
        else
        {
            float s0 = size[h0] / capTile, s1 = size[h1] / capTile;
            Quad(caps, Pt(0, 0, 1), Pt(1, 0, 1), Pt(1, 1, 1), Pt(0, 1, 1), new Vector2(0, 0), new Vector2(s0, 0), new Vector2(s0, s1), new Vector2(0, s1), nu);
        }
        {
            float s0 = size[h0] / capTile, s1 = size[h1] / capTile;
            Quad(caps, Pt(0, 0, 0), Pt(1, 0, 0), Pt(1, 1, 0), Pt(0, 1, 0), new Vector2(0, 0), new Vector2(s0, 0), new Vector2(s0, s1), new Vector2(0, s1), -nu);
        }

        var m = new Mesh { name = "Brick_" + t.name, subMeshCount = 2 };
        m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U);
        m.SetTriangles(sides, 0); m.SetTriangles(caps, 1);
        m.RecalculateBounds(); m.RecalculateTangents();
        return m;
    }

    // ───────── 재질 ─────────
    (Material, Material) Mats()
    {
        Material Get(string name)
        {
            string mp = $"{Dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            var tex = Find(name); var nrm = Find(name + "_normal");
            if (!tex) { EditorUtility.DisplayDialog("벽돌 쌓기", $"{name}.png 를 Assets 안에서 못 찾았어요.\n{Dir} 폴더에 넣어 주세요.", "확인"); return null; }
            if (nrm && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nrm)) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); nrm = Find(name + "_normal"); }
            if (!m)
            {
                if (!AssetDatabase.IsValidFolder(Dir)) { if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap"); AssetDatabase.CreateFolder("Assets/EverflowMap", "Brick"); }
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mp);
            }
            m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex);
            if (nrm) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            m.SetFloat("_Smoothness", 0.12f);
            SetBright(m); EditorUtility.SetDirty(m);
            return m;
        }
        return (Get("EF_StoneBrick"), Get("EF_StoneCap"));
    }
    void SetBright(Material m) { if (!m) return; m.SetColor("_BaseColor", new Color(bright, bright, bright, 1)); EditorUtility.SetDirty(m); }
    static Texture2D Find(string n) => AssetDatabase.FindAssets(n + " t:Texture2D").Select(AssetDatabase.GUIDToAssetPath)
        .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == n).Select(AssetDatabase.LoadAssetAtPath<Texture2D>).FirstOrDefault();
    static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());
}
