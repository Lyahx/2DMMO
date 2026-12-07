using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;

public class ControlsTests
{
    const string AssetPath = "Assets/Game/Input/Controls.inputactions";

    // action -> the keyboard/mouse paths it must have (every action also needs a gamepad binding)
    static readonly (string action, string[] paths)[] Expected =
    {
        ("Move", new[] { "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d" }),
        ("Run", new[] { "<Keyboard>/leftShift" }),
        ("Attack", new[] { "<Mouse>/leftButton" }),
        ("Dodge", new[] { "<Keyboard>/space" }),
        ("Skill1", new[] { "<Keyboard>/1" }),
        ("Skill2", new[] { "<Keyboard>/2" }),
        ("Skill3", new[] { "<Keyboard>/3" }),
        ("Skill4", new[] { "<Keyboard>/4" }),
        ("Potion", new[] { "<Keyboard>/q" }),
        ("Interact", new[] { "<Keyboard>/e", "<Keyboard>/enter" }), // Enter also picks in the travel menu
        ("Pause", new[] { "<Keyboard>/escape" }),
        ("Inventory", new[] { "<Keyboard>/i" }),
        ("Map", new[] { "<Keyboard>/tab" }),
        ("Skills", new[] { "<Keyboard>/p" }),
        ("Professions", new[] { "<Keyboard>/k" }),
    };
    static readonly string[] NoGamepadYet = { "Inventory", "Skills", "Professions" }; // spec: the inventory's, the skill path's and the professions' gamepad buttons come later

    [Test]
    public void EveryV1ActionIsBound()
    {
        var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        Assert.IsNotNull(asset, AssetPath);
        var map = asset.FindActionMap("Player");
        Assert.IsNotNull(map, "Player map");
        CollectionAssert.AreEquivalent(Expected.Select(e => e.action), map.actions.Select(a => a.name), "no extra actions (CameraLeft/Right went with Karar #44)");
        foreach (var (name, keys) in Expected)
        {
            var action = map.FindAction(name);
            Assert.IsNotNull(action, name);
            var paths = action.bindings.Select(b => b.path).ToList();
            foreach (var key in keys) CollectionAssert.Contains(paths, key, $"{name} keyboard/mouse");
            if (NoGamepadYet.Contains(name)) continue;
            Assert.IsTrue(paths.Any(p => p.StartsWith("<Gamepad>/", StringComparison.Ordinal)), $"{name} has no gamepad binding");
        }
        CollectionAssert.Contains(map.FindAction("Potion").bindings.Select(b => b.path).ToList(), "<Gamepad>/dpad/up");
        var gamepad = map.bindings.Where(b => b.path.StartsWith("<Gamepad>/", StringComparison.Ordinal)).Select(b => b.path).ToList();
        CollectionAssert.AllItemsAreUnique(gamepad, "no gamepad button does two things");
    }
}
