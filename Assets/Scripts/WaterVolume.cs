using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class WaterVolume : MonoBehaviour
{
    BoxCollider box;

    void Awake()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    // Single place everything asks for water height.
    public float GetSurfaceY(Vector3 worldPos) => box.bounds.max.y;

    public bool Contains(Vector3 worldPos) => box.bounds.Contains(worldPos);
}