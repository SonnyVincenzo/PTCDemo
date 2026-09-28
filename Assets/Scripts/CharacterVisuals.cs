using UnityEngine;
using System.Collections;

/// <summary>
/// Controls the visible character sprite/animation.
///
/// This script is usually placed on the torso visual object:
///
/// Player
/// - Visuals
///   - SpriteRenderer
///   - Animator
///   - CharacterVisuals
///
/// The torso Animator handles weapon poses.
/// The optional legs Animator handles walking.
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
    /// Old/simple movement method.
    ///
    /// This only knows speed, not direction.
    /// It is kept so old code still works.
    /// For proper leg rotation, use SetMoveVector instead.
    /// </summary>
    public void SetMoveSpeed(float speed)
    {
        if (isDead)
            return;

        SetAnimatorSpeed(speed);
    }

    /// <summary>
    /// Preferred movement method.
    ///
    /// This updates:
    /// - torso Speed parameter
    /// - legs Speed parameter
    /// - legs rotation toward movement direction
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
    /// Rotates the legs toward the movement direction.
    ///
    /// The player root can still rotate toward the mouse.
    /// This lets the torso aim one way while the legs walk another way.
    /// </summary>
    private void UpdateLegRotation(Vector2 movementVector, bool isMoving)
    {
        if (legsPivot == null)
            return;

        if (isMoving && rotateLegsTowardMovement && movementVector.sqrMagnitude > 0.0001f)
        {
            float movementAngle = Mathf.Atan2(movementVector.y, movementVector.x) * Mathf.Rad2Deg;

            // This sets world rotation.
            // That is intentional, because the Player root is already rotating toward aim.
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
    /// Updates the full-body/torso weapon pose.
    /// 
    /// If this character's Animator does not have WeaponStance,
    /// the method safely does nothing. This is useful for placeholder enemies.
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
    /// Checks whether an Animator has a parameter with the given hash.
    /// This prevents warnings when placeholder enemies do not have all parameters yet.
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
    /// Plays the torso attack animation.
    ///
    /// The actual damage is still handled by the weapon script.
    /// This only tells the torso Animator to show a swing animation.
    /// </summary>
    public void PlayAttackAnimation(float duration)
    {
        if (isDead)
            return;

        if (animator == null)
            return;

        // Some placeholder enemies may not have attack animation parameters yet.
        // If the Animator does not support attacks, safely do nothing.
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