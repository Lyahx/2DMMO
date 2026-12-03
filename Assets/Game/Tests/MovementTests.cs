using NUnit.Framework;
using UnityEngine;

public class MovementTests
{
    // Input "up" walks away from the camera: the camera rig's yaw turns it into a world direction.
    [TestCase(0f, 0f, 1f)]
    [TestCase(90f, 1f, 0f)]
    [TestCase(180f, 0f, -1f)]
    [TestCase(270f, -1f, 0f)]
    public void CameraRelativeMoveUpIsAwayFromCamera(float yaw, float x, float z)
    {
        var v = HeroMover.CameraRelativeMove(Vector2.up, yaw);
        Assert.AreEqual(x, v.x, 1e-4f);
        Assert.AreEqual(0f, v.y, 1e-4f);
        Assert.AreEqual(z, v.z, 1e-4f);
    }

    [TestCase(0f)]
    [TestCase(45f)]
    [TestCase(200f)]
    public void DiagonalIsNotFaster(float yaw)
    {
        Assert.AreEqual(1f, HeroMover.CameraRelativeMove(new Vector2(1f, 1f), yaw).magnitude, 1e-4f);
        Assert.AreEqual(0.5f, HeroMover.CameraRelativeMove(new Vector2(0.5f, 0f), yaw).magnitude, 1e-4f); // a half-pushed stick stays slow
    }

    // Against a rock controller.velocity alternates 0 / 0.52 per frame (measured in Play): the smoothed speed must stay idle, steady walking must not.
    [Test]
    public void SmoothSpeedHidesWallFlickerButNotWalking()
    {
        float s = 0f, max = 0f;
        for (int i = 0; i < 120; i++) { s = HeroMover.SmoothSpeed(s, i % 2 == 0 ? 0f : 0.52f, 1f / 60f); if (i > 30) max = Mathf.Max(max, s); }
        Assert.Less(max, HeroAnimator.IdleBelow);

        s = 0f;
        for (int i = 0; i < 6; i++) s = HeroMover.SmoothSpeed(s, 3f, 1f / 60f); // 0.1 s
        Assert.Greater(s, HeroAnimator.IdleBelow);
    }

    // A lightly pushed stick moves slower than IdleBelow but must still walk; a push into a rock (real speed far
    // under the asked one) must still idle.
    [Test]
    public void AnimSpeedWalksALightStickButIdlesAgainstAWall()
    {
        Assert.AreEqual(MoveAnim.Walk, HeroAnimator.AnimFor(HeroMover.AnimSpeed(0.45f, 0.45f, 0.15f), 4f), "light stick");
        Assert.AreEqual(MoveAnim.Idle, HeroAnimator.AnimFor(HeroMover.AnimSpeed(0.4f, 3f, 1f), 4f), "into a rock");
        Assert.AreEqual(MoveAnim.Idle, HeroAnimator.AnimFor(HeroMover.AnimSpeed(0.2f, 0.25f, 0.05f), 4f), "under the 0.1 input threshold");
        Assert.AreEqual(3f, HeroMover.AnimSpeed(3f, 3f, 1f), 1e-4f, "normal walking is untouched");
    }

}
