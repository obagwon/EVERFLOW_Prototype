// Assets/EverflowMap/Runtime/EFInteriorKitRecord.cs   (Editor 폴더 말고 일반 폴더)
// "풍차 내부 퍼즐 모델 적용" 도구가 숨긴 것·옮긴 것을 기억 → "되돌리기" 메뉴가 이걸 보고 원래대로.
using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("")]
[DisallowMultipleComponent]
public class EFInteriorKitRecord : MonoBehaviour
{
    public List<Renderer> hiddenRenderers = new List<Renderer>();
    public List<Collider> disabledColliders = new List<Collider>();
    public List<Transform> moved = new List<Transform>();
    public List<Transform> oldParents = new List<Transform>();
    public List<Vector3> oldPositions = new List<Vector3>();
    public List<Quaternion> oldRotations = new List<Quaternion>();
    public List<GameObject> created = new List<GameObject>();
}
