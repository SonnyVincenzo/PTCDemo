using UnityEngine;

public class WeaponHolder : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Transform weaponPivot;
    [SerializeField] Transform muzzle;
    [SerializeField] RangedWeapon rangedWeaponPrefab;
    [SerializeField] MeleeWeapon meleeWeaponPrefab;

    [Header("Character Visuals")]
    [SerializeField] CharacterVisuals characterVisuals;

    [Header("Dropping")]
    [SerializeField] WeaponPickup weaponPickupPrefab;
    [SerializeField] Transform dropPoint;
    [SerializeField] float dropForwardOffset = 0.75f;

    [Header("Pickup Detection")]
    [SerializeField] float pickupRadius = 1.2f;

    [SerializeField] Faction ownerFaction = Faction.Player;
    public Faction OwnerFaction => ownerFaction;

    [Header("Start State")]
    [SerializeField] bool startArmed = false;
    [SerializeField] WeaponSlot startingSlot = WeaponSlot.Slot1;

    [Header("Owned Weapons By Slot")]
    [SerializeField] WeaponData slot1Weapon;
    [SerializeField] WeaponData slot2Weapon;
    [SerializeField] WeaponData slot3Weapon;

    Weapon currentWeapon;
    WeaponSlot currentEquippedSlot = WeaponSlot.None;

    public Transform WeaponPivot => weaponPivot != null ? weaponPivot : transform;
    public Transform Muzzle => muzzle != null ? muzzle : transform;
    public Weapon CurrentWeapon => currentWeapon;
    public WeaponData CurrentWeaponData => currentWeapon != null ? currentWeapon.Data : null;
    public bool HasWeapon => currentWeapon != null;
    public bool CurrentWeaponEmpty => currentWeapon != null && currentWeapon.IsEmpty();

    void Awake()
    {
        // WeaponHolder is on the root Player/Enemy object.
        // CharacterVisuals should be on the Visuals child object.
        if (characterVisuals == null)
            characterVisuals = GetComponentInChildren<CharacterVisuals>();
    }

    void Start()
    {
        if (startArmed)
            EquipSlot(startingSlot);
        else
            Unequip();
    }

    void Update()
    {
        if (!enabled) return;

        // During dialogue, the player should not be able to drop,
        // pick up, or continue firing weapons.
        if (ownerFaction == Faction.Player && DialogueCutscene.IsAnyCutscenePlaying)
        {
            StopAttack();
            return;
        }

        if (ownerFaction == Faction.Player && Input.GetMouseButtonDown(1))
        {
            InteractOrDrop();
        }
    }

    public float GetCurrentAttackRange()
    {
        if (currentWeapon == null || currentWeapon.Data == null) return 0f;

        switch (currentWeapon.Data.weaponType)
        {
            case WeaponType.Ranged:
                return 50f;
            case WeaponType.Melee:
                return currentWeapon.Data.meleeRange + currentWeapon.Data.meleeRadius;
            default:
                return 0f;
        }
    }

    public bool IsCurrentWeaponMelee()
    {
        return currentWeapon != null &&
               currentWeapon.Data != null &&
               currentWeapon.Data.weaponType == WeaponType.Melee;
    }

    public bool IsCurrentWeaponRanged()
    {
        return currentWeapon != null &&
               currentWeapon.Data != null &&
               currentWeapon.Data.weaponType == WeaponType.Ranged;
    }

    public void InteractOrDrop()
    {
        if (!enabled) return;

        // Prevent right-click pickup/drop during cutscenes.
        if (ownerFaction == Faction.Player && DialogueCutscene.IsAnyCutscenePlaying)
            return;

        WeaponPickup nearbyPickup = FindNearbyPickup();

        if (nearbyPickup != null)
        {
            nearbyPickup.Pickup(this);
            return;
        }

        DropCurrentWeapon();
    }

    WeaponPickup FindNearbyPickup()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, pickupRadius);

        float bestDist = float.MaxValue;
        WeaponPickup bestPickup = null;

        foreach (Collider2D hit in hits)
        {
            WeaponPickup pickup = hit.GetComponent<WeaponPickup>();
            if (pickup == null) continue;

            float dist = ((Vector2)pickup.transform.position - (Vector2)transform.position).sqrMagnitude;
            if (dist < bestDist)
            {
                bestDist = dist;
                bestPickup = pickup;
            }
        }

        return bestPickup;
    }

    public void PickupWeapon(WeaponData newWeapon, int ammoOverride = -1)
    {
        if (!enabled) return;
        if (newWeapon == null) return;

        WeaponSlot slot = newWeapon.weaponSlot;
        if (slot == WeaponSlot.None)
        {
            Debug.LogWarning($"Weapon '{newWeapon.weaponName}' has no slot assigned.", this);
            return;
        }

        WeaponData oldWeapon = GetWeaponInSlot(slot);

        if (oldWeapon != null)
        {
            DropWeapon(oldWeapon);
        }

        SetWeaponInSlot(slot, newWeapon);

        EquipInternal(newWeapon, ammoOverride);
        currentEquippedSlot = slot;
    }

    public void DropCurrentWeapon()
    {
        if (currentEquippedSlot == WeaponSlot.None) return;

        WeaponData equippedData = GetWeaponInSlot(currentEquippedSlot);
        if (equippedData == null) return;

        DropWeapon(equippedData);
        SetWeaponInSlot(currentEquippedSlot, null);
        Unequip();
    }

    public void EquipSlot(WeaponSlot slot)
    {
        WeaponData weaponData = GetWeaponInSlot(slot);
        if (weaponData == null) return;

        if (currentEquippedSlot == slot && currentWeapon != null && currentWeapon.Data == weaponData)
            return;

        EquipInternal(weaponData);
        currentEquippedSlot = slot;
    }

    WeaponData GetWeaponInSlot(WeaponSlot slot)
    {
        switch (slot)
        {
            case WeaponSlot.Slot1: return slot1Weapon;
            case WeaponSlot.Slot2: return slot2Weapon;
            case WeaponSlot.Slot3: return slot3Weapon;
            default: return null;
        }
    }

    void SetWeaponInSlot(WeaponSlot slot, WeaponData weaponData)
    {
        switch (slot)
        {
            case WeaponSlot.Slot1:
                slot1Weapon = weaponData;
                break;
            case WeaponSlot.Slot2:
                slot2Weapon = weaponData;
                break;
            case WeaponSlot.Slot3:
                slot3Weapon = weaponData;
                break;
        }
    }

    void DropWeapon(WeaponData weaponData)
    {
        if (weaponData == null || weaponPickupPrefab == null) return;

        Vector3 spawnPos = dropPoint != null
            ? dropPoint.position
            : transform.position + transform.up * dropForwardOffset;

        // Dropped weapons belong to the current floor's aftermath.
        // They hide when the floor hides and reappear when the player returns.
        Transform dropParent = FloorManager.I != null
            ? FloorManager.I.CurrentFloorAftermathRoot
            : null;

        WeaponPickup droppedPickup = Instantiate(
            weaponPickupPrefab,
            spawnPos,
            Quaternion.identity,
            dropParent
        );

        int ammoToStore = -1;
        if (currentWeapon != null &&
            currentWeapon.Data == weaponData &&
            weaponData.weaponType == WeaponType.Ranged)
        {
            ammoToStore = currentWeapon.CurrentAmmo;
        }

        droppedPickup.SetWeaponData(weaponData, ammoToStore);

        // Play the sound assigned to this weapon when it is dropped.
        if (weaponData.dropSound != null)
        {
            AudioManager.I?.PlaySfxAtPosition(
                weaponData.dropSound,
                spawnPos
            );
        }
    }

    void EquipInternal(WeaponData weaponData, int ammoOverride = -1)
    {
        if (weaponData == null) return;

        if (currentWeapon != null)
        {
            Destroy(currentWeapon.gameObject);
            currentWeapon = null;
        }

        switch (weaponData.weaponType)
        {
            case WeaponType.Ranged:
                if (rangedWeaponPrefab == null)
                {
                    Debug.LogError("WeaponHolder is missing a RangedWeapon prefab.", this);
                    return;
                }

                currentWeapon = Instantiate(rangedWeaponPrefab, WeaponPivot);
                currentWeapon.transform.localPosition = Vector3.zero;
                currentWeapon.transform.localRotation = Quaternion.identity;
                currentWeapon.Initialize(this, weaponData);

                if (ammoOverride >= 0)
                    currentWeapon.OverrideAmmo(ammoOverride);
                break;

            case WeaponType.Melee:
                if (meleeWeaponPrefab == null)
                {
                    Debug.LogError("WeaponHolder is missing a MeleeWeapon prefab.", this);
                    return;
                }

                currentWeapon = Instantiate(meleeWeaponPrefab, WeaponPivot);
                currentWeapon.transform.localPosition = Vector3.zero;
                currentWeapon.transform.localRotation = Quaternion.identity;
                currentWeapon.Initialize(this, weaponData);
                break;
        }

        // The weapon object handles gameplay.
        // The CharacterVisuals/Animator handles how the character looks.
        UpdateCharacterWeaponVisual(weaponData);
    }

    public void OnCurrentWeaponBecameEmpty()
    {
        if (currentWeapon == null) return;

        StopAttack();

        if (ownerFaction == Faction.Enemy)
        {
            DropCurrentWeapon();
        }
    }

    /// <summary>
    /// Plays the character's visible attack animation for the currently equipped weapon.
    ///
    /// The weapon script still controls damage.
    /// This only controls the torso animation.
    /// </summary>
    public void PlayCurrentWeaponAttackAnimation()
    {
        if (currentWeapon == null)
            return;

        if (currentWeapon.Data == null)
            return;

        characterVisuals?.PlayAttackAnimation(currentWeapon.Data.attackAnimationDuration);
    }

    public void StartAttack()
    {
        if (!enabled) return;

        // LMB can advance dialogue, but it should never shoot during dialogue.
        if (ownerFaction == Faction.Player && DialogueCutscene.IsAnyCutscenePlaying)
            return;

        if (currentWeapon == null)
            return;

        // Do not block empty guns here.
        // RangedWeapon needs to receive the attack request so it can play
        // the empty-gun click sound.
        currentWeapon.StartAttack();
    }

    public void StopAttack()
    {
        // Important:
        // Do NOT check "if (!enabled) return" here.
        // Even if WeaponHolder is disabled by a cutscene or death,
        // we still need to be able to force automatic weapons to stop firing.
        if (currentWeapon == null) return;

        currentWeapon.StopAttack();
    }

    public void Unequip()
    {
        if (currentWeapon != null)
        {
            Destroy(currentWeapon.gameObject);
            currentWeapon = null;
        }

        currentEquippedSlot = WeaponSlot.None;

        // No weapon equipped, so return to the normal unarmed full-body sprite.
        characterVisuals?.SetUnarmed();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, pickupRadius);
    }

    public bool TryPickupNearbyWeapon()
    {
        if (!enabled) return false;

        WeaponPickup nearbyPickup = FindNearbyPickup();
        if (nearbyPickup == null) return false;

        nearbyPickup.Pickup(this);
        return true;
    }

    public WeaponPickup GetBestPickupInRange(float radius)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, radius);

        WeaponPickup bestPickup = null;
        int bestScore = int.MinValue;
        float bestDist = float.MaxValue;

        foreach (Collider2D hit in hits)
        {
            WeaponPickup pickup = hit.GetComponent<WeaponPickup>();
            if (pickup == null) continue;
            if (pickup.WeaponData == null) continue;

            // Important AI fix:
            // Empty guns should not count as valid AI pickups.
            //
            // Without this, the enemy can do this forever:
            // 1. Pick up empty gun because it has high aiPriority.
            // 2. Realize the gun is empty.
            // 3. Pick up melee weapon.
            // 4. See the empty gun on the floor again.
            // 5. Pick it up again because its aiPriority is higher.
            //
            // This is what causes the enemy to freeze and switch back and forth.
            if (!pickup.CanBeUsedByAI())
                continue;

            int score = pickup.WeaponData.aiPriority;

            float dist = ((Vector2)pickup.transform.position - (Vector2)transform.position).sqrMagnitude;

            if (score > bestScore || (score == bestScore && dist < bestDist))
            {
                bestScore = score;
                bestDist = dist;
                bestPickup = pickup;
            }
        }

        return bestPickup;
    }

    public int GetCurrentWeaponPriority()
    {
        if (CurrentWeaponData == null) return -1;
        return CurrentWeaponData.aiPriority;
    }

    public bool TryPickupSpecificWeapon(WeaponPickup pickup)
    {
        if (!enabled) return false;
        if (pickup == null) return false;

        // Safety check:
        // Enemy AI should never intentionally pick up an unusable weapon.
        // This mainly prevents empty ranged weapons from being picked up.
        //
        // The player can still pick up empty guns through InteractOrDrop(),
        // because this method is mainly used by the enemy AI.
        if (ownerFaction == Faction.Enemy && !pickup.CanBeUsedByAI())
            return false;

        pickup.Pickup(this);
        return true;
    }

    public int CurrentAmmo
    {
        get
        {
            if (currentWeapon == null || currentWeapon.Data == null) return 0;
            if (currentWeapon.Data.weaponType != WeaponType.Ranged) return 0;
            return currentWeapon.CurrentAmmo;
        }
    }

    public int MaxAmmo
    {
        get
        {
            if (currentWeapon == null || currentWeapon.Data == null) return 0;
            if (currentWeapon.Data.weaponType != WeaponType.Ranged) return 0;
            return currentWeapon.Data.maxAmmo;
        }
    }

    public bool HasRangedWeaponEquipped
    {
        get
        {
            return currentWeapon != null &&
                   currentWeapon.Data != null &&
                   currentWeapon.Data.weaponType == WeaponType.Ranged;
        }
    }

    /// <summary>
    /// Restores the player's checkpoint weapon.
    /// 
    /// This is intentionally different from normal pickup/drop logic:
    /// - it does not spawn dropped weapons
    /// - it does not search for pickups
    /// - it directly recreates the saved equipped weapon
    /// 
    /// This should mainly be used by RunCheckpoint after a scene reload.
    /// </summary>
    public void RestoreCheckpointWeapon(WeaponData weaponData, int ammoOverride = -1)
    {
        StopAttack();

        slot1Weapon = null;
        slot2Weapon = null;
        slot3Weapon = null;

        if (weaponData == null)
        {
            Unequip();
            return;
        }

        WeaponSlot slot = weaponData.weaponSlot;

        if (slot == WeaponSlot.None)
        {
            Debug.LogWarning($"Cannot restore checkpoint weapon '{weaponData.weaponName}' because it has no WeaponSlot.", this);
            Unequip();
            return;
        }

        SetWeaponInSlot(slot, weaponData);

        EquipInternal(weaponData, ammoOverride);

        currentEquippedSlot = slot;
    }

    /// <summary>
    /// Tells the character Animator which full-body weapon pose to use.
    ///
    /// The actual Weapon object still exists for gameplay.
    /// This only changes the character's visible stance.
    /// </summary>
    void UpdateCharacterWeaponVisual(WeaponData weaponData)
    {
        if (characterVisuals == null)
            return;

        if (weaponData == null)
        {
            characterVisuals.SetUnarmed();
            return;
        }

        characterVisuals.SetWeaponStance(weaponData.characterStance);
    }
}