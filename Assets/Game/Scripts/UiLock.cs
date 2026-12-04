using System.Collections.Generic;
using UnityEngine;

// Holds the hero while a panel is open (the crystal's travel menu, a dialog) or a travel runs: no walking, swinging, rolling,
// skills, E or potion. The world keeps going. Owners Take and Release it; a destroyed owner (its scene unloaded under an
// open panel) holds nothing. It also holds for the rest of the frame the last owner let go in, so the press that closed a
// panel (E, Esc) never reaches the hero: E does not reopen what it just closed. Hero code reads Held (HeroCombat.CanAct).
public static class UiLock
{
    static readonly List<Object> owners = new();
    static int releasedFrame = -1;

    /// <summary>Some owner holds it now (Held also covers the frame it was let go in).</summary>
    public static bool Taken
    {
        get
        {
            owners.RemoveAll(o => o == null);
            return owners.Count > 0;
        }
    }

    /// <summary>What the hero obeys: taken, or let go this very frame.</summary>
    public static bool Held => Taken || Time.frameCount == releasedFrame;

    public static void Take(Object owner)
    {
        if (!owners.Contains(owner)) owners.Add(owner);
    }

    public static void Release(Object owner)
    {
        if (owners.Remove(owner)) releasedFrame = Time.frameCount;
    }

    /// <summary>A new run (Travel.NewRun): nobody holds it.</summary>
    public static void Clear()
    {
        owners.Clear();
        releasedFrame = -1;
    }
}
