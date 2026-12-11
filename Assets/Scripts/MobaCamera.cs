using UnityEngine;

public class MobaCamera : MonoBehaviour
{
    [SerializeField] private Vector3 offset = new  Vector3(0f, 14f, -9f);
    
    [SerializeField] private float followSpeed = 8f;
    
    private Transform target;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        if (target == null) return;
        
        transform.position = target.position + offset;
        transform.LookAt(target.position);
    }

    private void LateUpdate()
    {
        if (target == null)  return;
        
        Vector3 desired = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desired, Time.deltaTime * followSpeed);
    }
}
