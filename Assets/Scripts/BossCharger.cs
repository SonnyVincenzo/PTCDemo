using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class BossCharger : MonoBehaviour, IDamageable
{
    enum BossState
    {
        Chasing,
        Windup,
        Charging,
        Recovering,
        Dead
    }

    [Header("Target")]
    [Tooltip("Optional. If empty, the boss automatically finds the player.")]
    [SerializeField] Transform player;

    [Header("Movement")]
    [Tooltip("Normal walking speed. Set this close to your normal Enemy moveSpeed.")]
    [SerializeField] float walkSpeed = 8f;

    [Tooltip("Boss only starts chasing if the player is inside this distance.")]
    [SerializeField] float aggroRadius = 18f;

    [Header("Obstacle Avoidance")]
    [Tooltip(
        "Layers that physically block the boss while he is walking. " +
        "Usually include SolidWall, InvisibleWall, Window, and solid furniture. " +
        "If left empty, the boss uses Charge Obstacle Mask as a fallback."
    )]
    [SerializeField] LayerMask movementObstacleMask;

    [Tooltip("How far ahead the boss checks for obstacles while walking.")]
    [SerializeField] float obstacleProbeDistance = 1.1f;

    [Tooltip("How long the boss keeps a chosen side-step before checking for a new one.")]
    [SerializeField] float avoidanceRecheckTime = 0.15f;

    [Tooltip("How often the boss checks whether he is pushing against an obstacle without moving.")]
    [SerializeField] float stuckCheckInterval = 0.25f;

    [Tooltip("If the boss moves less than this during a stuck check, he counts as stuck.")]
    [SerializeField] float stuckMoveThreshold = 0.05f;

    [Tooltip("How long the boss strongly favors a sideways escape direction after becoming stuck.")]
    [SerializeField] float stuckNudgeTime = 0.4f;

    [Tooltip("Enable temporarily to display obstacle-check rays in the Scene view during Play Mode.")]
    [SerializeField] bool drawAvoidanceDebug = false;

    [Header("Charge Attack")]
    [Tooltip("Boss can only start charging when the player is within this range.")]
    [SerializeField] float chargeStartRange = 9f;

    [Tooltip("Minimum time between charge attempts.")]
    [SerializeField] float minChargeDelay = 1.4f;

    [Tooltip("Maximum time between charge attempts.")]
    [SerializeField] float maxChargeDelay = 2.8f;

    [Tooltip("How long the boss pauses before launching the charge. This is the player's warning window.")]
    [SerializeField] float chargeWindupTime = 0.45f;

    [Tooltip("How fast the boss moves while charging.")]
    [SerializeField] float chargeSpeed = 30f;

    [Tooltip("Maximum time the boss keeps charging if he does not hit anything.")]
    [SerializeField] float maxChargeTime = 0.75f;

    [Tooltip("Tiny pause after a charge. This is NOT a stun. The boss can still be damaged during this.")]
    [SerializeField] float recoveryTime = 0.25f;

    [Tooltip(
        "Layers that stop the boss charge. " +
        "Include SolidWall, InvisibleWall, Window, and solid furniture. " +
        "Do NOT include Player."
    )]
    [SerializeField] LayerMask chargeObstacleMask;

    [Header("Punch / Contact Kill")]
    [Tooltip("If the player gets this close, the boss kills them unless they are dodging.")]
    [SerializeField] float punchRange = 1.05f;

    [Tooltip("This should be very high because your player normally has 1 health.")]
    [SerializeField] int punchDamage = 999;

    [Header("Health")]
    [Tooltip("Boss health. If your SMG bullets deal 1 damage, 20 health means 20 bullets.")]
    [SerializeField] int maxHealth = 20;

    [Tooltip("How long the boss punch sprite should stay visible.")]
    [SerializeField] float punchAnimationDuration = 0.18f;

    [Tooltip("Prevents the punch animation from restarting every physics frame while touching the player.")]
    [SerializeField] float punchVisualCooldown = 0.35f;
    [Tooltip("Tiny delay before the punch actually damages the player. This gives the punch sprite time to appear.")]
    [SerializeField] float punchDamageDelay = 0.07f;

    bool punchKillInProgress;
    float nextPunchVisualTime;

    [Header("Audio")]
    [Tooltip("Sound played when the boss begins swinging or lunging with a punch.")]
    [SerializeField] private AudioClip punchSwingSound;

    [Tooltip("Sound played only when the boss's punch successfully hits the player.")]
    [SerializeField] private AudioClip punchHitSound;

    [Header("Visuals")]
    [SerializeField] CharacterVisuals characterVisuals;
    [SerializeField] GameObject bloodDecalPrefab;

    Rigidbody2D rb;
    Collider2D col;

    BossState state = BossState.Chasing;

    int currentHealth;
    bool isDead;

    float stateTimer;
    float nextChargeTimer;

    Vector2 chargeDirection;

    // Direction currently chosen for walking around an obstacle.
    Vector2 avoidanceDirection;

    // Retains the selected avoidance direction briefly to reduce steering jitter.
    float avoidanceTimer;

    // Values used to detect when the boss is trying to move but is not changing position.
    Vector2 lastStuckCheckPosition;
    float stuckCheckTimer;
    float stuckTimer;

    // The movement direction requested before obstacle steering modified it.
    Vector2 lastDesiredMoveDirection;

    public bool IsDead => isDead;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();

        currentHealth = maxHealth;

        if (characterVisuals == null)
            characterVisuals = GetComponentInChildren<CharacterVisuals>();

        if (player == null)
        {
            PlayerController playerController = FindFirstObjectByType<PlayerController>();

            if (playerController != null)
                player = playerController.transform;
        }

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            // Start stuck detection from the boss's real starting position.
            lastStuckCheckPosition = rb.position;
        }

        ResetChargeTimer();
    }

    void OnDisable()
    {
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    void Update()
    {
        if (isDead)
            return;

        // Use the boss velocity for walk animation direction.
        if (rb != null)
            characterVisuals?.SetMoveVector(rb.linearVelocity);
    }

    void FixedUpdate()
    {
        if (isDead)
            return;

        if (player == null)
        {
            StopMoving();
            return;
        }

        if (GameManager.I != null && GameManager.I.PlayerDead)
        {
            StopMoving();
            return;
        }

        Vector2 bossPos = rb.position;
        Vector2 playerPos = player.position;

        Vector2 toPlayer = playerPos - bossPos;
        float distanceToPlayer = toPlayer.magnitude;

        // Contact attacks are available during chase, windup and charge states, but disabled
        // during recovery.
        if (CanAttackPlayer())
        {
            TryKillPlayerIfClose(distanceToPlayer);
        }

        switch (state)
        {
            case BossState.Chasing:
                UpdateChasing(toPlayer, distanceToPlayer);
                break;

            case BossState.Windup:
                UpdateWindup();
                break;

            case BossState.Charging:
                UpdateCharging();
                break;

            case BossState.Recovering:
                UpdateRecovering();
                break;
        }
    }

    void UpdateChasing(Vector2 toPlayer, float distanceToPlayer)
    {
        if (distanceToPlayer > aggroRadius)
        {
            StopMoving();
            return;
        }

        if (toPlayer.sqrMagnitude <= 0.0001f)
        {
            StopMoving();
            return;
        }

        Vector2 directionToPlayer = toPlayer.normalized;

        nextChargeTimer -= Time.fixedDeltaTime;

        // Require an unobstructed charge path to prevent repeated charges into walls.
        bool hasClearChargePath = HasClearChargePath(
            directionToPlayer,
            distanceToPlayer
        );

        // Charge initiation requires sufficient proximity, an elapsed charge timer and a
        // clear path.
        if (distanceToPlayer <= chargeStartRange &&
            nextChargeTimer <= 0f &&
            hasClearChargePath)
        {
            BeginWindup(directionToPlayer);
            return;
        }

        // Apply obstacle avoidance during walking only; charges follow a fixed direction.
        MoveWithObstacleAvoidance(directionToPlayer);
    }

    void BeginWindup(Vector2 directionToPlayer)
    {
        state = BossState.Windup;
        stateTimer = chargeWindupTime;

        // Lock the charge direction during windup, allowing the player to evade it.
        chargeDirection = directionToPlayer.sqrMagnitude > 0.0001f
            ? directionToPlayer.normalized
            : transform.up;

        StopMoving();
        RotateToward(chargeDirection);
    }

    void UpdateWindup()
    {
        StopMoving();
        RotateToward(chargeDirection);

        stateTimer -= Time.fixedDeltaTime;

        if (stateTimer <= 0f)
        {
            BeginCharge();
        }
    }

    void BeginCharge()
    {
        state = BossState.Charging;
        stateTimer = maxChargeTime;

        // Trigger the punch animation at charge initiation.
        PlayPunchVisual();

        rb.linearVelocity = chargeDirection * chargeSpeed;
        RotateToward(chargeDirection);
    }

    void UpdateCharging()
    {
        rb.linearVelocity = chargeDirection * chargeSpeed;

        stateTimer -= Time.fixedDeltaTime;

        if (stateTimer <= 0f)
        {
            BeginRecovery();
        }
    }

    void BeginRecovery()
    {
        state = BossState.Recovering;
        stateTimer = recoveryTime;

        StopMoving();
        ResetChargeTimer();
    }

    void UpdateRecovering()
    {
        // Recovery introduces a short delay between charges without applying a stun.
        StopMoving();

        stateTimer -= Time.fixedDeltaTime;

        if (stateTimer <= 0f)
        {
            state = BossState.Chasing;
        }
    }

    void ResetChargeTimer()
    {
        nextChargeTimer = Random.Range(minChargeDelay, maxChargeDelay);
    }

    void TryKillPlayerIfClose(float distanceToPlayer)
    {
        if (distanceToPlayer > punchRange)
            return;

        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();

        if (playerHealth == null)
            return;

        TryStartPunchKill(playerHealth);
    }

    bool CanAttackPlayer()
    {
        // The boss cannot attack while dead.
        if (isDead)
            return false;

        // Disable contact attacks during recovery, allowing close-range counterattacks.
        if (state == BossState.Recovering)
            return false;

        return true;
    }

    public void TakeDamage(int amount)
    {
        if (isDead)
            return;

        // Both ranged and melee damage are accepted without a stun requirement.
        currentHealth -= amount;

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        isDead = true;

        // Award boss score if the final damage came from the player.
        ScoreManager.I?.RegisterKill(gameObject, true);

        state = BossState.Dead;

        GameManager.I?.UnregisterEnemy();

        if (bloodDecalPrefab != null)
        {
            float bloodSpawnRadius = 0.45f;

            Vector3 bloodOffset = (Vector3)(Random.insideUnitCircle * bloodSpawnRadius);
            Vector3 bloodPos = transform.position + bloodOffset;
            bloodPos.z = 0f;

            Transform bloodParent = FloorManager.I != null
                ? FloorManager.I.CurrentFloorAftermathRoot
                : null;

            Instantiate(bloodDecalPrefab, bloodPos, Quaternion.identity, bloodParent);
        }

        StopMoving();

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.simulated = false;
        }

        if (col != null)
            col.enabled = false;

        characterVisuals?.ShowDeathSprite();

        MoveCorpseToCurrentFloorAftermathRoot();

        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    void RotateToward(Vector2 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
            return;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        rb.MoveRotation(angle);
    }

    void StopMoving()
    {
        if (rb != null)
            rb.linearVelocity = Vector2.zero;

        // Clear walking-only steering state. This prevents a side-step chosen before
        // a charge or recovery from being reused after the boss starts chasing again.
        lastDesiredMoveDirection = Vector2.zero;
        avoidanceTimer = 0f;
    }

    /// <summary>
    /// Moves toward the player using local obstacle avoidance. Windup, charge and recovery
    /// states do not use walking steering.
    /// </summary>
    void MoveWithObstacleAvoidance(Vector2 desiredDirection)
    {
        if (rb == null)
            return;

        if (desiredDirection.sqrMagnitude <= 0.0001f)
        {
            StopMoving();
            return;
        }

        lastDesiredMoveDirection = desiredDirection.normalized;

        Vector2 finalMoveDirection = GetObstacleAwareDirection(lastDesiredMoveDirection);

        rb.linearVelocity = finalMoveDirection * walkSpeed;

        // Align the character with the actual movement direction while avoiding obstacles.
        RotateToward(finalMoveDirection);
    }

    /// <summary>
    /// Chooses a clear walking direction close to the desired direction.
    /// Small turns are preferred first, followed by stronger side-steps when needed.
    /// </summary>
    Vector2 GetObstacleAwareDirection(Vector2 desiredDirection)
    {
        int obstacleMask = GetEffectiveMovementObstacleMask();

        // Use direct movement when no obstacle mask is configured.
        if (obstacleMask == 0)
            return desiredDirection;

        Vector2 origin = rb.position;

        UpdateStuckTimer(origin);

        bool blockedAhead = IsMovementBlocked(
            origin,
            desiredDirection,
            obstacleProbeDistance,
            obstacleMask
        );

        // Use the direct route whenever it is open and the boss is genuinely moving.
        if (!blockedAhead && stuckTimer <= 0f)
        {
            avoidanceDirection = desiredDirection;
            avoidanceTimer = 0f;

            DrawAvoidanceRay(origin, desiredDirection, obstacleProbeDistance, Color.green);
            return desiredDirection;
        }

        // Retain a recently selected clear direction to avoid oscillation between
        // alternatives.
        if (avoidanceTimer > 0f && avoidanceDirection.sqrMagnitude > 0.0001f)
        {
            avoidanceTimer -= Time.fixedDeltaTime;

            bool avoidanceStillClear = !IsMovementBlocked(
                origin,
                avoidanceDirection.normalized,
                obstacleProbeDistance,
                obstacleMask
            );

            if (avoidanceStillClear)
            {
                DrawAvoidanceRay(
                    origin,
                    avoidanceDirection.normalized,
                    obstacleProbeDistance,
                    Color.yellow
                );

                return avoidanceDirection.normalized;
            }
        }

        Vector2 bestDirection = desiredDirection;
        float bestScore = float.NegativeInfinity;

        // Test small turns first, then wider angles to navigate obstacles and corners.
        float[] candidateAngles =
        {
            25f, -25f,
            45f, -45f,
            70f, -70f,
            90f, -90f,
            120f, -120f,
            150f, -150f
        };

        foreach (float angle in candidateAngles)
        {
            Vector2 candidateDirection = RotateVector(desiredDirection, angle).normalized;

            bool candidateBlocked = IsMovementBlocked(
                origin,
                candidateDirection,
                obstacleProbeDistance,
                obstacleMask
            );

            DrawAvoidanceRay(
                origin,
                candidateDirection,
                obstacleProbeDistance,
                candidateBlocked ? Color.red : Color.cyan
            );

            if (candidateBlocked)
                continue;

            float clearance = GetMovementClearance(
                origin,
                candidateDirection,
                obstacleProbeDistance,
                obstacleMask
            );

            // Prefer routes that still point generally toward the player.
            float targetAlignment = Vector2.Dot(candidateDirection, desiredDirection);
            float score = targetAlignment * 2f + clearance;

            // Increase the preference for wider turns when movement is obstructed.
            if (stuckTimer > 0f && Mathf.Abs(angle) >= 70f)
                score += 0.75f;

            if (score > bestScore)
            {
                bestScore = score;
                bestDirection = candidateDirection;
            }
        }

        // Retreat briefly if all candidate directions are blocked.
        if (bestScore == float.NegativeInfinity)
            bestDirection = -desiredDirection;

        avoidanceDirection = bestDirection.normalized;
        avoidanceTimer = avoidanceRecheckTime;

        return avoidanceDirection;
    }

    /// <summary>
    /// Returns the walking obstacle mask, falling back to the charge mask when unassigned.
    /// </summary>
    int GetEffectiveMovementObstacleMask()
    {
        if (movementObstacleMask.value != 0)
            return movementObstacleMask.value;

        return chargeObstacleMask.value;
    }

    /// <summary>
    /// Tests movement clearance using a CircleCast that accounts for the collider width.
    /// </summary>
    bool IsMovementBlocked(Vector2 origin, Vector2 direction, float distance, int obstacleMask)
    {
        if (direction.sqrMagnitude <= 0.0001f)
            return false;

        float radius = GetMovementProbeRadius();

        RaycastHit2D[] hits = Physics2D.CircleCastAll(
            origin,
            radius,
            direction.normalized,
            distance,
            obstacleMask
        );

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null)
                continue;

            // Exclude the boss's own colliders from obstacle checks.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            // Ignore trigger volumes such as floor transitions and cutscene zones.
            if (hit.collider.isTrigger)
                continue;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Measures the open distance in a candidate direction. More clearance produces
    /// a higher steering score and reduces the chance of choosing a cramped route.
    /// </summary>
    float GetMovementClearance(Vector2 origin, Vector2 direction, float distance, int obstacleMask)
    {
        if (direction.sqrMagnitude <= 0.0001f)
            return 0f;

        float radius = GetMovementProbeRadius();

        RaycastHit2D[] hits = Physics2D.CircleCastAll(
            origin,
            radius,
            direction.normalized,
            distance,
            obstacleMask
        );

        float closestDistance = distance;

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null)
                continue;

            if (hit.collider.transform.IsChildOf(transform))
                continue;

            if (hit.collider.isTrigger)
                continue;

            closestDistance = Mathf.Min(closestDistance, hit.distance);
        }

        return closestDistance;
    }

    /// <summary>
    /// Returns a CircleCast radius slightly smaller than the collider to reduce false
    /// obstruction near walls.
    /// </summary>
    float GetMovementProbeRadius()
    {
        if (col == null)
            return 0.3f;

        float smallestExtent = Mathf.Min(col.bounds.extents.x, col.bounds.extents.y);
        return Mathf.Max(0.15f, smallestExtent * 0.75f);
    }

    /// <summary>
    /// Detects when the boss intended to walk but barely changed position. The next
    /// steering choice then favors a stronger sideways escape for a short period.
    /// </summary>
    void UpdateStuckTimer(Vector2 currentPosition)
    {
        stuckCheckTimer -= Time.fixedDeltaTime;

        if (stuckCheckTimer > 0f)
            return;

        float movedDistance = Vector2.Distance(currentPosition, lastStuckCheckPosition);
        bool wantedToMove = lastDesiredMoveDirection.sqrMagnitude > 0.0001f;

        if (wantedToMove && movedDistance < stuckMoveThreshold)
            stuckTimer = stuckNudgeTime;
        else
            stuckTimer = Mathf.Max(0f, stuckTimer - stuckCheckInterval);

        lastStuckCheckPosition = currentPosition;
        stuckCheckTimer = stuckCheckInterval;
    }

    /// <summary>
    /// Checks for an unobstructed charge path before the charge begins.
    /// </summary>
    bool HasClearChargePath(Vector2 directionToPlayer, float distanceToPlayer)
    {
        if (chargeObstacleMask.value == 0)
            return true;

        if (directionToPlayer.sqrMagnitude <= 0.0001f)
            return false;

        float radius = GetMovementProbeRadius();

        RaycastHit2D[] hits = Physics2D.CircleCastAll(
            rb.position,
            radius,
            directionToPlayer.normalized,
            distanceToPlayer,
            chargeObstacleMask
        );

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null)
                continue;

            if (hit.collider.transform.IsChildOf(transform))
                continue;

            if (hit.collider.isTrigger)
                continue;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Rotates a 2D direction by the supplied number of degrees.
    /// </summary>
    Vector2 RotateVector(Vector2 vector, float angleDegrees)
    {
        float radians = angleDegrees * Mathf.Deg2Rad;
        float sin = Mathf.Sin(radians);
        float cos = Mathf.Cos(radians);

        return new Vector2(
            vector.x * cos - vector.y * sin,
            vector.x * sin + vector.y * cos
        );
    }

    /// <summary>
    /// Displays steering checks in the Scene view while Play Mode is running.
    /// Green is direct movement, cyan is clear alternatives, and red is blocked.
    /// </summary>
    void DrawAvoidanceRay(Vector2 origin, Vector2 direction, float distance, Color color)
    {
        if (!drawAvoidanceDebug)
            return;

        Debug.DrawRay(origin, direction.normalized * distance, color);
    }

    void MoveCorpseToCurrentFloorAftermathRoot()
    {
        Transform aftermathRoot = FloorManager.I != null
            ? FloorManager.I.CurrentFloorAftermathRoot
            : null;

        if (aftermathRoot != null)
        {
            transform.SetParent(aftermathRoot, true);
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        HandleContact(collision.collider);
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        HandleContact(collision.collider);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        HandleContact(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        HandleContact(other);
    }

    void HandleContact(Collider2D other)
    {
        if (isDead || other == null)
            return;

        // Contact with player kills unless the player is currently dodging.
        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();

        if (playerHealth != null)
        {
            // Contact damage is disabled during recovery.
            if (!CanAttackPlayer())
                return;

            PlayerController playerController = playerHealth.GetComponent<PlayerController>();

            // Dodging also protects the player from contact death.
            if (playerController == null || !playerController.IsDodging)
            {
                TryStartPunchKill(playerHealth);
            }

            return;
        }

        // End the charge when it collides with an obstacle, without applying a stun.
        if (state == BossState.Charging && IsLayerInMask(other.gameObject.layer, chargeObstacleMask))
        {
            BeginRecovery();
        }
    }

    bool IsLayerInMask(int layer, LayerMask mask)
    {
        return (mask.value & (1 << layer)) != 0;
    }

    void Reset()
    {
        gameObject.layer = LayerMask.NameToLayer("Enemy");

        Collider2D c = GetComponent<Collider2D>();

        if (c != null)
            c.isTrigger = false;
    }

    /// <summary>
    /// Triggers punch animation and swing audio for charge and close-range attacks. A
    /// cooldown prevents repeated triggering during continuous contact.
    /// </summary>
    void PlayPunchVisual()
    {
        if (Time.time < nextPunchVisualTime)
            return;

        nextPunchVisualTime = Time.time + punchVisualCooldown;

        // Play the punch swing/whoosh sound as soon as the attack begins.
        if (punchSwingSound != null)
        {
            AudioManager.I?.PlaySfxAtPosition(
                punchSwingSound,
                transform.position
            );
        }

        // Trigger the visible punch animation.
        if (characterVisuals != null)
        {
            characterVisuals.PlayAttackAnimation(
                punchAnimationDuration
            );
        }
    }

    /// <summary>
    /// Starts a delayed punch damage sequence so the animation is visible before a lethal hit
    /// pauses gameplay.
    /// </summary>
    void TryStartPunchKill(PlayerHealth playerHealth)
    {
        if (punchKillInProgress)
            return;

        if (playerHealth == null)
            return;

        if (!CanAttackPlayer())
            return;

        PlayerController playerController = playerHealth.GetComponent<PlayerController>();

        // Dodging protects the player from this boss attack.
        if (playerController != null && playerController.IsDodging)
            return;

        StartCoroutine(PunchThenKillRoutine(playerHealth));
    }

    /// <summary>
    /// Plays the punch animation, waits for the impact delay, and applies damage if the
    /// attack remains valid.
    /// </summary>
    IEnumerator PunchThenKillRoutine(PlayerHealth playerHealth)
    {
        punchKillInProgress = true;

        // Stop movement during the punch.
        StopMoving();

        // Trigger the torso Animator attack animation.
        PlayPunchVisual();

        // Wait for the configured impact delay.
        yield return new WaitForSeconds(punchDamageDelay);

        punchKillInProgress = false;

        if (isDead)
            yield break;

        if (playerHealth == null)
            yield break;

        if (!CanAttackPlayer())
            yield break;

        PlayerController playerController = playerHealth.GetComponent<PlayerController>();

        // Recheck dodge state immediately before impact.
        if (playerController != null && playerController.IsDodging)
            yield break;

        // Play impact audio only after verifying that the attack and target remain valid.
        if (punchHitSound != null)
        {
            AudioManager.I?.PlaySfxAtPosition(
                punchHitSound,
                playerHealth.transform.position
            );
        }

        // Apply the actual punch damage after playing the impact sound.
        playerHealth.TakeDamage(punchDamage);
    }
}