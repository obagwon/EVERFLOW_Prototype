// Assets/EverflowMap/Runtime/EFDryRecord.cs   (Editor 폴더 말고 일반 폴더)
// "시든 색으로" 도구가 바꾼 렌더러의 원래(초록) 재질을 기억. 나중에 회복 연출 때 이 목록으로 되돌리면 됨.
using UnityEngine;

[AddComponentMenu("")]
[DisallowMultipleComponent]
public class EFDryRecord : MonoBehaviour
{
    public Material[] originals;   // 초록(회복 후) 재질
    public Material[] dry;         // 시든(처음) 재질

    public void SetDry(bool isDry)
    {
        var r = GetComponent<Renderer>();
        if (r) r.sharedMaterials = isDry ? dry : originals;
    }
}
