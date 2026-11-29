// Assets/EverflowMap/Runtime/EFKitDimmed.cs   (Editor 폴더 말고 일반 폴더)
// D 모델 교체(EFDKit)가 '꺼진 보석'을 어둡게 바꾸기 전 원래 재질을 기억해 두는 용도. 게임 동작에는 영향 없음.
using UnityEngine;

[AddComponentMenu("")]
[DisallowMultipleComponent]
public class EFKitDimmed : MonoBehaviour
{
    public Material[] originals;
}
