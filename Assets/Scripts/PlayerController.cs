using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float movespeed = 40f;

    [Header("Sprint")]

    [Tooltip("How much faster the player moves while holding the Sprint button.")]
    [SerializeField] private float sprintMultiplier = 1.45f;

    // True while the player is holding the Sprint input.
    private bool sprintHeld;

    /// <summary>
    /// True only when the player is actively moving and holding Sprint.
    /// Sprint does not affect the dodge movement.
    /// </summary>
    public bool IsSprinting =>
        sprintHeld &&
        !isDodging &&
        moveInput.sqrMagnitude > 0.01f;

    [Header("Dodge")]
    [Tooltip("How far the player dodges in world units. Start around 1.2 to 2.0 and tune from there.")]
    [SerializeField] float dodgeDistance = 1.5f;

    [Tooltip("How long the dodge movement takes. Lower = snappier Hotline-style dodge.")]
    [SerializeField] float dodgeDuration = 0.12f;

    [Tooltip("How long the player must wait before dodging again.")]
    [SerializeField] float dodgeCooldown = 0.45f;

    [Tooltip(
        "Layers that should stop the dodge. " +
        "Usually include SolidWall, InvisibleWall, Window, furniture, etc. " +
        "Do NOT include Player. For the boss fight, I would also NOT include Enemy, otherwise the player may get stuck on the boss while dodging."
    )]
    [SerializeField] LayerMask dodgeObstacleMask;

    [Tooltip(
        "Approximate radius of the player's body for wall checking during dodge. " +
        "Set this close to half of your player's collider width."
    )]
    [SerializeField] float dodgeCollisionRadius = 0.25f;

    [Tooltip("Small gap left between the player and a wall when a dodge hits an obstacle.")]
    [SerializeField] float dodgeWallPadding = 0.05f;

    [Header("Visuals")]
    [SerializeField] CharacterVisuals characterVisuals;

    Rigidbody2D rb;
    Vector2 moveInput;
    Vector2 lookScreenPos;

    WeaponHolder weaponHolder;

    bool isDodging;
    float dodgeTimer;
    float dodgeCooldownTimer;
    Vector2 dodgeStartPosition;
    Vector2 dodgeTargetPosition;
    Vector2 dodgeDirection;

    // Stores the last movement direction for dodges initiated without active movement input.
    Vector2 lastWalkDirection = Vector2.up;

    // Exposes the active dodge state to boss attack logic.
    public bool IsDodging => isDodging;

    /// <summary>
    /// Indicates when gameplay input is blocked. Input System callbacks can still execute at
    /// zero time scale, so controls must be gated explicitly.
    /// </summary>
    bool GameplayInputBlocked()
    {
        if (DialogueCutscene.IsAnyCutscenePlaying)
            return true;

        if (GameManager.I != null && GameManager.I.PlayerDead)
            return true;

        if (GameManager.I != null && GameManager.I.IsPaused)
            return true;

        if (GameManager.I != null && GameManager.I.GameComplete)
            return true;

        return false;
    }

    /// <summary>
    /// Clears anything the player may currently be doing.
    /// Used when a cutscene starts, pause starts, or death happens.
    /// </summary>
    public void ForceStopForCutscene()
    {
        moveInput = Vector2.zero;
        isDodging = false;
        sprintHeld = false;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        characterVisuals?.SetMoveVector(Vector2.zero);
        weaponHolder?.StopAttack();
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        weaponHolder = GetComponent<WeaponHolder>();

        rb.gravityScale = 0f;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // CharacterVisuals should be on the Visuals child object.
        if (characterVisuals == null)
            characterVisuals = GetComponentInChildren<CharacterVisuals>();
    }

    void Update()
    {
        // Keep the character idle while gameplay is blocked, even when Update runs at zero
        // time scale.
        if (GameplayInputBlocked())
        {
            ForceStopForCutscene();
            return;
        }

        if (dodgeCooldownTimer > 0f)
            dodgeCooldownTimer -= Time.deltaTime;

        if (isDodging)
        {
            characterVisuals?.SetMoveVector(dodgeDirection);
        }
        else
        {
            // Increase the animation speed parameter while sprinting.
            float animationSpeedMultiplier = IsSprinting
                ? sprintMultiplier
                : 1f;

            characterVisuals?.SetMoveVector(
                moveInput * animationSpeedMultiplier
            );
        }
    }

    void FixedUpdate()
    {
        if (!rb) return;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        // Do not rotate, move, or dodge while a cutscene/pause/death screen is active.
        if (GameplayInputBlocked())
            return;

        // Keep aiming toward the mouse even while dodging.
        RotateTowardMouse();

        // While dodging, ignore normal WASD movement.
        if (isDodging)
        {
            ContinueDodge();
            return;
        }

        if (moveInput != Vector2.zero)
        {
            // Use the normal movement speed unless Sprint is currently held.
            float currentMoveSpeed = IsSprinting
                ? movespeed * sprintMultiplier
                : movespeed;

            rb.MovePosition(
                rb.position +
                moveInput * currentMoveSpeed * Time.fixedDeltaTime
            );
        }
    }

    void RotateTowardMouse()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float z = cam.WorldToScreenPoint(transform.position).z;
        Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(lookScreenPos.x, lookScreenPos.y, z));
        Vector2 aim = (Vector2)(mouseWorld - transform.position);

        if (aim.sqrMagnitude > 0.0001f)
        {
            // Use transform.up as the attack direction, consistent with the weapon scripts.
            float ang = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90f;
            rb.MoveRotation(ang);
        }
    }

    void TryStartDodge()
    {
        // Do not allow dodging during cutscenes, pause, or death.
        if (GameplayInputBlocked())
            return;

        if (rb == null) return;

        if (isDodging)
            return;

        if (dodgeCooldownTimer > 0f)
            return;

        Vector2 chosenDodgeDirection;

        // If the player is currently holding WASD, dodge in that direction.
        if (moveInput.sqrMagnitude > 0.01f)
        {
            chosenDodgeDirection = moveInput.normalized;
        }
        else
        {
            // If the player is standing still, dodge in the last direction they walked.
            chosenDodgeDirection = lastWalkDirection;
        }

        // Fall back to the character's forward direction if no valid movement direction
        // exists.
        if (chosenDodgeDirection.sqrMagnitude <= 0.0001f)
            chosenDodgeDirection = transform.up;

        chosenDodgeDirection.Normalize();

        dodgeDirection = chosenDodgeDirection;
        dodgeStartPosition = rb.position;
        dodgeTargetPosition = CalculateDodgeTarget(dodgeStartPosition, dodgeDirection);

        // If the player is already pressed against a wall, do not waste the cooldown.
        if ((dodgeTargetPosition - dodgeStartPosition).sqrMagnitude <= 0.0001f)
            return;

        isDodging = true;
        dodgeTimer = 0f;
        dodgeCooldownTimer = dodgeCooldown;

        // Prevent automatic weapons or melee swings from continuing during the dodge.
        weaponHolder?.StopAttack();
    }


    Vector2 CalculateDodgeTarget(Vector2 startPosition, Vector2 direction)
    {
        float allowedDistance = dodgeDistance;

        // This prevents the player from dodging through walls.
        if (dodgeObstacleMask.value != 0)
        {
            RaycastHit2D hit = Physics2D.CircleCast(
                startPosition,
                dodgeCollisionRadius,
                direction,
                dodgeDistance,
                dodgeObstacleMask
            );

            if (hit.collider != null)
            {
                allowedDistance = Mathf.Max(0f, hit.distance - dodgeWallPadding);
            }
        }

        return startPosition + direction * allowedDistance;
    }

    void ContinueDodge()
    {
        dodgeTimer += Time.fixedDeltaTime;

        float t = Mathf.Clamp01(dodgeTimer / Mathf.Max(0.01f, dodgeDuration));

        // Ease-out curve.
        // This makes the dodge start fast and settle quickly.
        float easedT = 1f - Mathf.Pow(1f - t, 2f);

        Vector2 newPosition = Vector2.Lerp(dodgeStartPosition, dodgeTargetPosition, easedT);
        rb.MovePosition(newPosition);

        if (t >= 1f)
        {
            isDodging = false;
        }
    }

    // Called from the Player Input component.
    public void OnMove(InputAction.CallbackContext ctx)
    {
        // Ignore movement input while gameplay controls are blocked.
        if (GameplayInputBlocked())
        {
            moveInput = Vector2.zero;
            characterVisuals?.SetMoveVector(Vector2.zero);
            return;
        }

        if (ctx.canceled)
        {
            moveInput = Vector2.zero;
            return;
        }

        moveInput = ctx.ReadValue<Vector2>();

        if (moveInput.sqrMagnitude < 0.01f)
        {
            moveInput = Vector2.zero;
            return;
        }

        // Normalize diagonal input so dodging diagonally is not stronger/farther.
        moveInput = moveInput.normalized;

        // Store the last valid walking direction.
        lastWalkDirection = moveInput;
    }

    // Called from the Player Input component.
    public void OnFire(InputAction.CallbackContext ctx)
    {
        // Prevent the primary action input from firing a weapon while advancing dialogue.
        if (GameplayInputBlocked())
        {
            weaponHolder?.StopAttack();
            return;
        }

        if (ctx.started)
            weaponHolder?.StartAttack();

        if (ctx.canceled)
            weaponHolder?.StopAttack();
    }

    // Handles the Dodge input action from Player Input.
    public void OnDodge(InputAction.CallbackContext ctx)
    {
        if (GameplayInputBlocked())
            return;

        if (ctx.started)
            TryStartDodge();
    }

    /// <summary>
    /// Handles the Sprint input action; sprinting remains active while the button is held.
    /// </summary>
    public void OnSprint(InputAction.CallbackContext ctx)
    {
        // Never retain sprint input while gameplay controls are blocked.
        if (GameplayInputBlocked())
        {
            sprintHeld = false;
            return;
        }

        // A Button action sends "started" when pressed
        // and "canceled" when released.
        if (ctx.started)
            sprintHeld = true;

        if (ctx.canceled)
            sprintHeld = false;
    }

    // Called from the Player Input component.
    public void OnLook(InputAction.CallbackContext ctx)
    {
        lookScreenPos = ctx.ReadValue<Vector2>();
    }

    
}