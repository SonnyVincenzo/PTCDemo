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

    // Keeps the boss committed to one side-step briefly so he does not jitter left and right.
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

        // The boss can kill the player while chasing, winding up, or charging.
        // But after a charge, he enters Recovering, where he is temporarily unable to attack.
        // This creates the melee punish window.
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

        // Only start a charge when the direct route to the player is clear.
        // Without this check, the boss can repeatedly charge straight into a wall
        // while the player is standing nearby on the other side of it.
        bool hasClearChargePath = HasClearChargePath(
            directionToPlayer,
            distanceToPlayer
        );

        // The boss charges occasionally instead of constantly charging.
        // He must be close enough, his random timer must be ready, and the direct
        // charge lane must be clear of walls and solid furniture.
        if (distanceToPlayer <= chargeStartRange &&
            nextChargeTimer <= 0f &&
            hasClearChargePath)
        {
            BeginWindup(directionToPlayer);
            return;
        }

        // Walk toward the player while steering around nearby obstacles.
        // The charge itself remains completely straight and predictable.
        MoveWithObstacleAvoidance(directionToPlayer);
    }

    void BeginWindup(Vector2 directionToPlayer)
    {
        state = BossState.Windup;
        stateTimer = chargeWindupTime;

        // Lock in the charge direction at the start of windup.
        // This makes the charge fair because the player can dodge sideways.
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

        // Play the boss punch/arm-out sprite right as the charge starts.
        // This makes the charge look like the boss is lunging forward with a punch.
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
        // This is not a stun. It is just a short pause so the boss does not instantly
        // chain charges or jitter against walls.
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

        // This is the important balance change.
        // During recovery, the boss is exhausted after missing a charge.
        // The player is allowed to run in and hit him with melee during this window.
        if (state == BossState.Recovering)
            return false;

        return true;
    }

    public void TakeDamage(int amount)
    {
        if (isDead)
            return;

        // No stun requirement.
        // Bullets and melee can hurt the boss at any time.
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
    /// Moves the boss toward the player while using local obstacle avoidance.
    ///
    /// This is deliberately used only for normal walking. Windup, charging, and
    /// recovery keep their original behavior so the charge remains fair and readable.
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

        // Face the direction the boss is actually walking rather than staring through
        // a wall at the player while moving sideways around it.
        RotateToward(finalMoveDirection);
    }

    /// <summary>
    /// Chooses a clear walking direction close to the desired direction.
    /// Small turns are preferred first, followed by stronger side-steps when needed.
    /// </summary>
    Vector2 GetObstacleAwareDirection(Vector2 desiredDirection)
    {
        int obstacleMask = GetEffectiveMovementObstacleMask();

        // Preserve the old direct movement behavior if no obstacle layers are assigned.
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

        // Briefly retain a previously selected clear side-step. Constantly switching
        // between left and right every physics frame would make the boss vibrate.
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

        // The boss tests both sides. Smaller angles keep him moving toward the player,
        // while the larger angles let him escape walls, furniture, and inside corners.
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

            // When stuck, favor a decisive sideways move instead of lightly scraping
            // along the same obstacle and immediately becoming stuck again.
            if (stuckTimer > 0f && Mathf.Abs(angle) >= 70f)
                score += 0.75f;

            if (score > bestScore)
            {
                bestScore = score;
                bestDirection = candidateDirection;
            }
        }

        // If every tested direction is blocked, back away briefly. This gives the
        // steering system room to choose a different route on its next check.
        if (bestScore == float.NegativeInfinity)
            bestDirection = -desiredDirection;

        avoidanceDirection = bestDirection.normalized;
        avoidanceTimer = avoidanceRecheckTime;

        return avoidanceDirection;
    }

    /// <summary>
    /// Uses the dedicated walking mask when assigned. Otherwise it falls back to the
    /// existing charge mask, which makes upgrading old boss prefabs less error-prone.
    /// </summary>
    int GetEffectiveMovementObstacleMask()
    {
        if (movementObstacleMask.value != 0)
            return movementObstacleMask.value;

        return chargeObstacleMask.value;
    }

    /// <summary>
    /// Checks whether the boss's body can move in a direction without touching a wall.
    /// CircleCast is used instead of Raycast so the test accounts for his body width.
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

            // Ignore the boss's own colliders if Enemy was accidentally included.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            // Normal solid walls should not be triggers. Ignoring triggers prevents
            // floor transitions and cutscene zones from affecting movement steering.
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
    /// Returns a CircleCast radius based on the boss collider. Using slightly less
    /// than the full collider width lets him move close to walls without false blocks.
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
    /// Prevents the boss from starting a charge through a wall. Walking navigation
    /// can then carry him around the obstacle until a real charge lane opens.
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
            // If the boss is recovering after a charge, touching him should NOT kill the player.
            // This lets the player safely run in and melee him.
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

        // If the boss hits a wall during the charge, stop the charge.
        // This does NOT make him stunned or specially vulnerable.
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
    /// Plays the boss's punch animation and swing sound.
    ///
    /// This is called when:
    /// - The boss begins a charging punch.
    /// - The boss begins a close-range punch.
    ///
    /// The cooldown prevents the animation and swing sound from restarting
    /// every physics frame while the boss remains close to the player.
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
    /// Starts the boss punch kill sequence.
    /// 
    /// This prevents the boss from instantly killing the player on the same frame
    /// as the punch animation trigger. Without a tiny delay, the death screen/pause
    /// can appear before the punch sprite has time to show.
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
    /// Plays the punch visual first, waits a very short moment,
    /// then damages the player if the attack is still valid.
    /// </summary>
    IEnumerator PunchThenKillRoutine(PlayerHealth playerHealth)
    {
        punchKillInProgress = true;

        // Stop the boss briefly so the punch reads clearly.
        StopMoving();

        // Trigger the torso Animator attack animation.
        PlayPunchVisual();

        // Wait just long enough for the punch sprite to appear.
        yield return new WaitForSeconds(punchDamageDelay);

        punchKillInProgress = false;

        if (isDead)
            yield break;

        if (playerHealth == null)
            yield break;

        if (!CanAttackPlayer())
            yield break;

        PlayerController playerController = playerHealth.GetComponent<PlayerController>();

        // Re-check dodge after the delay.
        // This lets a last-second dodge save the player.
        if (playerController != null && playerController.IsDodging)
            yield break;

        // Play the impact sound only after every validity check has passed.
        //
        // This means the hit sound will NOT play when:
        // - The player dodges the punch.
        // - The boss dies before the punch connects.
        // - The player moves out of a valid attack state.
        // - The boss enters recovery before dealing damage.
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