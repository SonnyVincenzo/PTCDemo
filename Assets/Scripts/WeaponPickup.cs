using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class WeaponPickup : MonoBehaviour
{
    [SerializeField] WeaponData weaponData;
    [SerializeField] int ammoOverride = -1;

    [Header("Glow")]
    [SerializeField] Sprite glowSprite;
    [SerializeField] Color glowColor = new Color(1f, 1f, 0.3f, 0.45f);
    [SerializeField] Vector3 glowScale = new Vector3(1.6f, 1.6f, 1f);
    [SerializeField] int glowSortingOrderOffset = -1;
    [SerializeField] bool pulseGlow = true;
    [SerializeField] float pulseSpeed = 3f;
    [SerializeField] float pulseAmount = 0.08f;

    SpriteRenderer sr;
    Collider2D col;
    Rigidbody2D rb;

    Transform glowTransform;
    SpriteRenderer glowRenderer;
    Vector3 baseGlowScale;

    public WeaponData WeaponData => weaponData;
    public int AmmoOverride => ammoOverride;

    /// <summary>
    /// Returns true if this pickup is actually useful for an enemy AI.
    ///
    /// Important:
    /// - Melee weapons are always usable because they do not need ammo.
    /// - Ranged weapons are only usable if they have ammo.
    /// - ammoOverride == -1 means "use the weapon's normal full ammo".
    /// - ammoOverride == 0 means this is an empty dropped gun.
    /// 
    /// This prevents enemies from picking up empty guns just because
    /// the gun has a higher aiPriority than a melee weapon.
    /// </summary>
    public bool CanBeUsedByAI()
    {
        if (weaponData == null)
            return false;

        // Melee weapons can always attack, so enemies are allowed to pick them up.
        if (weaponData.weaponType == WeaponType.Melee)
            return true;

        // Ranged weapons need ammo.
        if (weaponData.weaponType == WeaponType.Ranged)
        {
            // If ammoOverride is -1, this is probably a normal map-placed pickup.
            // In that case, the weapon will receive its normal maxAmmo when picked up.
            int ammoEnemyWouldReceive = ammoOverride >= 0
                ? ammoOverride
                : weaponData.maxAmmo;

            return ammoEnemyWouldReceive > 0;
        }

        return false;
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        rb = GetComponent<Rigidbody2D>();

        col.isTrigger = true;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.simulated = true;
        }

        EnsureGlow();
        RefreshVisual();
    }

    void Update()
    {
        if (!pulseGlow || glowTransform == null) return;

        float t = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
        float scaleMul = Mathf.Lerp(1f - pulseAmount, 1f + pulseAmount, t);
        glowTransform.localScale = baseGlowScale * scaleMul;
    }

    public void SetWeaponData(WeaponData newData, int newAmmoOverride = -1)
    {
        weaponData = newData;
        ammoOverride = newAmmoOverride;
        RefreshVisual();
    }

    public void Pickup(WeaponHolder holder)
    {
        if (holder == null || weaponData == null)
            return;

        // Store the pickup position before destroying this GameObject.
        Vector3 pickupPosition = transform.position;

        // Give the weapon to the character.
        holder.PickupWeapon(weaponData, ammoOverride);

        // Play the pickup sound assigned to this weapon's WeaponData asset.
        if (weaponData.pickupSound != null)
        {
            AudioManager.I?.PlaySfxAtPosition(
                weaponData.pickupSound,
                pickupPosition
            );
        }

        Destroy(gameObject);
    }

    void RefreshVisual()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();

        if (weaponData != null && weaponData.worldSprite != null)
        {
            sr.sprite = weaponData.worldSprite;
        }

        EnsureGlow();

        if (glowRenderer != null)
        {
            glowRenderer.sortingLayerID = sr.sortingLayerID;
            glowRenderer.sortingOrder = sr.sortingOrder + glowSortingOrderOffset;
        }
    }

    void EnsureGlow()
    {
        if (glowTransform == null)
        {
            Transform existing = transform.Find("Glow");
            if (existing != null)
            {
                glowTransform = existing;
                glowRenderer = existing.GetComponent<SpriteRenderer>();
            }
        }

        if (glowTransform == null)
        {
            GameObject glow = new GameObject("Glow");
            glowTransform = glow.transform;
            glowTransform.SetParent(transform, false);
            glowTransform.localPosition = Vector3.zero;
            glowRenderer = glow.AddComponent<SpriteRenderer>();
        }

        if (glowRenderer != null)
        {
            glowRenderer.sprite = glowSprite;
            glowRenderer.color = glowColor;
            glowRenderer.maskInteraction = SpriteMaskInteraction.None;
        }

        baseGlowScale = glowScale;
        glowTransform.localScale = baseGlowScale;
    }
}