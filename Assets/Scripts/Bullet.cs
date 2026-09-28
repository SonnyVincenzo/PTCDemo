using UnityEngine;

public enum Faction { Player, Enemy }

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    public Faction faction;
    public float speed = 60f;
    public int damage = 1;

    // The weapon that fired this bullet.
    // This lets the scoring system know which gun caused the kill.
    WeaponData sourceWeaponData;

    [Tooltip("Layers this bullet should actually stop on, damage, or create normal wall impacts against.")]
    public LayerMask hitMask;

    [Header("Safety")]
    public float safetyTimeout = 10f;

    [Header("Effects")]
    [SerializeField] GameObject hitBloodPuffPrefab;
    [SerializeField] GameObject wallImpactPrefab;

    [Header("Faction Hit Masks")]
    [SerializeField] LayerMask playerBulletHitMask;
    [SerializeField] LayerMask enemyBulletHitMask;

    [Header("Pass-Through Visual Hits")]
    [Tooltip(
        "Layers the bullet should be allowed to pass through, but still visually affect. " +
        "For your setup, put Window here. You can also include InvisibleWall, but it will only matter if that object has a script that reacts to being hit."
    )]
    [SerializeField] LayerMask passThroughVisualHitMask;

    Rigidbody2D rb;
    Collider2D col;

    // Used to raycast from the previous bullet position to the current bullet position.
    // This lets us detect pass-through windows even though the bullet no longer physically collides with them.
    Vector2 previousPosition;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Keep this as a normal collider.
        // We will use the Physics 2D Layer Collision Matrix to decide what bullets pass through.
        col.isTrigger = false;
    }

    void OnEnable()
    {
        previousPosition = rb != null ? rb.position : (Vector2)transform.position;

        ApplyVelocity();

        if (safetyTimeout > 0f)
        {
            Invoke(nameof(Die), safetyTimeout);
        }
    }

    void FixedUpdate()
    {
        CheckPassThroughVisualHits();

        if (rb != null)
        {
            previousPosition = rb.position;
        }
    }

    public void Initialize(
        Faction newFaction,
        float newSpeed,
        int newDamage,
        WeaponData newSourceWeaponData = null
    )
    {
        faction = newFaction;
        speed = newSpeed;
        damage = newDamage;
        sourceWeaponData = newSourceWeaponData;

        // Player bullets and enemy bullets can have different real hit masks.
        hitMask = (faction == Faction.Player) ? playerBulletHitMask : enemyBulletHitMask;

        ApplyVelocity();
    }

    void ApplyVelocity()
    {
        if (rb == null) return;

        rb.linearVelocity = (Vector2)transform.up * speed;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other, other.ClosestPoint(transform.position));
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.collider == null) return;

        Vector2 hitPoint = collision.contactCount > 0
            ? collision.GetContact(0).point
            : collision.collider.ClosestPoint(transform.position);

        HandleHit(collision.collider, hitPoint);
    }

    /// <summary>
    /// Detects things the bullet is allowed to pass through but should still visually affect.
    /// Example: windows that should crack but not stop bullets.
    /// </summary>
    void CheckPassThroughVisualHits()
    {
        if (rb == null) return;
        if (passThroughVisualHitMask.value == 0) return;

        Vector2 currentPosition = rb.position;
        Vector2 travel = currentPosition - previousPosition;
        float distance = travel.magnitude;

        if (distance <= 0.0001f) return;

        Vector2 direction = travel / distance;

        RaycastHit2D[] hits = Physics2D.RaycastAll(
            previousPosition,
            direction,
            distance,
            passThroughVisualHitMask
        );

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null) continue;

            // This cracks windows without stopping the bullet.
            TryCrackWindow(hit.collider, hit.point);
        }
    }

    void HandleHit(Collider2D other, Vector2 hitPoint)
    {
        if (other == null) return;

        // Do not let bullets hit weapons lying on the floor.
        if (other.GetComponent<WeaponPickup>() != null) return;

        // Do not hit your own faction.
        if (faction == Faction.Player && other.gameObject.layer == LayerMask.NameToLayer("Player")) return;
        if (faction == Faction.Enemy && other.gameObject.layer == LayerMask.NameToLayer("Enemy")) return;

        // Ignore other bullets.
        if (other.GetComponent<Bullet>() != null) return;

        bool maskUnset = hitMask.value == 0;
        bool layerAllowed = ((1 << other.gameObject.layer) & hitMask.value) != 0;

        if (!maskUnset && !layerAllowed) return;

        // This is still useful if you ever make a window block bullets again.
        // If bullets are set up to pass through windows correctly,
        // window cracking will usually happen in FixedUpdate instead.
        TryCrackWindow(other, hitPoint);

        IDamageable dmg = other.GetComponentInParent<IDamageable>();

        if (dmg != null)
        {
            // Tell the scoring system that this enemy/boss was hit by a player ranged attack.
            // Score is not awarded here yet.
            // Score is awarded only if this damage actually kills the target.
            if (faction == Faction.Player && ScoreManager.I != null)
            {
                MonoBehaviour damageableBehaviour = dmg as MonoBehaviour;

                if (damageableBehaviour != null)
                {
                    ScoreManager.I.RegisterDamage(
                        damageableBehaviour.gameObject,
                        faction,
                        ScoreKillMethod.Ranged,
                        sourceWeaponData
                    );
                }
            }

            dmg.TakeDamage(damage);

            if (hitBloodPuffPrefab != null)
            {
                Vector3 puffPos = transform.position + (Vector3)(Random.insideUnitCircle * 0.1f);
                Instantiate(hitBloodPuffPrefab, puffPos, Quaternion.identity);
            }

            Die();
            return;
        }

        if (wallImpactPrefab != null)
        {
            Vector2 outwardOffset = -(Vector2)transform.up * 0.05f;
            Vector3 impactPos = (Vector3)(hitPoint + outwardOffset);
            Instantiate(wallImpactPrefab, impactPos, Quaternion.identity);
        }

        Die();
    }

    /// <summary>
    /// If the hit collider belongs to a crackable window Tilemap,
    /// tell that Tilemap to swap the hit tile to the cracked version.
    /// </summary>
    void TryCrackWindow(Collider2D other, Vector2 hitPoint)
    {
        CrackableWindowTilemap crackableWindow = other.GetComponentInParent<CrackableWindowTilemap>();

        if (crackableWindow == null) return;

        crackableWindow.TryCrackAtWorldPoint(hitPoint, transform.up);
    }

    void Die()
    {
        CancelInvoke();
        Destroy(gameObject);
    }
}

public interface IDamageable
{
    void TakeDamage(int amount);
}