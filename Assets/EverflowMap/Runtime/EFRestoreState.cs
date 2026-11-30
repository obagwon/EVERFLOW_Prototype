// Assets/EverflowMap/Runtime/EFRestoreState.cs   (Editor 폴더 말고 일반 폴더)
// 전(시든) / 후(회복) 상태를 한 번에 바꾸는 스위치. 씬에 하나만 두기 (예: 빈 오브젝트 "EVERFLOW | Restore state")
//   - 후 상태에만 보일 것(꽃 묶음 등) 켜기/끄기, 전 상태에만 보일 것(마른 가지 등) 반대로
//   - 나무 잎·연잎 등 EFDryRecord 붙은 것: 시든 재질 ↔ 초록 재질
//   - 지형 바닥: 마른 바닥 칸 ↔ 회복 바닥(초록 풀 레이어 복사본)  ※ 칠한 무게는 그대로, 칸의 텍스처만 바꿈
//   - 꽃 디테일(Paint Details 로 칠한 꽃): 전 상태에서는 칠을 보관함(EF_FlowerStash)으로 옮겨 숨김, 후 상태에서 그대로 다시 칠함
//   - 풀 디테일(Paint Details 로 칠한 것): 마른 풀 ↔ 초록 풀 짝마다 교체 (+ 각자 Healthy/Dry 색). 칠한 자리·밀도는 그대로
// 편집 중: Inspector 버튼으로 전/후 보기 (저장은 '전' 상태로!)
// 플레이: 편집용 TerrainData의 복제본에서 '전' 상태와 '후' 상태를 전환
using UnityEngine;

public class EFRestoreState : MonoBehaviour
{
    [Header("오브젝트")]
    [Tooltip("후 상태에만 보임 (꽃 묶음 등)")] public GameObject[] afterOnly;
    [Tooltip("전 상태에만 보임 (마른 가지·낙엽 등)")] public GameObject[] beforeOnly;

    [Header("지형 바닥")]
    public Terrain terrain;
    public TerrainLayer dryLayer;        // layer_ground_dry (전)
    public TerrainLayer restoredLayer;   // 회복 바닥 (후) — 초록 풀 레이어 복사본. 비우면 편집 버튼이 만들어 줌
    [HideInInspector] public int slot = -1;

    [Header("풀 디테일 (Paint Details 로 칠한 풀) — 마른 것 ↔ 초록 것 짝")]
    public GrassPair[] grass;

    [System.Serializable]
    public class GrassPair
    {
        public GameObject dry;      // 예: Grass1_Dry
        public GameObject green;    // 예: Grass1
        public Color dryHealthy = new Color32(0x49, 0x58, 0x3C, 0xFF), dryDry = new Color32(0x69, 0x71, 0x60, 0xFF);
        public Color greenHealthy = Color.white, greenDry = new Color32(0xD8, 0xD8, 0xC8, 0xFF);
    }

    [Header("꽃 디테일 (Paint Details 로 칠한 꽃) — 후 상태에만 보임")]
    [Tooltip("전 상태에서는 칠한 꽃을 보관함(Stash)에 옮겨 두고 지형에서 지움 → 후 상태에서 다시 칠함")]
    public FlowerDetail[] flowerDetails;
    [Tooltip("숨긴 꽃 칠을 보관하는 파일 (비우면 편집 버튼이 Assets/EverflowMap/EF_FlowerStash 로 만들어 줌)")]
    public EFFlowerStash stash;

    [System.Serializable]
    public class FlowerDetail
    {
        public GameObject prefab;          // 메시 디테일이면 프리팹
        public Texture2D texture;          // 텍스처(빌보드) 디테일이면 텍스처
    }

    [Header("상태 (보기용)")]
    public bool restored;

    readonly System.Collections.Generic.Dictionary<TerrainData, TerrainData> terrainCopies = new();
    readonly System.Collections.Generic.List<(Terrain terrain, TerrainCollider collider, TerrainData original)> terrainBindings = new();
    EFFlowerStash runtimeStash;

    void Start()
    {
        if (stash != null)
        {
            runtimeStash = Instantiate(stash);
            runtimeStash.hideFlags = HideFlags.DontSave;
        }
        foreach (var t in AllTerrains())
        {
            var original = t.terrainData;
            if (!original || t.gameObject.scene != gameObject.scene) continue;
            if (!terrainCopies.TryGetValue(original, out var copy))
            {
                copy = Instantiate(original);
                copy.hideFlags = HideFlags.DontSave;
                terrainCopies.Add(original, copy);
            }
            var collider = t.GetComponent<TerrainCollider>();
            if (collider != null && collider.terrainData != original) collider = null;
            terrainBindings.Add((t, collider, original));
            t.terrainData = copy;
            if (collider != null) collider.terrainData = copy;
        }
        Apply(false);
    }

    void OnDestroy()
    {
        if (terrainBindings.Count == 0 && runtimeStash == null) return;
        foreach (var (terrain, collider, original) in terrainBindings)
        {
            if (terrain != null) terrain.terrainData = original;
            if (collider != null) collider.terrainData = original;
        }
        foreach (var copy in terrainCopies.Values) ReleaseCopy(copy);
        ReleaseCopy(runtimeCopy);
        ReleaseCopy(runtimeStash);
    }

    static void ReleaseCopy(Object copy)
    {
        if (copy == null) return;
        if (Application.isPlaying) Destroy(copy);
        else DestroyImmediate(copy);
    }

    // 지형이 여러 조각(타일)이면 전부
    public static Terrain[] AllTerrains() => FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    TerrainLayer runtimeCopy;

    [ContextMenu("후 상태로 (플레이 중 테스트)")]
    public void Restore() => Apply(true);

    public void Apply(bool after)
    {
        restored = after;
        foreach (var g in afterOnly ?? new GameObject[0]) if (g) g.SetActive(after);
        foreach (var g in beforeOnly ?? new GameObject[0]) if (g) g.SetActive(!after);
        foreach (var rec in FindObjectsByType<EFDryRecord>(FindObjectsInactive.Include, FindObjectsSortMode.None)) rec.SetDry(!after);
        var rl = restoredLayer;
        foreach (var t in AllTerrains())
        {
            var td = t.terrainData; if (!td) continue;
            var original = Application.isPlaying ? terrainBindings.Find(binding => binding.terrain == t).original : td;
            if (!original) continue;
            var ls = td.terrainLayers;
            // 회복 바닥이 이미 다른 칸에 있는 레이어(예: 원래 초록 풀)면 같은 레이어를 두 칸에 못 넣으니 복사본
            if (rl && dryLayer && System.Array.IndexOf(ls, dryLayer) >= 0 && System.Array.IndexOf(ls, rl) >= 0)
            {
                if (!runtimeCopy) { runtimeCopy = Instantiate(rl); runtimeCopy.name = rl.name + "_restored"; }
                rl = runtimeCopy;
            }
            int from;
            if (after) from = System.Array.IndexOf(ls, dryLayer);
            else
            {
                from = runtimeCopy ? System.Array.IndexOf(ls, runtimeCopy) : -1;
                if (from < 0 && restoredLayer && restoredLayer.name.Contains("restored")) from = System.Array.IndexOf(ls, restoredLayer);
            }
            var want = after ? rl : dryLayer;
            if (from >= 0 && want) { ls[from] = want; td.terrainLayers = ls; }
            ApplyDetails(td, original, after);
        }
    }

    void ApplyDetails(TerrainData td, TerrainData original, bool after)
    {
        var ps = td.detailPrototypes; bool ch = false;
        foreach (var g in grass ?? new GrassPair[0])
        {
            if (g == null || !g.dry || !g.green) continue;
            for (int i = 0; i < ps.Length; i++)
                if (ps[i].prototype && (ps[i].prototype == g.dry || ps[i].prototype == g.green))
                {
                    ps[i].prototype = after ? g.green : g.dry;
                    ps[i].healthyColor = after ? g.greenHealthy : g.dryHealthy;
                    ps[i].dryColor = after ? g.greenDry : g.dryDry;
                    ch = true;
                }
        }
        if (ch) { td.detailPrototypes = ps; td.RefreshPrototypes(); }
        ApplyFlowers(td, original, after);
    }

    // 꽃: 크기를 0 으로 줄이면 Unity 가 메모리를 한없이 잡다가 꺼짐 → 칠한 데이터를 보관함으로 옮기는 방식
    void ApplyFlowers(TerrainData td, TerrainData original, bool after)
    {
        var flowerStash = Application.isPlaying ? runtimeStash : stash;
        if (!flowerStash || flowerDetails == null) return;
        var ps = td.detailPrototypes; int w = td.detailWidth, h = td.detailHeight;
        foreach (var f in flowerDetails)
        {
            if (f == null || (!f.prefab && !f.texture)) continue;
            Object key = f.prefab ? (Object)f.prefab : f.texture;
            for (int i = 0; i < ps.Length; i++)
            {
                bool hit = f.prefab ? ps[i].prototype == f.prefab : ps[i].prototypeTexture == f.texture;
                if (!hit) continue;
                var cur = td.GetDetailLayer(0, 0, w, h, i);
                if (after)
                {
                    var map = flowerStash.Load(original, key, w, h);
                    if (map != null) td.SetDetailLayer(0, 0, i, map);
                }
                else
                {
                    flowerStash.Save(original, key, cur);
                    td.SetDetailLayer(0, 0, i, new int[h, w]);
                }
            }
        }
    }
}
