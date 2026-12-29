using UnityEngine;

/// <summary>
/// Stores the checkpoint weapon and remaining ammunition in static, session-only state. Data
/// persists across scene reloads and is cleared when starting a new run.
/// </summary>
public static class RunCheckpoint
{
    // Distinguishes an existing unarmed checkpoint from an unsaved checkpoint.
    public static bool HasSavedLoadout { get; private set; }

    // The weapon the player had equipped at the checkpoint.
    // Null means the checkpoint intentionally saved the player as unarmed.
    static WeaponData savedEquippedWeapon;

    // Ammo only matters for ranged weapons.
    // Melee weapons use -1.
    static int savedAmmo = -1;

    /// <summary>
    /// Captures the player's equipped weapon and remaining ammunition at a restart
    /// checkpoint.
    /// </summary>
    public static void SaveLoadout(WeaponHolder holder)
    {
        // Preserve the existing checkpoint if the player cannot be resolved.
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