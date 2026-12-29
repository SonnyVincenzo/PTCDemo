using UnityEngine;
using System.Collections;

public class MeleeWeapon : Weapon
{
    [Header("Swing Animation")]
    [SerializeField] float swingAngle = 85f;
    [SerializeField] float swingDuration = 0.08f;
    [SerializeField] float returnDuration = 0.12f;

    [SerializeField] GameObject hitBloodPuffPrefab;

    [Header("Hit Blocking")]
    [Tooltip(
        "Layers that block melee attacks from reaching enemies. " +
        "Usually this should include real walls like Wall and SolidWall."
    )]
    [SerializeField] LayerMask obstacleMask;

    [Header("Window Cracking")]
    [Tooltip(
        "Layers that melee weapons can visually crack. " +
        "For your setup, set this to Window."
    )]
    [SerializeField] LayerMask crackableWindowMask;

    bool isSwinging;
    Quaternion baseLocalRotation;

    void Awake()
    {
        if (visualRoot != null)
        {
            baseLocalRotation = visualRoot.localRotation;
        }
    }

    public override void Initialize(WeaponHolder newOwner, WeaponData newData)
    {
        base.Initialize(newOwner, newData);

        if (visualRoot != null)
        {
            baseLocalRotation = visualRoot.localRotation;
        }
    }

    public override void StartAttack()
    {
        if (data == null) return;
        if (!CanAttack()) return;

        // Play the melee swing sound immediately.
        // This happens even if the swing misses.
        if (data.attackSound != null)
            AudioManager.I?.PlaySfxAtPosition(data.attackSound, transform.position);

        Vector2 origin = owner.transform.position;

        // The center of the melee hit area in front of the character.
        Vector2 hitPoint = origin + (Vector2)owner.transform.up * data.meleeRange;

        // First, check if the swing touched a crackable window.
        // This is separate from damaging enemies because windows are not IDamageable.
        TryCrackWindowInSwing(origin, hitPoint);

        Collider2D[] hits;

        if (data.meleeHitMask.value == 0)
        {
            hits = Physics2D.OverlapCircleAll(hitPoint, data.meleeRadius);
        }
        else
        {
            hits = Physics2D.OverlapCircleAll(hitPoint, data.meleeRadius, data.meleeHitMask);
        }

        foreach (Collider2D hit in hits)
        {
            if (hit == null) continue;

            // Exclude the attacker's own colliders.
            if (hit.GetComponentInParent<WeaponHolder>() == owner) continue;

            // Do not hit weapon pickups lying on the floor.
            if (hit.GetComponent<WeaponPickup>() != null) continue;

            IDamageable damageable = hit.GetComponentInParent<IDamageable>();

            if (damageable == null) continue;

            Vector2 targetPoint = hit.bounds.ClosestPoint(origin);

            // Check if a wall/obstacle blocks the melee hit.
            // This prevents melee from killing enemies through solid walls.
            if (obstacleMask.value != 0)
            {
                RaycastHit2D blockHit = Physics2D.Linecast(origin, targetPoint, obstacleMask);

                if (blockHit.collider != null)
                {
                    continue;
                }
            }

            // Register player melee damage for scoring. Points are awarded only if the damage
            // results in a kill.
            if (owner != null && owner.OwnerFaction == Faction.Player && ScoreManager.I != null)
            {
                MonoBehaviour damageableBehaviour = damageable as MonoBehaviour;

                if (damageableBehaviour != null)
                {
                    ScoreManager.I.RegisterDamage(
                        damageableBehaviour.gameObject,
                        owner.OwnerFaction,
                        ScoreKillMethod.Melee,
                        data
                    );
                }
            }

            damageable.TakeDamage(data.meleeDamage);

            // Play impact audio only when the swing hits a damageable target.
            if (data.hitSound != null)
                AudioManager.I?.PlaySfxAtPosition(data.hitSound, targetPoint);

            if (hitBloodPuffPrefab != null)
            {
                Vector3 puffPos = targetPoint;
                puffPos += (Vector3)(Random.insideUnitCircle * 0.1f);
                Instantiate(hitBloodPuffPrefab, puffPos, Quaternion.identity);
            }

            break;
        }

        nextAttackTime = Time.time + Mathf.Max(0.01f, data.meleeCooldown);

        // Trigger the torso attack animation for integrated weapon sprites.
        owner.PlayCurrentWeaponAttackAnimation();

        // Animate the separate held-weapon sprite when present; this is retained for
        // compatibility with standalone weapon visuals.
        if (!isSwinging && visualRoot != null && data.showSeparateHeldWeaponSprite)
        {
            StartCoroutine(PlaySwing());
        }
    }

    /// <summary>
    /// Checks for crackable window tiles within the swing area and replaces impacted tiles
    /// with cracked variants.
    /// </summary>
    void TryCrackWindowInSwing(Vector2 origin, Vector2 swingCenter)
    {
        if (crackableWindowMask.value == 0) return;

        Collider2D[] windowHits = Physics2D.OverlapCircleAll(
            swingCenter,
            data.meleeRadius,
            crackableWindowMask
        );

        foreach (Collider2D windowHit in windowHits)
        {
            if (windowHit == null) continue;

            CrackableWindowTilemap crackableWindow =
                windowHit.GetComponentInParent<CrackableWindowTilemap>();

            if (crackableWindow == null) continue;

            // Use the nearest collider point to locate the impacted window tile.
            Vector2 crackPoint = windowHit.ClosestPoint(swingCenter);

            // Use the swing center if ClosestPoint returns the same position.
            if ((crackPoint - swingCenter).sqrMagnitude < 0.0001f)
            {
                crackPoint = swingCenter;
            }

            crackableWindow.TryCrackAtWorldPoint(crackPoint, owner.transform.up);

            // One melee swing only needs to crack one window tile.
            break;
        }
    }

    IEnumerator PlaySwing()
    {
        isSwinging = true;

        Quaternion startRot = baseLocalRotation;
        Quaternion swingRot = baseLocalRotation * Quaternion.Euler(0f, 0f, -swingAngle);

        float t = 0f;

        while (t < swingDuration)
        {
            t += Time.deltaTime;
            float lerp = Mathf.Clamp01(t / swingDuration);
            visualRoot.localRotation = Quaternion.Lerp(startRot, swingRot, lerp);
            yield return null;
        }

        t = 0f;

        while (t < returnDuration)
        {
            t += Time.deltaTime;
            float lerp = Mathf.Clamp01(t / returnDuration);
            visualRoot.localRotation = Quaternion.Lerp(swingRot, baseLocalRotation, lerp);
            yield return null;
        }

        visualRoot.localRotation = baseLocalRotation;
        isSwinging = false;
    }

    void OnDrawGizmosSelected()
    {
        if (data == null || owner == null) return;

        Gizmos.color = Color.red;
        Vector3 hitPoint = owner.transform.position + owner.transform.up * data.meleeRange;
        Gizmos.DrawWireSphere(hitPoint, data.meleeRadius);
    }
}