using UnityEngine;

// Keeps a sprite upright and turned to the camera's yaw. Pitch is ignored on purpose
// so the 35 degree camera tilt does not lay the sprite down.
public class Billboard : MonoBehaviour
{
    public static Quaternion BillboardRotation(float cameraYaw) => Quaternion.Euler(0f, cameraYaw, 0f);

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null) transform.rotation = BillboardRotation(cam.transform.eulerAngles.y);
    }
}
