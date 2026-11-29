// Assets/EverflowMap/Runtime/EFRetileBackup.cs   (Editor 폴더 말고 일반 폴더)
// EFRetile(늘어난 모델 고치기)가 원래 메시·재질을 기억해 두는 용도. 게임 동작에는 영향 없음.
using UnityEngine;

[AddComponentMenu("")]
[DisallowMultipleComponent]
public class EFRetileBackup : MonoBehaviour
{
    public Mesh originalMesh;
    public Material[] originalMaterials;
}
