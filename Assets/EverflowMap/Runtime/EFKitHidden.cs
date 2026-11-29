// Assets/EverflowMap/Runtime/EFKitHidden.cs   (Editor 폴더 말고 일반 폴더)
// D 모델 교체(EFDKit)가 꺼 둔 원래 렌더러와 조준 모델 목록을 기억해 두는 용도. 게임 동작에는 영향 없음.
using UnityEngine;

[AddComponentMenu("")]
[DisallowMultipleComponent]
public class EFKitHidden : MonoBehaviour
{
    public Renderer[] renderers;
    public MonoBehaviour aimOwner;
    public Object[] aimBackup;
}
