using UnityEngine;

/// <summary>
/// Handles all ranged-weapon firing behaviour.
///
/// This supports:
/// - Semi-automatic weapons
/// - Fully automatic weapons
/// - Shotgun pellet spread
/// - Ammo consumption
/// - Empty-gun sounds
/// - One muzzle flash and one gunshot sound per trigger pull
/// </summary>
public class RangedWeapon : Weapon
{
    // True while an automatic weapon's trigger is being held.
    private bool triggerHeld;

    private void Update()
    {
        if (!triggerHeld || data == null)
            return;

        // Extra safety:
        // If a cutscene starts while an automatic weapon trigger is held,
        // immediately stop the weapon so it cannot keep firing in the background.
        if (owner != null &&
            owner.OwnerFaction == Faction.Player &&
            DialogueCutscene.IsAnyCutscenePlaying)
        {
            triggerHeld = false;
            return;
        }

        if (data.automatic)
        {
            TryFire();
        }
    }

    /// <summary>
    /// Starts an attack when the owner presses or holds the fire input.
    /// </summary>
    public override void StartAttack()
    {
        // Players cannot fire during dialogue cutscenes.
        if (owner != null &&
            owner.OwnerFaction == Faction.Player &&
            DialogueCutscene.IsAnyCutscenePlaying)
        {
            return;
        }

        if (data == null)
            return;

        // If the player tries to fire an empty gun, play the empty click once.
        if (!HasAmmo())
        {
            if (data.emptySound != null)
            {
                AudioManager.I?.PlaySfxAtPosition(
                    data.emptySound,
                    transform.position
                );
            }

            return;
        }

        if (data.automatic)
        {
            triggerHeld = true;
            TryFire();
        }
        else
        {
            TryFire();
        }
    }

    /// <summary>
    /// Attempts to fire one complete shot.
    ///
    /// Important:
    /// A shotgun shot may create several pellets, but the muzzle flash,
    /// gunshot sound, ammo use, and fire-rate cooldown should happen only once.
    /// </summary>
    private void TryFire()
    {
        if (!CanAttack())
            return;

        if (!HasAmmo())
            return;

        if (owner == null)
        {
            Debug.LogWarning("RangedWeapon has no WeaponHolder owner assigned.", this);
            return;
        }

        if (data.bulletPrefab == null)
        {
            Debug.LogWarning(
                $"Weapon '{data.weaponName}' has no bullet prefab assigned.",
                this
            );
            return;
        }

        // One unit of ammo is consumed per trigger pull,
        // even when a shotgun creates several pellets.
        if (!ConsumeAmmo(1))
            return;

        Transform muzzle = owner.Muzzle;

        // FIX:
        // Spawn the muzzle flash once per complete shot.
        // Previously this happened inside FireSingleProjectile(), which caused
        // shotguns to create one overlapping flash for every pellet.
        if (data.muzzleFlashPrefab != null)
        {
            Instantiate(
                data.muzzleFlashPrefab,
                muzzle.position,
                muzzle.rotation
            );
        }

        // Shotguns use pelletCount greater than one.
        // Normal guns should keep pelletCount at one.
        int pellets = Mathf.Max(1, data.pelletCount);

        for (int i = 0; i < pellets; i++)
        {
            Vector2 projectileDirection = GetSpreadDirection();
            FireSingleProjectile(projectileDirection);
        }

        // Play the gunshot sound once per trigger pull.
        // Shotguns should not play the same sound once for every pellet.
        if (data.attackSound != null)
        {
            AudioManager.I?.PlaySfxAtPosition(
                data.attackSound,
                muzzle.position
            );
        }

        // Apply the weapon's fire-rate cooldown once per full shot.
        nextAttackTime = Time.time + (1f / Mathf.Max(0.01f, data.fireRate));

        // Stop automatic firing and notify the owner when the gun runs empty.
        if (IsEmpty())
        {
            triggerHeld = false;
            owner.OnCurrentWeaponBecameEmpty();
        }
    }

    /// <summary>
    /// Returns one projectile direction with the weapon's configured spread.
    /// </summary>
    private Vector2 GetSpreadDirection()
    {
        Transform muzzle = owner.Muzzle;
        Vector2 baseDirection = muzzle.up;

        if (data.spreadAngle <= 0f)
        {
            return baseDirection.normalized;
        }

        float halfSpread = data.spreadAngle * 0.5f;
        float angleOffset = Random.Range(-halfSpread, halfSpread);

        Vector2 spreadDirection =
            Quaternion.Euler(0f, 0f, angleOffset) * baseDirection;

        return spreadDirection.normalized;
    }

    /// <summary>
    /// Creates one bullet or shotgun pellet.
    ///
    /// This method intentionally does not create a muzzle flash or play audio.
    /// Those effects belong to the complete shot and are handled once in TryFire().
    /// </summary>
    private void FireSingleProjectile(Vector2 direction)
    {
        Transform muzzle = owner.Muzzle;
        Quaternion bulletRotation = Quaternion.FromToRotation(Vector3.up, direction);

        GameObject bulletObject = Instantiate(
            data.bulletPrefab,
            muzzle.position,
            bulletRotation
        );

        Bullet bullet = bulletObject.GetComponent<Bullet>();

        if (bullet != null)
        {
            bullet.Initialize(
                owner.OwnerFaction,
                data.bulletSpeed,
                data.damage,
                data
            );
        }

        // Prevent the newly created bullet from immediately colliding
        // with the character that fired it.
        Collider2D bulletCollider = bulletObject.GetComponent<Collider2D>();

        if (bulletCollider != null)
        {
            Collider2D[] ownerColliders = owner.GetComponentsInChildren<Collider2D>();

            foreach (Collider2D ownerCollider in ownerColliders)
            {
                if (ownerCollider != null)
                {
                    Physics2D.IgnoreCollision(
                        bulletCollider,
                        ownerCollider,
                        true
                    );
                }
            }
        }
    }

    /// <summary>
    /// Releases an automatic weapon's held trigger.
    /// </summary>
    public override void StopAttack()
    {
        triggerHeld = false;
    }

    /// <summary>
    /// Clears the trigger state whenever the weapon object is disabled.
    ///
    /// This prevents automatic fire from continuing after:
    /// - Death
    /// - A cutscene
    /// - A floor being disabled
    /// - Unequipping or replacing the weapon
    /// </summary>
    private void OnDisable()
    {
        triggerHeld = false;
    }
}