using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public class CameraRigTests
{
    [Test]
    public void OffsetLooksDownAtPitch()
    {
        var o = CameraRig.CameraOffset(35f, 0f, 18f);
        Assert.AreEqual(0f, o.x, 1e-3f);
        Assert.AreEqual(18f * Mathf.Sin(35f * Mathf.Deg2Rad), o.y, 1e-3f);
        Assert.AreEqual(-18f * Mathf.Cos(35f * Mathf.Deg2Rad), o.z, 1e-3f);
    }

    // At yaw 90 the camera is west of the target, so W (away from the camera) walks east: (1, 0, 0).
    [Test]
    public void OffsetRotatesWithYaw()
    {
        var o = CameraRig.CameraOffset(35f, 90f, 18f);
        Assert.AreEqual(-18f * Mathf.Cos(35f * Mathf.Deg2Rad), o.x, 1e-3f);
        Assert.AreEqual(0f, o.z, 1e-3f);
    }

    // Fixed camera (Karar #44): Z/C and the D-pad no longer turn it, so the rig reads no input at all.
    [Test]
    public void RigTakesNoInput() =>
        Assert.IsEmpty(typeof(CameraRig).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => f.FieldType == typeof(InputActionReference)).Select(f => f.Name));

    [Test]
    public void YawIsZeroAfterUpdate()
    {
        var rigGo = new GameObject("rig");
        var camGo = new GameObject("cam", typeof(Camera));
        try
        {
            camGo.transform.SetParent(rigGo.transform, false);
            rigGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            rigGo.AddComponent<CameraRig>().Tick(0.1f);
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, rigGo.transform.rotation), 1e-3f, "rig root yaw");
            Assert.AreEqual(0f, camGo.transform.eulerAngles.y, 1e-3f, "camera world yaw");
        }
        finally { Object.DestroyImmediate(rigGo); }
    }

    [Test]
    public void RigFollowsTargetAndPlacesChildCamera()
    {
        var target = new GameObject("target");
        var rigGo = new GameObject("rig");
        var camGo = new GameObject("cam", typeof(Camera));
        try
        {
            target.transform.position = new Vector3(3f, 0f, -2f);
            camGo.transform.SetParent(rigGo.transform, false);
            var rig = rigGo.AddComponent<CameraRig>();
            rig.target = target.transform;

            rig.Tick(0.1f); // follow factor 1 - exp(-10 * 0.1)
            Assert.AreEqual(0f, Vector3.Distance(rigGo.transform.position, target.transform.position * (1f - Mathf.Exp(-1f))), 1e-3f);

            rig.Tick(100f); // huge dt: caught up
            Assert.AreEqual(0f, Vector3.Distance(rigGo.transform.position, target.transform.position), 1e-3f);
            Assert.AreEqual(0f, camGo.transform.eulerAngles.y, 1e-3f);
            Assert.AreEqual(25f, camGo.GetComponent<Camera>().fieldOfView, 1e-3f);
            var offset = camGo.transform.position - target.transform.position;
            Assert.AreEqual(0f, Vector3.Distance(offset, CameraRig.CameraOffset(35f, 0f, 18f)), 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(camGo.transform.forward, -offset.normalized), 1e-4f, "camera looks at the target");
        }
        finally
        {
            Object.DestroyImmediate(rigGo);
            Object.DestroyImmediate(target);
        }
    }
}
