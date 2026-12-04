using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class HeroAnimTests
{
    const string GrassTexture = "Assets/Art/Diorama/tex_grass.png";
    const string SetPath = "Assets/Game/Data/HeroSprites.asset";

    [TestCase("hero_down_idle_0", 64, 64)]
    [TestCase("hero_side_swing_1", 96, 72)]
    public void ImporterMakesCrispHeroSprites(string name, int width, int height)
    {
        var path = $"Assets/Art/Hero/{name}.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        Assert.AreEqual(TextureImporterType.Sprite, ti.textureType);
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Assert.AreEqual(48f, sprite.pixelsPerUnit);
        Assert.AreEqual(new Rect(0, 0, width, height), sprite.rect);
        Assert.AreEqual(FilterMode.Point, ti.filterMode);
        Assert.IsFalse(ti.mipmapEnabled);
        Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression);

        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        Assert.AreEqual((int)SpriteAlignment.Custom, settings.spriteAlignment);
        Assert.AreEqual(0.5f, settings.spritePivot.x, 1e-4f);
        Assert.AreEqual(0f, settings.spritePivot.y, 1e-4f);
        Assert.AreEqual(SpriteMeshType.FullRect, settings.spriteMeshType);
    }

    [Test]
    public void ImporterMakesRepeatingTextures()
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(GrassTexture);
        Assert.AreEqual(TextureImporterType.Default, ti.textureType);
        Assert.AreEqual(TextureWrapMode.Repeat, ti.wrapMode);
        Assert.AreEqual(FilterMode.Point, ti.filterMode);
        Assert.IsFalse(ti.mipmapEnabled);
        Assert.AreEqual(TextureImporterCompression.Uncompressed, ti.textureCompression);
    }

    [Test]
    public void SpriteSetIsComplete()
    {
        var set = AssetDatabase.LoadAssetAtPath<DirectionalSpriteSet>(SetPath);
        Assert.IsNotNull(set, SetPath);
        foreach (Facing f in System.Enum.GetValues(typeof(Facing)))
            foreach (MoveAnim a in System.Enum.GetValues(typeof(MoveAnim)))
            {
                var frames = set.Get(f, a);
                Assert.AreEqual(a == MoveAnim.Idle ? 4 : 6, frames?.Length, $"{f} {a}");
                foreach (var s in frames) Assert.IsNotNull(s, $"{f} {a}");
            }
    }

    // worldForward is the hero's heading in the world; the camera's yaw turns it into what the player sees.
    [TestCase(0f, 0f, 1f, 0f, Facing.Up)]
    [TestCase(0f, 0f, -1f, 0f, Facing.Down)]
    [TestCase(1f, 0f, 0f, 0f, Facing.Right)]
    [TestCase(0f, 0f, 1f, 90f, Facing.Left)]
    [TestCase(0f, 0f, 1f, 180f, Facing.Down)]
    [TestCase(0f, 0f, 1f, 270f, Facing.Right)]
    [TestCase(1f, 0f, 1f, 0f, Facing.Right)] // diagonal: horizontal wins a tie
    // screen up-right (W+D) in world space at the other yaws: the tie must survive float noise from the rotation
    [TestCase(0.70710677f, 0f, -0.70710677f, 90f, Facing.Right)]
    [TestCase(-0.70710677f, 0f, -0.70710677f, 180f, Facing.Right)]
    [TestCase(-0.70710677f, 0f, 0.70710677f, 270f, Facing.Right)]
    [TestCase(-0.70710677f, 0f, 0.70710677f, 90f, Facing.Left)]
    public void ViewFacingFollowsCamera(float x, float y, float z, float yaw, Facing expected)
    {
        Assert.AreEqual(expected, HeroAnimator.ViewFacing(new Vector3(x, y, z), yaw));
    }

    // The same world vectors the 4-way test uses, now with their own diagonal views.
    [TestCase(0f, 0f, 1f, 0f, Facing.Up)]
    [TestCase(0f, 0f, -1f, 0f, Facing.Down)]
    [TestCase(-1f, 0f, 0f, 0f, Facing.Left)]
    [TestCase(0f, 0f, 1f, 90f, Facing.Left)]
    [TestCase(0f, 0f, 1f, 180f, Facing.Down)]
    [TestCase(1f, 0f, 1f, 0f, Facing.UpRight)]
    [TestCase(1f, 0f, -1f, 0f, Facing.DownRight)]
    [TestCase(-1f, 0f, -1f, 0f, Facing.DownLeft)]
    [TestCase(-1f, 0f, 1f, 0f, Facing.UpLeft)]
    [TestCase(0.70710677f, 0f, -0.70710677f, 90f, Facing.UpRight)] // W+D at yaw 90
    [TestCase(-0.70710677f, 0f, -0.70710677f, 180f, Facing.UpRight)]
    [TestCase(-0.70710677f, 0f, 0.70710677f, 270f, Facing.UpRight)]
    [TestCase(-0.70710677f, 0f, 0.70710677f, 90f, Facing.DownLeft)]
    public void ViewFacing8FollowsCamera(float x, float y, float z, float yaw, Facing expected)
    {
        Assert.AreEqual(expected, HeroAnimator.ViewFacing8(new Vector3(x, y, z), yaw));
    }

    // screenAngle: degrees clockwise from screen-up. The world heading is that screen direction turned by the camera yaw.
    static Facing AtScreenAngle(float screenAngle, float yaw) =>
        HeroAnimator.ViewFacing8(Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, screenAngle, 0f) * Vector3.forward, yaw);

    [TestCase(0f, Facing.Up)]
    [TestCase(45f, Facing.UpRight)]
    [TestCase(90f, Facing.Right)]
    [TestCase(135f, Facing.DownRight)]
    [TestCase(180f, Facing.Down)]
    [TestCase(225f, Facing.DownLeft)]
    [TestCase(270f, Facing.Left)]
    [TestCase(315f, Facing.UpLeft)]
    [TestCase(22.4f, Facing.Up)]        // either side of the Up/UpRight border
    [TestCase(22.6f, Facing.UpRight)]
    [TestCase(-22.4f, Facing.Up)]
    [TestCase(-22.6f, Facing.UpLeft)]
    [TestCase(67.4f, Facing.UpRight)]
    [TestCase(67.6f, Facing.Right)]
    [TestCase(157.4f, Facing.DownRight)]
    [TestCase(157.6f, Facing.Down)]
    public void ViewFacing8PicksTheSectorAtEveryYaw(float screenAngle, Facing expected)
    {
        foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
            Assert.AreEqual(expected, AtScreenAngle(screenAngle, yaw), $"yaw {yaw}");
    }

    // A heading exactly on a border lands on the same side at every yaw (the rotation adds float noise).
    [TestCase(22.5f, Facing.UpRight)]
    [TestCase(-22.5f, Facing.UpLeft)]
    [TestCase(67.5f, Facing.Right)]
    [TestCase(112.5f, Facing.DownRight)]
    [TestCase(157.5f, Facing.Down)]
    [TestCase(202.5f, Facing.Down)]
    public void ViewFacing8IsStableOnABorder(float screenAngle, Facing expected)
    {
        foreach (var yaw in new[] { 0f, 90f, 180f, 270f, 360f, -90f })
            Assert.AreEqual(expected, AtScreenAngle(screenAngle, yaw), $"yaw {yaw}");
    }

    [Test]
    public void OnlyTheLeftViewsAreMirrored()
    {
        foreach (Facing f in System.Enum.GetValues(typeof(Facing)))
            Assert.AreEqual(f == Facing.Left || f == Facing.DownLeft || f == Facing.UpLeft, HeroAnimator.Mirrored(f), f.ToString());
    }

    // Expected to fail until the art agent's hero_diagdown_* / hero_diagup_* PNGs are imported and the builder has run.
    [Test]
    public void DiagonalStripsAreTheirOwnArt()
    {
        var set = AssetDatabase.LoadAssetAtPath<DirectionalSpriteSet>(SetPath);
        foreach (MoveAnim a in System.Enum.GetValues(typeof(MoveAnim)))
            foreach (var diag in new[] { Facing.DownRight, Facing.UpRight })
            {
                var frames = set.Get(diag, a);
                Assert.AreEqual(a == MoveAnim.Idle ? 4 : 6, frames?.Length, $"{diag} {a}");
                CollectionAssert.AllItemsAreNotNull(frames, $"{diag} {a}");
                Assert.AreNotEqual(set.Get(Facing.Right, a)[0], frames[0], $"{diag} {a} reuses the side view");
            }
        Assert.AreNotEqual(set.Get(Facing.DownRight, MoveAnim.Idle)[0], set.Get(Facing.UpRight, MoveAnim.Idle)[0]);
    }

    [Test]
    public void FrameIndexLoops()
    {
        Assert.AreEqual(0, HeroAnimator.FrameIndex(0f, 10f, 6));
        Assert.AreEqual(1, HeroAnimator.FrameIndex(0.15f, 10f, 6));
        Assert.AreEqual(0, HeroAnimator.FrameIndex(0.65f, 10f, 6));
        Assert.AreEqual(0, HeroAnimator.FrameIndex(-1f, 10f, 6));
    }

    [Test]
    public void AnimForSpeed()
    {
        Assert.AreEqual(MoveAnim.Idle, HeroAnimator.AnimFor(0f, 4f));
        Assert.AreEqual(MoveAnim.Walk, HeroAnimator.AnimFor(3f, 4f));
        Assert.AreEqual(MoveAnim.Run, HeroAnimator.AnimFor(5f, 4f));
        Assert.AreEqual(MoveAnim.Idle, HeroAnimator.AnimFor(0.6f, 4f)); // sliding along a rock
    }

    // A push straight into a wall from standing still (real speed 0) must still turn the hero.
    [Test]
    public void DriveTurnsOnABlockedPushAndKeepsFacingWithoutInput()
    {
        var go = new GameObject("DriveTest");
        try
        {
            var animator = go.AddComponent<HeroAnimator>();
            animator.Drive(Vector3.right * 3f, 0f);
            Assert.AreEqual(Vector3.right, animator.WorldFacing);
            animator.Drive(Vector3.zero, 0f);
            Assert.AreEqual(Vector3.right, animator.WorldFacing);
        }
        finally { Object.DestroyImmediate(go); }
    }

    // A one-shot clip is stretched over its duration and holds the last frame.
    [Test]
    public void ClipFrameSpreadsOverTheDuration()
    {
        Assert.AreEqual(0, HeroAnimator.ClipFrame(0f, 0.28f, 3));
        Assert.AreEqual(1, HeroAnimator.ClipFrame(0.28f * 0.35f, 0.28f, 3), "the hit moment is swing frame 1");
        Assert.AreEqual(2, HeroAnimator.ClipFrame(0.27f, 0.28f, 3));
        Assert.AreEqual(2, HeroAnimator.ClipFrame(0.3f, 0.28f, 3));
    }
}
