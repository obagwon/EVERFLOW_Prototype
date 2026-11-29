// Assets/EverflowMap/Runtime/EFSwapRecord.cs   (Editor 폴더 말고 일반 폴더)
// 나무·바위 교체(EFESwap)가 숨긴 원래 오브젝트를 기억해 두는 용도. 게임 동작에는 영향 없음.
using UnityEngine;

[AddComponentMenu("")]
public class EFSwapRecord : MonoBehaviour
{
    public GameObject original;
    public Renderer[] hiddenRenderers;
    public Collider[] disabledColliders;
}
