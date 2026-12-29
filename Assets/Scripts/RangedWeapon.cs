using UnityEngine;

/// <summary>
/// Handles semi-automatic and automatic firing, projectile spread, ammunition, fire-rate
/// cooldowns and shot effects.
/// </summary>
public class RangedWeapon : Weapon
{
    // True while an automatic weapon's trigger is being held.
    private bool triggerHeld;

    private void Update()
    {
        if (!triggerHeld || data == null)
            return;

        // Cancel automatic firing when a cutscene blocks player input.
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
    /// Attempts to fire a complete shot. Ammo, cooldown, muzzle flash and audio are applied
    /// once per shot regardless of pellet count.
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

        // Spawn one muzzle flash per shot, regardless of pellet count.
        if (data.muzzleFlashPrefab != null)
        {
            Instantiate(
                data.muzzleFlashPrefab,
                muzzle.position,
                muzzle.rotation
            );
        }

        // Generate the configured number of projectiles; single-projectile weapons use one
        // pellet.
        int pellets = Mathf.Max(1, data.pelletCount);

        for (int i = 0; i < pellets; i++)
        {
            Vector2 projectileDirection = GetSpreadDirection();
            FireSingleProjectile(projectileDirection);
        }

        // Play one gunshot sound per shot.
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
    /// Creates a single projectile. Shot-level audio and muzzle flash are handled by TryFire.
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
    /// Clears held-trigger state when the weapon is disabled, preventing continued automatic
    /// fire.
    /// </summary>
    private void OnDisable()
    {
        triggerHeld = false;
    }
}