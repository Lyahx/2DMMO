using NUnit.Framework;
using UnityEngine;

public class BillboardTests
{
    [Test]
    public void BillboardStaysUprightAndFacesYaw()
    {
        foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
        {
            var rotation = Billboard.BillboardRotation(yaw);
            var e = rotation.eulerAngles;
            Assert.AreEqual(0f, e.x, 1e-3f, $"pitch at yaw {yaw}");
            Assert.AreEqual(yaw, e.y, 1e-3f, $"yaw {yaw}");
            Assert.AreEqual(0f, e.z, 1e-3f, $"roll at yaw {yaw}");

            // A SpriteRenderer shows its front from local -Z. A camera with this yaw looks along (sin, 0, cos),
            // so the front must point back at it. Euler angles alone would also pass a 180 degree flip.
            float r = yaw * Mathf.Deg2Rad;
            var towardCamera = -new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
            Assert.AreEqual(0f, Vector3.Distance(rotation * Vector3.back, towardCamera), 1e-4f, $"front faces camera at yaw {yaw}");
        }
    }
}
