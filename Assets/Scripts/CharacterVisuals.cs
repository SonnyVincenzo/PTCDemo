using UnityEngine;
using System.Collections;

/// <summary>
/// Controls character sprites and animation parameters. The torso Animator handles weapon
/// poses and attacks; an optional legs Animator handles locomotion. Typically attached to the
/// character's visual child object.
/// </summary>
public class CharacterVisuals : MonoBehaviour
{
    [Header("Torso References")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Animator animator;

    [Header("Optional Legs References")]
    [Tooltip("Optional. Drag the LegsVisuals object here if this character has separate legs.")]
    [SerializeField] private Transform legsPivot;

    [Tooltip("Optional. Drag the Animator from LegsVisuals here.")]
    [SerializeField] private Animator legsAnimator;

    [Tooltip("Optional. Drag the SpriteRenderer from LegsVisuals here.")]
    [SerializeField] private SpriteRenderer legsSpriteRenderer;

    [Header("Leg Rotation")]
    [Tooltip("If true, the legs rotate toward the movement direction while the torso keeps aiming normally.")]
    [SerializeField] private bool rotateLegsTowardMovement = true;

    [Tooltip("If true, the legs face the same direction as the torso/player when standing still.")]
    [SerializeField] private bool legsFaceAimWhenIdle = true;

    [Tooltip(
        "Use -90 if your leg sprite is drawn facing UP. " +
        "Use 0 if your leg sprite is drawn facing RIGHT."
    )]
    [SerializeField] private float legsAngleOffset = -90f;

    [Tooltip("Movement amount needed before the walk animation starts.")]
    [SerializeField] private float minimumMoveAmount = 0.05f;

    [Header("Death Visual")]
    [SerializeField] private Sprite deathSprite;

    [Tooltip("Sorting order used after death.")]
    [SerializeField] private int deadSortingOrder = 5;

    [Tooltip("If true, separate legs are hidden when the death sprite appears.")]
    [SerializeField] private bool hideLegsOnDeath = true;

    // Torso and legs both use Speed.
    // Torso also uses WeaponStance.
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int WeaponStanceHash = Animator.StringToHash("WeaponStance");

    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int IsAttackingHash = Animator.StringToHash("IsAttacking");

    private Coroutine attackAnimationRoutine;

    private bool isDead;

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (animator == null)
            animator = GetComponent<Animator>();

        // If legsPivot is assigned but the leg components are empty,
        // try to find them automatically on the LegsVisuals object.
        if (legsPivot != null)
        {
            if (legsAnimator == null)
                legsAnimator = legsPivot.GetComponent<Animator>();

            if (legsSpriteRenderer == null)
                legsSpriteRenderer = legsPivot.GetComponent<SpriteRenderer>();
        }
    }

    /// <summary>
    /// Updates movement speed without directional information. Retained for compatibility;
    /// SetMoveVector also updates leg rotation.
    /// </summary>
    public void SetMoveSpeed(float speed)
    {
        if (isDead)
            return;

        SetAnimatorSpeed(speed);
    }

    /// <summary>
    /// Updates torso and leg animation speeds and aligns the legs with movement.
    /// </summary>
    public void SetMoveVector(Vector2 movementVector)
    {
        if (isDead)
            return;

        float speed = movementVector.magnitude;
        bool isMoving = speed > minimumMoveAmount;

        SetAnimatorSpeed(isMoving ? speed : 0f);
        UpdateLegRotation(movementVector, isMoving);
    }

    /// <summary>
    /// Sets Speed on both torso and legs Animators.
    /// </summary>
    private void SetAnimatorSpeed(float speed)
    {
        if (animator != null)
            animator.SetFloat(SpeedHash, speed);

        if (legsAnimator != null)
            legsAnimator.SetFloat(SpeedHash, speed);
    }

    /// <summary>
    /// Rotates the legs independently of the aiming direction.
    /// </summary>
    private void UpdateLegRotation(Vector2 movementVector, bool isMoving)
    {
        if (legsPivot == null)
            return;

        if (isMoving && rotateLegsTowardMovement && movementVector.sqrMagnitude > 0.0001f)
        {
            float movementAngle = Mathf.Atan2(movementVector.y, movementVector.x) * Mathf.Rad2Deg;

            // Use world rotation to decouple leg orientation from root aiming rotation.
            legsPivot.rotation = Quaternion.Euler(
                0f,
                0f,
                movementAngle + legsAngleOffset
            );
        }
        else if (!isMoving && legsFaceAimWhenIdle)
        {
            // Local identity means the legs face the same direction as the player/torso.
            legsPivot.localRotation = Quaternion.identity;
        }
    }

    /// <summary>
    /// Updates the torso weapon pose if the Animator defines WeaponStance.
    /// </summary>
    public void SetWeaponStance(CharacterWeaponStance stance)
    {
        if (isDead)
            return;

        if (animator == null)
            return;

        if (!HasAnimatorParameter(animator, WeaponStanceHash))
            return;

        animator.SetInteger(WeaponStanceHash, (int)stance);
    }

    /// <summary>
    /// Returns the torso to the normal unarmed pose.
    /// </summary>
    public void SetUnarmed()
    {
        SetWeaponStance(CharacterWeaponStance.Unarmed);
    }

    /// <summary>
    /// Turns this character into a corpse sprite.
    /// </summary>
    public void ShowDeathSprite()
    {
        isDead = true;

        if (animator != null)
        {
            animator.SetFloat(SpeedHash, 0f);
            animator.enabled = false;
        }

        if (legsAnimator != null)
        {
            legsAnimator.SetFloat(SpeedHash, 0f);
            legsAnimator.enabled = false;
        }

        if (hideLegsOnDeath && legsPivot != null)
            legsPivot.gameObject.SetActive(false);

        if (spriteRenderer == null)
            return;

        if (deathSprite != null)
            spriteRenderer.sprite = deathSprite;

        spriteRenderer.sortingOrder = deadSortingOrder;
    }

    /// <summary>
    /// Checks for an Animator parameter by hash to avoid accessing unsupported parameters.
    /// </summary>
    private bool HasAnimatorParameter(Animator targetAnimator, int parameterHash)
    {
        if (targetAnimator == null)
            return false;

        foreach (AnimatorControllerParameter parameter in targetAnimator.parameters)
        {
            if (parameter.nameHash == parameterHash)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Triggers the torso attack animation. Hit detection and damage remain the
    /// responsibility of the weapon.
    /// </summary>
    public void PlayAttackAnimation(float duration)
    {
        if (isDead)
            return;

        if (animator == null)
            return;

        // Skip attack animation when the required Animator parameters are absent.
        if (!HasAnimatorParameter(animator, AttackHash))
            return;

        if (!HasAnimatorParameter(animator, IsAttackingHash))
            return;

        if (attackAnimationRoutine != null)
            StopCoroutine(attackAnimationRoutine);

        attackAnimationRoutine = StartCoroutine(PlayAttackAnimationRoutine(duration));
    }


    /// <summary>
    /// Keeps IsAttacking true briefly so normal idle/walk transitions do not
    /// instantly interrupt the attack animation.
    /// </summary>
    private IEnumerator PlayAttackAnimationRoutine(float duration)
    {
        float safeDuration = Mathf.Max(0.01f, duration);

        animator.SetBool(IsAttackingHash, true);

        // Reset first so repeated melee clicks can still retrigger the animation.
        animator.ResetTrigger(AttackHash);
        animator.SetTrigger(AttackHash);

        yield return new WaitForSeconds(safeDuration);

        animator.SetBool(IsAttackingHash, false);

        attackAnimationRoutine = null;
    }
}