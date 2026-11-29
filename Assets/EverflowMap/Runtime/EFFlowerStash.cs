// Assets/EverflowMap/Runtime/EFFlowerStash.cs   (Editor 폴더 말고 일반 폴더)
// 전 상태에서 숨긴 "칠한 꽃 디테일"을 보관하는 파일 (EFRestoreState 가 자동으로 만들고 씀)
//   꽃이 칠해진 칸만 골라 저장(빈 칸은 저장 안 함) → 파일이 작음
using UnityEngine;
using System.Collections.Generic;

public class EFFlowerStash : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public TerrainData terrain;
        public Object proto;          // 꽃 프리팹 또는 텍스처
        public int w, h;
        public int[] cells;           // 칠해진 칸 번호 (y * w + x)
        public byte[] values;         // 그 칸의 값
    }
    public List<Entry> entries = new List<Entry>();

    public Entry Find(TerrainData td, Object proto) => entries.Find(e => e.terrain == td && e.proto == proto);

    // 지형의 꽃 칠을 저장 (칠한 게 하나도 없으면 저장 안 함 → 이미 숨긴 상태를 0 으로 덮어쓰지 않게)
    public bool Save(TerrainData td, Object proto, int[,] map)
    {
        int h = map.GetLength(0), w = map.GetLength(1);
        var cells = new List<int>(); var vals = new List<byte>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (map[y, x] > 0) { cells.Add(y * w + x); vals.Add((byte)Mathf.Min(255, map[y, x])); }
        if (cells.Count == 0) return false;
        var e = Find(td, proto);
        if (e == null) { e = new Entry { terrain = td, proto = proto }; entries.Add(e); }
        e.w = w; e.h = h; e.cells = cells.ToArray(); e.values = vals.ToArray();
        return true;
    }

    public int[,] Load(TerrainData td, Object proto, int w, int h)
    {
        var e = Find(td, proto);
        if (e == null || e.w != w || e.h != h || e.cells == null) return null;
        var map = new int[h, w];
        for (int i = 0; i < e.cells.Length; i++) map[e.cells[i] / w, e.cells[i] % w] = e.values[i];
        return map;
    }
}
