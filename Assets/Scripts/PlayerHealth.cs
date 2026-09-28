using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    public int health = 1;
    public bool disableControlOnDeath = true;
    public MonoBehaviour[] toDisableOnDeath;

    [Header("Audio")]
    [SerializeField] private AudioClip deathSound;

    [SerializeField] GameObject bloodDecalPrefab;

    // Make the player corpse stay pinned
    Vector3 _deadPos;
    Quaternion _deadRot;
    bool _dead;

    CharacterVisuals characterVisuals;
    WeaponHolder weaponHolder;
    Rigidbody2D rb;

    void Awake()
    {
        characterVisuals = GetComponentInChildren<CharacterVisuals>();
        weaponHolder = GetComponent<WeaponHolder>();
        rb = GetComponent<Rigidbody2D>();
    }

    public void TakeDamage(int amount)
    {
        if (_dead) return;

        health -= amount;

        if (health <= 0)
        {
            Die();
            Debug.Log("Player died");
        }
    }

    void Die()
    {
        _dead = true;
        if (deathSound != null)
            AudioManager.I?.PlaySfxAtPosition(deathSound, transform.position);
        _deadPos = transform.position;
        _deadRot = transform.rotation;

        if (bloodDecalPrefab != null)
        {
            // Spawn the blood decal close to the player.
            // 2f was too large because that means up to 2 full tiles away.
            float bloodSpawnRadius = 0.25f;

            Vector3 bloodOffset = (Vector3)(Random.insideUnitCircle * bloodSpawnRadius);
            Vector3 bloodPos = transform.position + bloodOffset;

            // Keep the blood decal on the 2D plane.
            bloodPos.z = 0f;

            Transform bloodParent = FloorManager.I != null
                ? FloorManager.I.CurrentFloorAftermathRoot
                : null;

            Instantiate(bloodDecalPrefab, bloodPos, Quaternion.identity, bloodParent);
        }

        // stop attacking first
        weaponHolder?.StopAttack();

        // drop weapon for immersion
        weaponHolder?.DropCurrentWeapon();

        // fully disable weapon interactions after dropping
        if (weaponHolder != null)
            weaponHolder.enabled = false;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        if (disableControlOnDeath)
        {
            var pc = GetComponent<PlayerController>();
            if (pc) pc.enabled = false;
        }

        foreach (var mb in toDisableOnDeath)
        {
            if (mb) mb.enabled = false;
        }

        characterVisuals?.ShowDeathSprite();

        foreach (var c in GetComponentsInChildren<Collider2D>())
            c.enabled = false;

        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");

        GameManager.I?.OnPlayerDied();

        enabled = false;
    }

    void LateUpdate()
    {
        if (_dead)
        {
            transform.SetPositionAndRotation(_deadPos, _deadRot);
        }
    }
}