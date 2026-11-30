// Assets/EverflowMap/Runtime/EFDryOnRestore.cs   (Editor 폴더 말고 일반 폴더)
// 풍차 안 나무: 처음엔 시든 잎, 퍼즐을 끝내서 "Restored crown light" 가 켜지면 원래 초록 잎으로.
// (나무 잎은 먼저 "EVERFLOW/시든 색으로" 도구로 시들게 해 두어야 함 → 그때 생기는 EFDryRecord 를 씀)
using UnityEngine;

public class EFDryOnRestore : MonoBehaviour
{
    [Tooltip("이 빛의 밝기가 0 보다 커지면 '복원됨'으로 봄 (퍼즐 완료 때 팀원 스크립트가 켬)")]
    public Light restoredLight;
    public float threshold = 0.05f;
    [Tooltip("초록으로 돌아갈 때 걸리는 시간 (초). 0 이면 바로")]
    public float delay = 0.4f;
    [Tooltip("같이 시들고 같이 살아날 다른 오브젝트 (잎 발판·줄기 등)")]
    public GameObject[] alsoRestore;

    EFDryRecord[] records;
    bool restored;
    float timer = -1;

    void Start()
    {
        var list = new System.Collections.Generic.List<EFDryRecord>(GetComponentsInChildren<EFDryRecord>(true));
        if (alsoRestore != null) foreach (var g in alsoRestore) if (g) list.AddRange(g.GetComponentsInChildren<EFDryRecord>(true));
        records = list.ToArray();
        if (!restoredLight)
        {
            var go = GameObject.Find("Restored crown light");
            if (go) restoredLight = go.GetComponent<Light>();
        }
        SetDry(true);
    }

    void Update()
    {
        if (!restoredLight) return;
        bool on = restoredLight.enabled && restoredLight.gameObject.activeInHierarchy && restoredLight.intensity > threshold;
        if (on && !restored && timer < 0) timer = delay;
        if (!on && restored) { restored = false; SetDry(true); }
        if (timer >= 0)
        {
            timer -= Time.deltaTime;
            if (timer < 0) { restored = true; SetDry(false); }
        }
    }

    void SetDry(bool dry)
    {
        if (records == null) return;
        foreach (var r in records) if (r) r.SetDry(dry);
    }
}
