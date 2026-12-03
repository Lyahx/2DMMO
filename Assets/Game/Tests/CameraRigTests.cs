using NUnit.Framework;
using UnityEngine;

public class CameraRigTests
{
    [TestCase(0f, 1, 90f)]
    [TestCase(270f, 1, 0f)]
    [TestCase(0f, -1, 270f)]
    public void StepWrapsAround(float yaw, int step, float expected) =>
        Assert.AreEqual(expected, CameraRig.TargetYawAfterStep(yaw, step), 1e-4f);

    // The turn takes the short way round: 270 -> 0 is +90, 0 -> 270 is -90.
    [TestCase(270f, 0f, 0.5f, 315f)]
    [TestCase(0f, 270f, 0.5f, 315f)]
    [TestCase(0f, 90f, 0.5f, 45f)]
    [TestCase(90f, 180f, 0f, 90f)]
    [TestCase(90f, 180f, 1f, 180f)]
    public void YawTakesShortestPath(float from, float to, float t, float expected) =>
        Assert.AreEqual(expected, CameraRig.YawAt(from, to, t), 1e-3f);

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

    [Test]
    public void RotationDisabledByDefault()
    {
        var go = new GameObject("rig");
        try { Assert.IsFalse(go.AddComponent<CameraRig>().allowRotation); }
        finally { Object.DestroyImmediate(go); }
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
            Assert.AreEqual(rig.Yaw, camGo.transform.eulerAngles.y, 1e-3f);
            Assert.AreEqual(25f, camGo.GetComponent<Camera>().fieldOfView, 1e-3f);
            var offset = camGo.transform.position - target.transform.position;
            Assert.AreEqual(0f, Vector3.Distance(offset, CameraRig.CameraOffset(35f, rig.Yaw, 18f)), 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(camGo.transform.forward, -offset.normalized), 1e-4f, "camera looks at the target");
        }
        finally
        {
            Object.DestroyImmediate(rigGo);
            Object.DestroyImmediate(target);
        }
    }
}
