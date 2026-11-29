// Assets/EverflowMap/Editor/EFDryTint.cs
// 메뉴: EVERFLOW > 시든 색으로 (나무 잎·연잎 등)
//
// Hierarchy 에서 고른 오브젝트(나무, 연잎 …)의 "잎" 재질을 시든 풀 색 복사본으로 바꿉니다.
// - 텍스처 무늬(밝고 어두운 부분·잎맥)는 그대로, 색만 고른 시든 색으로 다시 칠한 복사본(_Dry) 을 만듦
// - 원본 텍스처·재질·프리팹은 안 건드림. 씬의 그 오브젝트에만 적용(프리팹 오버라이드)
// - 나무 줄기·껍질은 그대로 (재질 이름에 leaf/leaves/foliage/plant/lotus/lily/grass 가 있는 것만)
//   → 연잎처럼 재질 이름으로 안 잡히면 '모든 재질' 체크
// - 원래 재질은 EFDryRecord 에 기억 → '원래 색으로' 버튼, 나중에 회복 연출(SetDry(false))에도 사용
using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public class EFDryTint : EditorWindow
{
    Color target = new Color32(0x8C, 0x86, 0x68, 0xFF);   // 시든 풀 (회갈색 올리브)
    float contrast = 1.0f, keepHue = 0.10f, bright = 1.0f;
    bool allMats = false;
    bool sameAsGrass = true;                                   // 풀과 똑같이
    Color mul = new Color32(0x59, 0x64, 0x4E, 0xFF);          // 풀 Healthy #49583C 와 Dry #697160 의 가운데
    static readonly Color GrassTex = new Color32(0xA6, 0x9C, 0x86, 0xFF);   // 마른 풀 텍스처 색 (EFDryGrassProp)
    Color T => new Color(Mathf.Clamp01(target.r * bright), Mathf.Clamp01(target.g * bright), Mathf.Clamp01(target.b * bright), 1f);
    const string OutDir = "Assets/EverflowMap/DryGrass";
    static readonly string[] LeafWords = { "leaf", "leaves", "foliage", "plant", "lotus", "lily", "grass", "canopy", "crown" };

    [MenuItem("EVERFLOW/시든 색으로 (나무 잎·연잎 등)")]
    static void Open() { var w = GetWindow<EFDryTint>(true, "시든 색으로"); w.minSize = new Vector2(400, 300); }

    void OnGUI()
    {
        EditorGUILayout.HelpBox("Hierarchy 에서 나무·연잎 등을 선택(여러 개 가능) → '시들게'.\n같은 재질을 쓰는 것끼리는 한 번만 만들어서 같이 써요.", MessageType.Info);
        sameAsGrass = EditorGUILayout.ToggleLeft("풀과 똑같이 (마른 풀 프롭과 같은 텍스처 색 + 풀 Healthy/Dry 색 곱하기)", sameAsGrass, EditorStyles.boldLabel);
        if (sameAsGrass)
        {
            mul = EditorGUILayout.ColorField("  곱하는 색 (풀 Healthy~Dry)", mul);
            EditorGUILayout.HelpBox("같은 원본 텍스처의 마른 풀 텍스처(…_dry.png)가 이미 있으면 그걸 그대로 씀 (연잎 Plant → Plant_dry).\n없으면 마른 풀 프롭과 같은 방식(#A69C86)으로 새로 만듦.", MessageType.None);
            GUI.enabled = false;
        }
        target = EditorGUILayout.ColorField("시든 색", target);
        bright = EditorGUILayout.Slider("밝기", bright, 0.5f, 1.5f);
        contrast = EditorGUILayout.Slider("무늬 대비", contrast, 0.3f, 1.8f);
        keepHue = EditorGUILayout.Slider("원래 색 남기기", keepHue, 0f, 0.6f);
        GUI.enabled = true;
        allMats = EditorGUILayout.ToggleLeft("초록이 아닌 부분도 전부 칠하기 (보통은 끔: 줄기·껍질은 그대로)", allMats);
        var sel = Selection.gameObjects.Where(g => g.scene.IsValid()).ToArray();
        EditorGUILayout.LabelField($"선택: {sel.Length}개  /  바뀔 재질: {Targets(sel).Select(t => t.mat).Distinct().Count()}종");
        GUILayout.Space(6);
        if (GUILayout.Button("선택한 것 시들게 (다시 누르면 색 다시 적용)", GUILayout.Height(28))) Apply(sel);
        if (GUILayout.Button("선택한 것 원래 색으로")) Restore(sel);
    }

    IEnumerable<(Renderer r, int i, Material mat)> Targets(GameObject[] sel)
    {
        foreach (var r in sel.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Distinct())
        {
            var rec = r.GetComponent<EFDryRecord>();
            var mats = rec && rec.originals != null && rec.originals.Length == r.sharedMaterials.Length ? rec.originals : r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i]; if (!m) continue;
                string n = (m.name + " " + (m.mainTexture ? m.mainTexture.name : "")).ToLower();
                yield return (r, i, m);   // 재질 이름 상관없이 전부 → 텍스처에서 초록 부분만 바꿈
            }
        }
    }

    void Apply(GameObject[] sel)
    {
        var list = Targets(sel).ToList();
        if (list.Count == 0) { EditorUtility.DisplayDialog("시든 색", "선택한 것 안에 렌더러가 없어요. Hierarchy 에서 나무·연잎 오브젝트를 선택해 주세요.", "확인"); return; }
        if (!AssetDatabase.IsValidFolder("Assets/EverflowMap")) AssetDatabase.CreateFolder("Assets", "EverflowMap");
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/EverflowMap", "DryGrass");
        Undo.SetCurrentGroupName("시든 색으로");
        var made = new Dictionary<Material, Material>();
        var log = new List<string>();
        foreach (var m in list.Select(t => t.mat).Distinct())
        {
            var dm = MakeDry(m, list.First(t => t.mat == m).r, out string info);
            if (dm) made[m] = dm;
            log.Add(info);
        }
        foreach (var g in list.GroupBy(t => t.r))
        {
            var r = g.Key;
            var rec = r.GetComponent<EFDryRecord>();
            if (!rec) { rec = Undo.AddComponent<EFDryRecord>(r.gameObject); rec.originals = r.sharedMaterials; }
            var mats = rec.originals.ToArray();
            foreach (var (_, i, m) in g) if (made.TryGetValue(m, out var dm)) mats[i] = dm;
            Undo.RecordObject(rec, "시든 색"); rec.dry = mats;
            Undo.RecordObject(r, "시든 색"); r.sharedMaterials = mats;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("시든 색", $"렌더러 {list.Select(t => t.r).Distinct().Count()}개 바꿨어요.\n\n" + string.Join("\n", log) +
            "\n\n색이 마음에 안 들면 슬라이더/색을 바꾸고 다시 누르면 같은 파일을 덮어써요.", "확인");
    }

    void Restore(GameObject[] sel)
    {
        Undo.SetCurrentGroupName("원래 색으로");
        int n = 0;
        foreach (var rec in sel.SelectMany(g => g.GetComponentsInChildren<EFDryRecord>(true)).ToList())
        {
            var r = rec.GetComponent<Renderer>();
            if (r && rec.originals != null) { Undo.RecordObject(r, "원래 색"); r.sharedMaterials = rec.originals; n++; }
            Undo.DestroyObjectImmediate(rec);
        }
        EditorUtility.DisplayDialog("시든 색", $"{n}개 원래 색으로 돌렸어요.", "확인");
    }

    Material MakeDry(Material mat, Renderer r, out string info)
    {
        string texProp = mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") ? "_BaseMap" : "_MainTex";
        var tex = mat.HasProperty(texProp) ? mat.GetTexture(texProp) as Texture2D : null;
        string matPath = $"{OutDir}/{Safe(mat.name)}_LeafDry.mat";
        var dm = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!dm) { dm = new Material(mat); AssetDatabase.CreateAsset(dm, matPath); } else dm.CopyPropertiesFromMaterial(mat);
        Color tcol = sameAsGrass ? GrassTex : T;
        float con = sameAsGrass ? 1f : contrast, kh = sameAsGrass ? 0.08f : keepHue, tip = sameAsGrass ? 0.10f : 0f;
        var tg = YCC(tcol);
        // 틴트(곱하기 색)는 밝기만 남기고 회색으로 → 초록 틴트가 다시 덮지 않게
        foreach (var p in new[] { "_BaseColor", "_Color" })
            if (dm.HasProperty(p)) { var c = dm.GetColor(p); float l = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; dm.SetColor(p, new Color(l, l, l, c.a)); }
        if (tex && sameAsGrass)
        {   // 마른 풀 프롭이 이미 만든 같은 텍스처가 있으면 그대로 (+ 재질 색에 풀 색 곱하기)
            var exist = AssetDatabase.LoadAssetAtPath<Texture2D>($"{OutDir}/{tex.name}_dry.png");
            if (exist)
            {
                foreach (var p in new[] { "_BaseColor", "_Color" }) if (dm.HasProperty(p)) dm.SetColor(p, new Color(mul.r, mul.g, mul.b, dm.GetColor(p).a));
                dm.SetTexture(texProp, exist);
                if (texProp == "_BaseMap" && dm.HasProperty("_MainTex")) dm.SetTexture("_MainTex", exist);
                EditorUtility.SetDirty(dm); info = $"{mat.name}: 풀과 같은 텍스처 {exist.name} × {Hex(mul)}"; return dm;
            }
        }
        if (!tex)
        {
            Color bc = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            if (!allMats && Green(bc) < 0.5f) { info = $"{mat.name}: 텍스처 없고 초록 아님 → 그대로"; return null; }
            if (sameAsGrass) foreach (var p in new[] { "_BaseColor", "_Color" }) if (dm.HasProperty(p)) dm.SetColor(p, GrassTex * mul);
            if (!sameAsGrass) foreach (var p in new[] { "_BaseColor", "_Color" }) if (dm.HasProperty(p)) dm.SetColor(p, T);
            EditorUtility.SetDirty(dm); info = $"{mat.name}: 색만"; return dm;
        }
        var px = Read(tex, out int w, out int h);
        var mf = r.GetComponent<MeshFilter>();
        if (!allMats && px.Count(c => c.a > 0.4f && Green(c) > 0.5f) < px.Length * 0.01f)
        { info = $"{mat.name}: 초록 부분 없음 → 그대로"; return null; }
        Vector3 m = MeanUsed(px, w, h, mf ? mf.sharedMesh : null);
        var o = new Color[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.a < 0.02f) { o[i] = c; continue; }
            var y = YCC(c);
            float lift = Mathf.Clamp01((y.x - m.x) * 3f) * tip;
            var rr = RGB(new Vector3((y.x - m.x) * con + tg.x, (y.y - m.y) * kh + tg.y - lift * 0.5f, (y.z - m.z) * kh + tg.z + lift * 0.2f));
            if (sameAsGrass) rr *= mul;                      // 풀 Healthy/Dry 곱하기를 텍스처에 구워 넣음 (줄기는 안 건드리게)
            float wgt = allMats ? 1f : Green(c);
            rr = Color.Lerp(c, rr, wgt);
            rr.a = c.a; o[i] = rr;
        }
        string texPath = $"{OutDir}/{Safe(tex.name)}_{Safe(mat.name)}_dry.png";
        var nt = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        nt.SetPixels(o); nt.Apply(); File.WriteAllBytes(texPath, nt.EncodeToPNG()); DestroyImmediate(nt);
        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
        var ai = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
        var bi = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (bi)
        {
            bi.sRGBTexture = true; bi.alphaSource = TextureImporterAlphaSource.FromInput; bi.alphaIsTransparency = true;
            if (ai) { bi.maxTextureSize = ai.maxTextureSize; bi.filterMode = ai.filterMode; bi.mipmapEnabled = ai.mipmapEnabled; bi.wrapMode = ai.wrapMode; }
            bi.SaveAndReimport();
        }
        dm.SetTexture(texProp, AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        if (texProp == "_BaseMap" && dm.HasProperty("_MainTex")) dm.SetTexture("_MainTex", dm.GetTexture("_BaseMap"));
        EditorUtility.SetDirty(dm);
        info = sameAsGrass ? $"{mat.name}: {Hex(RGB(m))} → {Hex(tcol)} × {Hex(mul)}" : $"{mat.name}: {Hex(RGB(m))} → {Hex(T)}";
        return dm;
    }

    static float Green(Color c) => Mathf.Clamp01((c.g - Mathf.Max(c.r, c.b) - 0.015f) / 0.06f);

    static Vector3 MeanUsed(Color[] px, int w, int h, Mesh mesh)
    {
        Vector3 s = Vector3.zero; float n = 0;
        Vector2[] uv = null; int[] tri = null;
        try { if (mesh) { uv = mesh.uv; tri = mesh.triangles; } } catch { }
        if (uv != null && uv.Length > 0 && tri != null && tri.Length > 0)
        {
            var rnd = new System.Random(1);
            int step = Mathf.Max(3, tri.Length / 3 / 4000 * 3);
            for (int i = 0; i + 2 < tri.Length; i += step)
                for (int k = 0; k < 6; k++)
                {
                    float a = (float)rnd.NextDouble(), b = (float)rnd.NextDouble();
                    if (a + b > 1) { a = 1 - a; b = 1 - b; }
                    var u = uv[tri[i]] + (uv[tri[i + 1]] - uv[tri[i]]) * a + (uv[tri[i + 2]] - uv[tri[i]]) * b;
                    int x = Mathf.Clamp((int)(Mathf.Repeat(u.x, 1) * w), 0, w - 1), y = Mathf.Clamp((int)(Mathf.Repeat(u.y, 1) * h), 0, h - 1);
                    var c = px[y * w + x]; if (c.a < 0.4f) continue;
                    float gw = Green(c); s += YCC(c) * gw; n += gw;
                }
        }
        if (n < 50) { s = Vector3.zero; n = 0; foreach (var c in px) if (c.a >= 0.4f) { float gw = Green(c); s += YCC(c) * gw; n += gw; } }
        return n > 0 ? s / n : YCC(Color.gray);
    }
    static Color[] Read(Texture2D t, out int w, out int h)
    {
        w = t.width; h = t.height;
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active; Graphics.Blit(t, rt); RenderTexture.active = rt;
        var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0); tmp.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        var p = tmp.GetPixels(); DestroyImmediate(tmp); return p;
    }
    static Vector3 YCC(Color c) => new Vector3(0.299f * c.r + 0.587f * c.g + 0.114f * c.b,
        -0.168736f * c.r - 0.331264f * c.g + 0.5f * c.b, 0.5f * c.r - 0.418688f * c.g - 0.081312f * c.b);
    static Color RGB(Vector3 y) => new Color(Mathf.Clamp01(y.x + 1.402f * y.z),
        Mathf.Clamp01(y.x - 0.344136f * y.y - 0.714136f * y.z), Mathf.Clamp01(y.x + 1.772f * y.y), 1f);
    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());
}
