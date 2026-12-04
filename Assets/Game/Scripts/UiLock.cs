using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

// Holds the hero while a panel is open (the crystal's travel menu, a dialog) or a travel runs: no walking, swinging, rolling,
// skills, E or potion. The world keeps going. Owners Take and Release it; a destroyed owner (its scene unloaded under an
// open panel) holds nothing. It also holds for the rest of the frame the last owner let go in, so the press that closed a
// panel (E, Esc) never reaches the hero: E does not reopen what it just closed. Hero code reads Held (HeroCombat.CanAct).
// A hit on the hero closes the panels (Interrupt), not a travel.
public static class UiLock
{
    static readonly List<(Object owner, Action close)> owners = new();
    static int releasedFrame = -1;

    /// <summary>The frame clock. A test steps it by hand: EditMode's Time.frameCount stays 0.</summary>
    public static Func<int> Frame = () => Time.frameCount;

    /// <summary>Some owner holds it now (Held also covers the frame it was let go in).</summary>
    public static bool Taken
    {
        get
        {
            owners.RemoveAll(o => o.owner == null);
            return owners.Count > 0;
        }
    }

    /// <summary>What the hero obeys: taken, or let go this very frame.</summary>
    public static bool Held => Taken || Frame() == releasedFrame;

    /// <summary>close: how a panel shuts when the hero is hurt (Interrupt); a travel gives none and runs on.</summary>
    public static void Take(Object owner, Action close = null)
    {
        if (!owners.Exists(o => o.owner == owner)) owners.Add((owner, close));
    }

    public static void Release(Object owner)
    {
        if (owners.RemoveAll(o => o.owner == owner) > 0) releasedFrame = Frame();
    }

    /// <summary>The hero was hit (or killed): every open panel closes. The world does not wait for a dialog.</summary>
    public static void Interrupt()
    {
        if (!Taken) return;
        foreach (var (_, close) in owners.ToArray()) close?.Invoke(); // a close Releases: iterate a copy
    }

    /// <summary>A new run (Travel.NewRun): nobody holds it.</summary>
    public static void Clear()
    {
        owners.Clear();
        releasedFrame = -1;
    }
}
