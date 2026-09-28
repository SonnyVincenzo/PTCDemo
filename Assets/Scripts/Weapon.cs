using UnityEngine;

public abstract class Weapon : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] protected WeaponData data;
    [SerializeField] protected SpriteRenderer spriteRenderer;
    [SerializeField] protected Transform visualRoot;

    protected WeaponHolder owner;
    protected float nextAttackTime;
    protected int currentAmmo;

    public WeaponData Data => data;
    public int CurrentAmmo => currentAmmo;

    public virtual void Initialize(WeaponHolder newOwner, WeaponData newData)
    {
        owner = newOwner;
        data = newData;

        if (spriteRenderer != null && data != null)
        {
            // The Weapon object still exists for gameplay logic:
            // - shooting
            // - ammo
            // - fire rate
            // - melee range
            // - attack cooldown
            //
            // But visually, your new system uses full-body character sprites
            // that already include the weapon in the character's hands.
            //
            // So normally, this separate held weapon SpriteRenderer should be hidden.
            bool shouldShowHeldSprite =
                data.showSeparateHeldWeaponSprite &&
                data.heldSprite != null;

            spriteRenderer.enabled = shouldShowHeldSprite;

            if (shouldShowHeldSprite)
            {
                spriteRenderer.sprite = data.heldSprite;
            }
        }

        if (visualRoot != null && data != null)
        {
            // These are still kept for compatibility with the old hovering-weapon system.
            // You can ignore these for your new full-body weapon pose sprites.
            visualRoot.localPosition = data.heldLocalPosition;
            visualRoot.localRotation = Quaternion.Euler(data.heldLocalRotation);
            visualRoot.localScale = data.heldLocalScale;
        }

        if (data != null && data.weaponType == WeaponType.Ranged)
            currentAmmo = Mathf.Max(0, data.maxAmmo);
        else
            currentAmmo = 0;
    }

    public void OverrideAmmo(int ammo)
    {
        currentAmmo = Mathf.Max(0, ammo);
    }

    public virtual bool CanAttack()
    {
        return data != null && Time.time >= nextAttackTime;
    }

    public virtual bool HasAmmo()
    {
        if (data == null) return false;
        if (data.weaponType != WeaponType.Ranged) return true;
        return currentAmmo > 0;
    }

    protected virtual bool ConsumeAmmo(int amount = 1)
    {
        if (data == null) return false;
        if (data.weaponType != WeaponType.Ranged) return true;

        if (currentAmmo < amount)
            return false;

        currentAmmo -= amount;
        return true;
    }

    public bool IsEmpty()
    {
        return data != null &&
               data.weaponType == WeaponType.Ranged &&
               currentAmmo <= 0;
    }

    public abstract void StartAttack();

    public virtual void StopAttack()
    {
    }
}