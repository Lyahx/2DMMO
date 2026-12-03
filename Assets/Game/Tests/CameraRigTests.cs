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

    // ---- shake ----

    [Test]
    public void ShakeFadesAndStopsWhenItsTimeIsUp()
    {
        var shake = new CameraShake();
        shake.Add(0.2f, 0.5f);
        Assert.AreEqual(0.2f, shake.Amplitude, 1e-5f);
        shake.Tick(0.1f);
        Assert.AreEqual(0.2f * 0.4f / 0.5f, shake.Amplitude, 1e-5f, "fades with the time left");
        Assert.Greater(shake.Offset.magnitude, 0f);
        Assert.LessOrEqual(shake.Offset.magnitude, shake.Amplitude * 1.4143f);
        Assert.AreEqual(0f, shake.Offset.z, "only across the screen plane");
        shake.Tick(0.4f);
        Assert.AreEqual(0f, shake.Amplitude);
        Assert.AreEqual(Vector3.zero, shake.Offset, "nothing left when the time is up");
    }

    [Test]
    public void TheStrongerShakeWins()
    {
        var shake = new CameraShake();
        shake.Add(0.05f, 2f);
        shake.Add(0.15f, 0.5f);
        Assert.AreEqual(0.15f, shake.Amplitude, 1e-5f, "a stronger one takes over");
        shake.Add(0.05f, 3f);
        Assert.AreEqual(0.15f, shake.Amplitude, 1e-5f, "a weaker one does not cut it down");
        shake.Tick(0.5f);
        Assert.AreEqual(0f, shake.Amplitude, "and was dropped, not queued");
        shake.Add(0.3f, 1f);
        shake.Stop();
        Assert.AreEqual(0f, shake.Amplitude);
        Assert.AreEqual(Vector3.zero, shake.Offset);
    }

    // A hit-stop sets timeScale 0 (rig.Tick gets dt 0): the shake still runs on real time and sits on top of the follow.
    [Test]
    public void ShakeMovesOnlyTheCameraAndRunsThroughAHitStop()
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
            rig.Tick(100f);

            CameraShake.Request(0.2f, 0.5f);
            Assert.AreEqual(0.2f, rig.Shake.Amplitude, 1e-5f, "the static request finds the rig");
            Time.timeScale = 0f;
            rig.Shake.Tick(0.1f);
            Assert.Less(rig.Shake.Amplitude, 0.2f, "fades while the game is frozen");
            rig.Tick(0f);
            Assert.AreEqual(0f, Vector3.Distance(target.transform.position, rigGo.transform.position), 1e-4f, "the follow is untouched");
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, rigGo.transform.rotation), 1e-3f);
            Assert.AreEqual(0f, camGo.transform.eulerAngles.y, 1e-3f, "yaw 0");
            var normal = CameraRig.CameraOffset(35f, 0f, 18f);
            Assert.Greater(Vector3.Distance(normal, camGo.transform.localPosition), 1e-3f, "the camera shakes");
            Assert.AreEqual(0f, Vector3.Distance(normal + rig.Shake.Offset, camGo.transform.localPosition), 1e-4f);

            rig.Shake.Tick(0.5f);
            rig.Tick(0f);
            Assert.AreEqual(0f, Vector3.Distance(normal, camGo.transform.localPosition), 1e-4f, "back in place");
        }
        finally
        {
            Time.timeScale = 1f;
            Object.DestroyImmediate(rigGo);
            Object.DestroyImmediate(target);
        }
    }
}
