using UnityEngine;

/// <summary>
/// Stores temporary run progress while the game is open.
/// 
/// This is NOT permanent save data.
/// It survives scene reloads because the fields are static,
/// but it resets when the game closes or when the main menu starts a new run.
/// 
/// Right now this stores:
/// - the player's equipped weapon at the current floor checkpoint
/// - the ammo remaining in that weapon if it is ranged
/// </summary>
public static class RunCheckpoint
{
    // True once we have intentionally saved a loadout checkpoint.
    // This matters because "saved unarmed" is different from "nothing has been saved yet."
    public static bool HasSavedLoadout { get; private set; }

    // The weapon the player had equipped at the checkpoint.
    // Null means the checkpoint intentionally saved the player as unarmed.
    static WeaponData savedEquippedWeapon;

    // Ammo only matters for ranged weapons.
    // Melee weapons use -1.
    static int savedAmmo = -1;

    /// <summary>
    /// Saves the player's currently equipped weapon and ammo.
    /// Call this when the player reaches a restart checkpoint,
    /// like entering Floor 2 after clearing Floor 1.
    /// </summary>
    public static void SaveLoadout(WeaponHolder holder)
    {
        // Do not corrupt the checkpoint if the player cannot be found.
        if (holder == null)
            return;

        HasSavedLoadout = true;

        // Save an intentional unarmed state.
        if (!holder.HasWeapon || holder.CurrentWeaponData == null)
        {
            savedEquippedWeapon = null;
            savedAmmo = -1;
            return;
        }

        savedEquippedWeapon = holder.CurrentWeaponData;

        if (savedEquippedWeapon.weaponType == WeaponType.Ranged)
            savedAmmo = holder.CurrentAmmo;
        else
            savedAmmo = -1;
    }

    /// <summary>
    /// Restores the checkpoint loadout onto the player.
    /// Returns true if a checkpoint loadout existed.
    /// </summary>
    public static bool RestoreLoadout(WeaponHolder holder)
    {
        if (!HasSavedLoadout || holder == null)
            return false;

        holder.RestoreCheckpointWeapon(savedEquippedWeapon, savedAmmo);
        return true;
    }

    /// <summary>
    /// Clears all temporary run checkpoint data.
    /// Call this when starting a new game from the main menu.
    /// </summary>
    public static void ResetRun()
    {
        HasSavedLoadout = false;
        savedEquippedWeapon = null;
        savedAmmo = -1;
    }
}