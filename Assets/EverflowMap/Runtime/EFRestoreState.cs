// Assets/EverflowMap/Runtime/EFRestoreState.cs   (Editor 폴더 말고 일반 폴더)
// 전(시든) / 후(회복) 상태를 한 번에 바꾸는 스위치. 씬에 하나만 두기 (예: 빈 오브젝트 "EVERFLOW | Restore state")
//   - 후 상태에만 보일 것(꽃 묶음 등) 켜기/끄기, 전 상태에만 보일 것(마른 가지 등) 반대로
//   - 나무 잎·연잎 등 EFDryRecord 붙은 것: 시든 재질 ↔ 초록 재질
//   - 지형 바닥: 마른 바닥 칸 ↔ 회복 바닥(초록 풀 레이어 복사본)  ※ 칠한 무게는 그대로, 칸의 텍스처만 바꿈
//   - 꽃 디테일(Paint Details 로 칠한 꽃): 전 상태에서는 크기 0 → 안 보임, 후 상태에서 원래 크기. 칠한 자리는 그대로
//   - 풀 디테일(Paint Details 로 칠한 것): 마른 풀 ↔ 초록 풀 짝마다 교체 (+ 각자 Healthy/Dry 색). 칠한 자리·밀도는 그대로
// 편집 중: Inspector 버튼으로 전/후 보기 (저장은 '전' 상태로!)
// 플레이: 시작하면 지형을 복사본으로 바꾸고 '전' 상태로 시작 → 다른 스크립트에서 Restore() 부르면 '후' 상태
//          (플레이를 끄면 지형 파일은 원래대로)
using UnityEngine;
using System.Linq;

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
    [Tooltip("칠한 자리는 그대로 두고, 전 상태에서는 크기를 0으로 줄여 안 보이게 함")]
    public FlowerDetail[] flowerDetails;

    [System.Serializable]
    public class FlowerDetail
    {
        public GameObject prefab;          // 메시 디테일이면 프리팹
        public Texture2D texture;          // 텍스처(빌보드) 디테일이면 텍스처
        [HideInInspector] public float minW, maxW, minH, maxH;   // 원래 크기 (자동 저장)
    }

    [Header("상태 (보기용)")]
    public bool restored;

    void Start()
    {
        if (terrain)
        {
            var td = Instantiate(terrain.terrainData);
            terrain.terrainData = td;
            var col = terrain.GetComponent<TerrainCollider>(); if (col) col.terrainData = td;
        }
        Apply(false);
    }

    [ContextMenu("후 상태로 (플레이 중 테스트)")]
    public void Restore() => Apply(true);

    public void Apply(bool after)
    {
        restored = after;
        foreach (var g in afterOnly ?? new GameObject[0]) if (g) g.SetActive(after);
        foreach (var g in beforeOnly ?? new GameObject[0]) if (g) g.SetActive(!after);
        foreach (var rec in FindObjectsByType<EFDryRecord>(FindObjectsInactive.Include, FindObjectsSortMode.None)) rec.SetDry(!after);
        if (!terrain) return;
        var td = terrain.terrainData;
        var ls = td.terrainLayers;
        // 마른 바닥 칸 찾기 (마른 바닥이 있는 칸이 우선, 이미 바꿔 둔 칸이면 기억한 칸)
        int di = System.Array.IndexOf(ls, dryLayer);
        if (di >= 0) slot = di;
        else if (slot < 0 || slot >= ls.Length || ls[slot] != restoredLayer) slot = -1;
        if (slot >= 0 && restoredLayer)
        {
            // 회복 바닥이 이미 다른 칸에 있는 레이어(예: 원래 초록 풀)면 같은 레이어를 두 칸에 못 넣으니 복사본을 씀
            for (int i = 0; i < ls.Length; i++)
                if (i != slot && ls[i] == restoredLayer)
                {
                    var copy = Instantiate(restoredLayer); copy.name = restoredLayer.name + "_restored";
                    restoredLayer = copy; break;
                }
            var want = after ? restoredLayer : dryLayer;
            if (want && ls[slot] != want) { ls[slot] = want; td.terrainLayers = ls; }
        }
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
        foreach (var f in flowerDetails ?? new FlowerDetail[0])
        {
            if (f == null || (!f.prefab && !f.texture)) continue;
            for (int i = 0; i < ps.Length; i++)
            {
                bool hit = f.prefab ? ps[i].prototype == f.prefab : ps[i].prototypeTexture == f.texture;
                if (!hit) continue;
                const float tiny = 0.0001f;
                if (ps[i].maxHeight > tiny * 2) { f.minW = ps[i].minWidth; f.maxW = ps[i].maxWidth; f.minH = ps[i].minHeight; f.maxH = ps[i].maxHeight; }
                if (after && f.maxH > 0) { ps[i].minWidth = f.minW; ps[i].maxWidth = f.maxW; ps[i].minHeight = f.minH; ps[i].maxHeight = f.maxH; }
                if (!after) { ps[i].minWidth = ps[i].maxWidth = ps[i].minHeight = ps[i].maxHeight = tiny; }
                ch = true;
            }
        }
        if (ch) { td.detailPrototypes = ps; td.RefreshPrototypes(); }
    }
}
