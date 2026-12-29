using UnityEngine;

public class Enemy : MonoBehaviour, IDamageable
{
    [Header("Movement")]
    public float moveSpeed = 8f;
    public float aggroRadius = 14f;
    public float stopDistance = 1.5f;

    [Header("Obstacle Avoidance")]
    [Tooltip(
    "Layers that physically block enemy movement. " +
    "Usually this should include SolidWall, InvisibleWall, Window, and any furniture/wall tilemap layers. " +
    "If this is left empty, the enemy will use losMask as a fallback."
)]
    [SerializeField] LayerMask movementObstacleMask;

    [Tooltip("How far ahead the enemy checks for walls before choosing another direction.")]
    [SerializeField] float obstacleProbeDistance = 0.85f;

    [Tooltip("How long the enemy keeps an avoidance direction before checking again.")]
    [SerializeField] float avoidanceRecheckTime = 0.15f;

    [Tooltip("How often the enemy checks if it is stuck.")]
    [SerializeField] float stuckCheckInterval = 0.25f;

    [Tooltip("If the enemy moved less than this during the stuck check, it counts as stuck.")]
    [SerializeField] float stuckMoveThreshold = 0.05f;

    [Tooltip("How long the enemy forces a stronger side-step when stuck.")]
    [SerializeField] float stuckNudgeTime = 0.35f;

    [Tooltip("Enable this temporarily if you want to see avoidance rays in the Scene view.")]
    [SerializeField] bool drawAvoidanceDebug = false;

    [Header("Combat")]
    public float fallbackRangedRange = 9f;

    [Tooltip(
        "Layers that BLOCK enemy sight. Usually SolidWall, InvisibleWall, and Window. " +
        "Do NOT include Player, Enemy, Bullet, or WeaponPickup here."
    )]
    public LayerMask losMask;

    [Header("Health")]
    public int health = 1;
    public bool destroyOnDeath = false;
    public float destroyDelay = 3f;


    [Header("Unarmed Behaviour")]
    public float weaponSearchRadius = 14f;
    public float unarmedRetreatDistance = 12f;

    [SerializeField] float loseSightMemory = 3f;
    [SerializeField] float reAggroRadius = 7f;
    [SerializeField] float lastSeenReachedDistance = 0.5f;
    [SerializeField] float reactionDelay = 0.5f;

    [SerializeField] GameObject bloodDecalPrefab;

    // Other systems can use this to check if this enemy should still count as alive.
    public bool IsDead => isDead;

    Rigidbody2D rb;
    Transform player;
    WeaponHolder weaponHolder;
    CharacterVisuals characterVisuals;
    Collider2D col;

    bool isDead;

    // Direction the enemy is currently using to avoid an obstacle.
    Vector2 avoidanceDirection;

    // Timer that prevents the enemy from changing avoidance direction every physics frame.
    float avoidanceTimer;

    // Used to detect if the enemy is pushing against a wall without moving.
    Vector2 lastStuckCheckPosition;
    float stuckCheckTimer;
    float stuckTimer;

    // The last movement direction the AI wanted before avoidance changed it.
    Vector2 lastDesiredMoveDirection;

    // Initialize awareness memory to zero so enemies start without a remembered target.
    float loseSightTimer = 0f;

    // Prevents enemies from chasing world origin before they have actually seen the player.
    bool hasSeenPlayer = false;

    // Last position where this enemy actually saw the player.
    Vector2 lastSeenPos;

    // Used for reaction delay.
    float reactionTimer = 0f;
    bool hadSightLastFrame = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        weaponHolder = GetComponent<WeaponHolder>();
        col = GetComponent<Collider2D>();
        characterVisuals = GetComponentInChildren<CharacterVisuals>();

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        if (pc != null)
            player = pc.transform;

        if (rb != null)
        {
            lastStuckCheckPosition = rb.position;
        }
    }

    void OnDisable()
    {
        // Release held weapon triggers when the enemy or its floor is disabled.
        weaponHolder?.StopAttack();

        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }

    void Update()
    {
        if (isDead) return;

        // Drive locomotion animation using Rigidbody2D velocity.
        if (rb != null)
            characterVisuals?.SetMoveVector(rb.linearVelocity);
    }


    void FixedUpdate()
    {
        if (isDead) return;
        if (player == null) return;

        if (GameManager.I != null && GameManager.I.PlayerDead)
        {
            rb.linearVelocity = Vector2.zero;
            weaponHolder?.StopAttack();

            characterVisuals?.SetMoveVector(Vector2.zero);

            return;
        }

        Vector2 enemyPos = rb.position;
        Vector2 playerPos = player.position;

        Vector2 toPlayer = playerPos - enemyPos;
        float distToPlayer = toPlayer.magnitude;

        // Check line of sight independently of the detection radius.
        bool clearSightToPlayer = distToPlayer > 0.0001f && HasLineOfSight(toPlayer, distToPlayer);

        bool hasWeapon =
            weaponHolder != null &&
            weaponHolder.HasWeapon &&
            !weaponHolder.CurrentWeaponEmpty;

        WeaponPickup bestPickup = weaponHolder != null
            ? weaponHolder.GetBestPickupInRange(weaponSearchRadius)
            : null;

        int currentPriority = weaponHolder != null
            ? weaponHolder.GetCurrentWeaponPriority()
            : -1;

        int nearbyPriority = bestPickup != null && bestPickup.WeaponData != null
            ? bestPickup.WeaponData.aiPriority
            : -1;

        bool shouldGoForBetterWeapon = bestPickup != null && nearbyPriority > currentPriority;

        // Weapon search behaviour.
        // Enemies with no weapon, or enemies near a better weapon, will try to pick it up.
        if (!hasWeapon || shouldGoForBetterWeapon)
        {
            if (bestPickup != null)
            {
                Vector2 toPickup = (Vector2)bestPickup.transform.position - enemyPos;
                float pickupDist = toPickup.magnitude;

                RotateToward(toPickup);

                if (pickupDist <= 1.2f)
                {
                    weaponHolder.TryPickupSpecificWeapon(bestPickup);
                    rb.linearVelocity = Vector2.zero;
                }
                else
                {
                    MoveWithObstacleAvoidance(toPickup);
                }

                weaponHolder?.StopAttack();
                return;
            }

            // Unarmed enemies retreat only while the player is visible.
            if (!hasWeapon && clearSightToPlayer && distToPlayer < unarmedRetreatDistance)
            {
                Vector2 retreatDir = (enemyPos - playerPos).normalized;

                RotateToward(retreatDir);
                MoveWithObstacleAvoidance(retreatDir);
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }

            weaponHolder?.StopAttack();
            return;
        }

        // Detect the player only when line of sight is clear and the target is within the
        // aggro radius.
        bool seesPlayerNow = clearSightToPlayer && distToPlayer <= aggroRadius;

        // Optional close-range re-engagement check.
        if (!seesPlayerNow && hasSeenPlayer && clearSightToPlayer && distToPlayer <= reAggroRadius)
        {
            seesPlayerNow = true;
        }

        if (seesPlayerNow)
        {
            hasSeenPlayer = true;
            lastSeenPos = playerPos;
            loseSightTimer = loseSightMemory;
        }
        else if (hasSeenPlayer)
        {
            loseSightTimer -= Time.fixedDeltaTime;

            if (loseSightTimer <= 0f)
            {
                loseSightTimer = 0f;
            }
        }

        if (seesPlayerNow && !hadSightLastFrame)
        {
            reactionTimer = reactionDelay;
        }

        hadSightLastFrame = seesPlayerNow;

        if (reactionTimer > 0f)
        {
            reactionTimer -= Time.fixedDeltaTime;
        }

        bool remembersPlayer = hasSeenPlayer && loseSightTimer > 0f;

        // Pursuit requires current visibility or an active last-known target position.
        bool shouldPursue = seesPlayerNow || remembersPlayer;

        Vector2 targetPos = seesPlayerNow ? playerPos : lastSeenPos;

        Vector2 toTarget = shouldPursue
            ? targetPos - enemyPos
            : Vector2.zero;

        bool reachedLastSeenPos =
            !seesPlayerNow &&
            remembersPlayer &&
            toTarget.magnitude <= lastSeenReachedDistance;

        if (reachedLastSeenPos)
        {
            // End pursuit when the last-known target position is reached.
            hasSeenPlayer = false;
            loseSightTimer = 0f;
            shouldPursue = false;
            toTarget = Vector2.zero;
        }

        if (shouldPursue)
        {
            RotateToward(toTarget);
        }

        float attackRange = GetAttackRange();
        bool meleeEquipped = weaponHolder != null && weaponHolder.IsCurrentWeaponMelee();

        bool shouldMove;

        if (!shouldPursue)
        {
            shouldMove = false;
        }
        else if (!seesPlayerNow)
        {
            // Move to the last seen position while memory is active.
            shouldMove = !reachedLastSeenPos;
        }
        else
        {
            // Normal combat movement while the player is visible.
            shouldMove = distToPlayer > attackRange || (meleeEquipped && distToPlayer > stopDistance);
        }

        if (shouldMove)
        {
            MoveWithObstacleAvoidance(toTarget);
        }
        else
        {
            StopMoving();
        }

        if (weaponHolder == null || !weaponHolder.HasWeapon)
            return;

        bool canReactAndAttack = reactionTimer <= 0f;

        // Allow attacks only while actively engaged with a target.
        bool shouldAttack =
            shouldPursue &&
            seesPlayerNow &&
            distToPlayer <= attackRange &&
            canReactAndAttack;

        if (shouldAttack)
            weaponHolder.StartAttack();
        else
            weaponHolder.StopAttack();
    }

    void RotateToward(Vector2 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
            return;

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        rb.MoveRotation(angle);
    }

    float GetAttackRange()
    {
        if (weaponHolder == null || !weaponHolder.HasWeapon)
            return fallbackRangedRange;

        float holderRange = weaponHolder.GetCurrentAttackRange();
        return holderRange > 0f ? holderRange : fallbackRangedRange;
    }

    bool HasLineOfSight(Vector2 toPlayer, float dist)
    {
        if (losMask.value == 0)
            return true;

        RaycastHit2D[] hits = Physics2D.RaycastAll(
            transform.position,
            toPlayer.normalized,
            dist,
            losMask
        );

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null)
                continue;

            // Exclude the enemy's own colliders from line-of-sight checks.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            // Exclude the player collider; losMask is intended to contain sight-blocking
            // geometry.
            if (player != null && hit.collider.transform.IsChildOf(player))
                continue;

            // Anything else in the LOS mask blocks vision.
            return false;
        }

        return true;
    }

    public void TakeDamage(int amount)
    {
        if (health <= 0 || isDead) return;

        health -= amount;

        if (health <= 0)
            Die();
    }

    void Die()
    {
        isDead = true;

        // Award score if the final damage came from the player.
        ScoreManager.I?.RegisterKill(gameObject, false);

        GameManager.I?.UnregisterEnemy();

        weaponHolder?.StopAttack();
        weaponHolder?.DropCurrentWeapon();

        if (bloodDecalPrefab != null)
        {
            float bloodSpawnRadius = 0.25f;
            Vector3 bloodOffset = (Vector3)(Random.insideUnitCircle * bloodSpawnRadius);
            Vector3 bloodPos = transform.position + bloodOffset;
            bloodPos.z = 0f;

            Transform bloodParent = FloorManager.I != null
                ? FloorManager.I.CurrentFloorAftermathRoot
                : null;

            Instantiate(
                bloodDecalPrefab,
                bloodPos,
                Quaternion.identity,
                bloodParent
            );
        }

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.simulated = false;

        if (col != null)
            col.enabled = false;

        characterVisuals?.ShowDeathSprite();

        MoveCorpseToCurrentFloorAftermathRoot();

        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");

        if (destroyOnDeath)
            Destroy(gameObject, destroyDelay);
    }

    void Reset()
    {
        Collider2D c = GetComponent<Collider2D>();

        if (c != null)
            c.isTrigger = false;

        gameObject.layer = LayerMask.NameToLayer("Enemy");
    }

    /// <summary>
    /// Parent the corpse to its original floor so it persists when the floor is deactivated
    /// and revisited.
    /// </summary>
    void MoveCorpseToCurrentFloorAftermathRoot()
    {
        Transform aftermathRoot = FloorManager.I != null
            ? FloorManager.I.CurrentFloorAftermathRoot
            : null;

        if (aftermathRoot != null)
        {
            // true keeps the corpse in the exact same world position.
            transform.SetParent(aftermathRoot, true);
        }
    }

    /// <summary>
    /// Moves toward the desired direction using local obstacle avoidance. This handles nearby
    /// obstructions but does not perform global pathfinding.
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

        rb.linearVelocity = finalMoveDirection * moveSpeed;
    }

    /// <summary>
    /// Stops movement and clears stale obstacle-avoidance state.
    /// </summary>
    void StopMoving()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }

        lastDesiredMoveDirection = Vector2.zero;
        avoidanceTimer = 0f;
    }

    /// <summary>
    /// Returns the direction the enemy should actually move.
    /// If the direct path is blocked, this chooses a nearby angled direction.
    /// </summary>
    Vector2 GetObstacleAwareDirection(Vector2 desiredDirection)
    {
        int obstacleMask = GetEffectiveMovementObstacleMask();

        // Fall back to direct movement when the obstacle mask is empty.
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

        // If nothing is blocking the enemy and it is not stuck, move normally.
        if (!blockedAhead && stuckTimer <= 0f)
        {
            avoidanceDirection = desiredDirection;
            avoidanceTimer = 0f;

            DrawAvoidanceRay(origin, desiredDirection, obstacleProbeDistance, Color.green);

            return desiredDirection;
        }

        // Retain the selected avoidance direction briefly to reduce steering oscillation.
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
                DrawAvoidanceRay(origin, avoidanceDirection.normalized, obstacleProbeDistance, Color.yellow);
                return avoidanceDirection.normalized;
            }
        }

        Vector2 bestDirection = desiredDirection;
        float bestScore = float.NegativeInfinity;

        // Test alternating left and right turn angles, from small adjustments to wider turns.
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

            // Prefer directions that still roughly point toward the target.
            float targetAlignment = Vector2.Dot(candidateDirection, desiredDirection);

            float score = targetAlignment * 2f + clearance;

            // Favor wider avoidance angles when stuck to escape corners.
            if (stuckTimer > 0f && Mathf.Abs(angle) >= 70f)
            {
                score += 0.75f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestDirection = candidateDirection;
            }
        }

        // Retreat briefly when all sideways directions are blocked.
        if (bestScore == float.NegativeInfinity)
        {
            bestDirection = -desiredDirection;
        }

        avoidanceDirection = bestDirection.normalized;
        avoidanceTimer = avoidanceRecheckTime;

        return avoidanceDirection;
    }

    /// <summary>
    /// Returns movementObstacleMask when configured, otherwise losMask.
    /// </summary>
    int GetEffectiveMovementObstacleMask()
    {
        if (movementObstacleMask.value != 0)
            return movementObstacleMask.value;

        return losMask.value;
    }

    /// <summary>
    /// Checks directional clearance with a CircleCast to account for the enemy's collider
    /// width.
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

            // Ignore the enemy's own colliders.
            if (hit.collider.transform.IsChildOf(transform))
                continue;

            // Ignore trigger colliders during movement checks.
            if (hit.collider.isTrigger)
                continue;

            return true;
        }

        return false;
    }

    /// <summary>
    /// Measures how much open space exists in a direction.
    /// Bigger return value means the direction is safer.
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
    /// Calculates the CircleCast radius from the enemy's collider.
    /// </summary>
    float GetMovementProbeRadius()
    {
        if (col == null)
            return 0.2f;

        float smallestExtent = Mathf.Min(col.bounds.extents.x, col.bounds.extents.y);

        // Use a slightly reduced radius to avoid false obstruction near walls.
        return Mathf.Max(0.1f, smallestExtent * 0.75f);
    }

    /// <summary>
    /// Detects when the enemy is trying to move but has barely changed position.
    /// This usually means it is pushing into a wall/corner.
    /// </summary>
    void UpdateStuckTimer(Vector2 currentPosition)
    {
        stuckCheckTimer -= Time.fixedDeltaTime;

        if (stuckCheckTimer > 0f)
            return;

        float movedDistance = Vector2.Distance(currentPosition, lastStuckCheckPosition);

        bool wantedToMove = lastDesiredMoveDirection.sqrMagnitude > 0.0001f;

        if (wantedToMove && movedDistance < stuckMoveThreshold)
        {
            stuckTimer = stuckNudgeTime;
        }
        else
        {
            stuckTimer = Mathf.Max(0f, stuckTimer - stuckCheckInterval);
        }

        lastStuckCheckPosition = currentPosition;
        stuckCheckTimer = stuckCheckInterval;
    }

    /// <summary>
    /// Rotates a 2D direction by angle degrees.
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
    /// Draws debug rays in the Scene view when drawAvoidanceDebug is enabled.
    /// </summary>
    void DrawAvoidanceRay(Vector2 origin, Vector2 direction, float distance, Color color)
    {
        if (!drawAvoidanceDebug)
            return;

        Debug.DrawRay(origin, direction.normalized * distance, color);
    }
}