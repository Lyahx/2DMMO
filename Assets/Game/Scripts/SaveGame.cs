using System.IO;
using System.Linq;
using Game.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

// The game's one way to save: every save moment (arrival, a level-up, a hand-in, the boss, the chest, a buy or sell, quitting)
// calls Save(), which writes Session to the loaded slot and shows "Kaydedildi". With no slot loaded (Play started in Kat1 or
// the Diorama) it does nothing. Continue(slot) loads a slot and travels to its scene; the first hero there takes its health.
public static class SaveGame
{
    public const string LastSlotKey = "lastSlot"; // PlayerPrefs: the slot "Devam" picks

    static SaveSlots slots;

    /// <summary>The slot files: persistentDataPath in the game. Tests set a temp folder; null goes back to the real one.</summary>
    public static SaveSlots Slots
    {
        get => slots ??= new SaveSlots(Application.persistentDataPath);
        set => slots = value;
    }

    /// <summary>The scene the hero is in (tests swap it).</summary>
    public static System.Func<string> ActiveScene = () => SceneManager.GetActiveScene().name;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        Application.quitting -= Quit; // once, however many runs (domain reload is off)
        Application.quitting += Quit;
    }

    // Also when Play stops in the Editor: the slot is let go, so nothing after Play (tests, the Editor closing) writes to it.
    static void Quit()
    {
        Save();
        Session.Slot = null;
    }

    /// <summary>Writes Session to the loaded slot where the hero stands; true when it did. Skipped with no slot, outside
    /// Session.Places (nowhere a save could return to) and while the hero is dead (HeroRespawn saved the death already).</summary>
    public static bool Save()
    {
        string scene = ActiveScene();
        if (!Session.Places.Contains(scene)) return false;
        var hero = Object.FindAnyObjectByType<HeroCombat>();
        if (hero != null && !hero.Alive) return false;
        return Save(scene, hero != null ? hero.Health.Current : Stats.MaxHp(Session.Progression, Session.Inventory)); // no hero: it spawns full
    }

    /// <summary>Writes Session to the loaded slot as if the hero stood in scene with hp (the death: town, full); true when it did.
    /// Skipped with no slot. A disk error warns.</summary>
    public static bool Save(string scene, int hp)
    {
        if (Session.Slot is not int slot) return false;
        Session.Scene = scene;
        var hud = Object.FindAnyObjectByType<Hud>();
        try
        {
            Slots.Write(slot, Session.ToSave(hp));
        }
        catch (System.Exception e) when (e is IOException || e is System.UnauthorizedAccessException)
        {
            Debug.LogWarning("Save failed: " + e.Message);
            if (hud != null) hud.Warn("Kaydedilemedi");
            return false;
        }
        PlayerPrefs.SetInt(LastSlotKey, slot);
        PlayerPrefs.Save(); // a crash must not forget which slot "Devam" opens
        if (hud != null) hud.Saved();
        return true;
    }

    /// <summary>Loads the slot and travels to its scene; false, and nothing changes, for an empty or unreadable slot or mid-travel.</summary>
    public static bool Continue(int slot)
    {
        if (Travel.Busy || Slots.Read(slot, out var data) != SlotState.Ok) return false;
        if (data.Scene is Session.Kat2 or Session.Kat3 && !TravelMenu.SceneAvailable(data.Scene)) return false;
        Session.Load(data);
        Session.Slot = slot;
        Travel.Go(data.Scene);
        return true;
    }

    /// <summary>Real time played, counted only while a slot is loaded. The scene's hero calls it every frame.</summary>
    public static void Tick(float realDt)
    {
        if (Session.Slot != null) Session.AddPlayTime(realDt);
    }
}
