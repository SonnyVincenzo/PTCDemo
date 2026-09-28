using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Handles the floor-clear feedback UI:
/// 
/// 1. Shows a flashing "FLOOR CLEARED" TMP text in the middle of the screen
///    when the last enemy dies.
/// 
/// 2. Shows a pulsing arrow that points toward the correct exit/transition
///    for the currently active floor.
/// 
/// This script is meant for a normal Screen Space Canvas.
/// </summary>
public class FloorClearUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("TMP text shown in the middle of the screen when a floor is cleared.")]
    [SerializeField] private TMP_Text floorClearedText;

    [Tooltip("UI arrow RectTransform that points toward the next progression exit.")]
    [SerializeField] private RectTransform arrowRect;

    [Tooltip("Optional. If left empty, Camera.main will be used.")]
    [SerializeField] private Camera worldCamera;

    [Header("Text Settings")]
    [Tooltip("Exact message shown when the floor is cleared.")]
    [SerializeField] private string clearMessage = "FLOOR CLEARED";

    [Tooltip("How long the flashing text remains visible.")]
    [SerializeField] private float textVisibleDuration = 1.75f;

    [Tooltip("How fast the text flashes.")]
    [SerializeField] private float textFlashSpeed = 8f;

    [Header("Arrow Settings")]
    [Tooltip("World-space offset applied to the target so the arrow points a little above it.")]
    [SerializeField] private Vector3 targetWorldOffset = new Vector3(0f, 1.5f, 0f);

    [Tooltip("How far the arrow should stay away from the edge of the screen.")]
    [SerializeField] private float screenEdgePadding = 80f;

    [Tooltip("If the target is visible on-screen, the arrow sits this many pixels above it.")]
    [SerializeField] private float onScreenArrowYOffset = 60f;

    [Tooltip("How fast the arrow pulses.")]
    [SerializeField] private float arrowPulseSpeed = 3f;

    [Tooltip("How much the arrow grows/shrinks while pulsing.")]
    [SerializeField] private float arrowPulseAmount = 0.12f;

    private Color floorClearedBaseColor;
    private Vector3 arrowBaseScale;

    private Coroutine textRoutine;
    private Transform currentTarget;

    private void Awake()
    {
        if (worldCamera == null)
            worldCamera = Camera.main;

        if (floorClearedText != null)
        {
            floorClearedBaseColor = floorClearedText.color;
            floorClearedText.text = clearMessage;
            floorClearedText.gameObject.SetActive(false);
        }

        if (arrowRect != null)
        {
            arrowBaseScale = arrowRect.localScale;
            arrowRect.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        GameManager.OnCurrentFloorJustCleared += HandleFloorJustCleared;
    }

    private void OnDisable()
    {
        GameManager.OnCurrentFloorJustCleared -= HandleFloorJustCleared;
    }

    private void Update()
    {
        UpdateArrow();
    }

    /// <summary>
    /// Called exactly when the current floor becomes cleared.
    /// </summary>
    private void HandleFloorJustCleared()
    {
        if (textRoutine != null)
            StopCoroutine(textRoutine);

        textRoutine = StartCoroutine(ShowFloorClearedTextRoutine());
    }

    /// <summary>
    /// Shows the flashing "FLOOR CLEARED" text briefly.
    /// Uses unscaled time so it still behaves correctly if time scale ever changes.
    /// </summary>
    private IEnumerator ShowFloorClearedTextRoutine()
    {
        if (floorClearedText == null)
            yield break;

        floorClearedText.text = clearMessage;
        floorClearedText.gameObject.SetActive(true);

        float timer = 0f;

        while (timer < textVisibleDuration)
        {
            timer += Time.unscaledDeltaTime;

            // Flash alpha between lower and higher visibility.
            float flash = (Mathf.Sin(timer * textFlashSpeed) + 1f) * 0.5f;

            Color c = floorClearedBaseColor;
            c.a = Mathf.Lerp(0.25f, 1f, flash);
            floorClearedText.color = c;

            yield return null;
        }

        floorClearedText.color = floorClearedBaseColor;
        floorClearedText.gameObject.SetActive(false);
        textRoutine = null;
    }

    /// <summary>
    /// Updates the pulsing direction arrow.
    /// The arrow is visible whenever the current floor is already cleared
    /// and a valid progress exit can be found.
    /// </summary>
    private void UpdateArrow()
    {
        // Hide the arrow if we do not have the basic things we need.
        if (arrowRect == null || GameManager.I == null)
        {
            SetArrowVisible(false);
            return;
        }

        // If the player is dead, do not show the guidance arrow.
        if (GameManager.I.PlayerDead)
        {
            SetArrowVisible(false);
            return;
        }

        // Only show the arrow when the current floor is cleared.
        if (!GameManager.I.CurrentFloorCleared)
        {
            SetArrowVisible(false);
            return;
        }

        if (worldCamera == null)
            worldCamera = Camera.main;

        if (worldCamera == null)
        {
            SetArrowVisible(false);
            return;
        }

        currentTarget = FindProgressTargetForCurrentFloor();

        if (currentTarget == null)
        {
            SetArrowVisible(false);
            return;
        }

        SetArrowVisible(true);

        Vector3 targetWorldPosition = currentTarget.position + targetWorldOffset;
        Vector3 targetScreenPoint3D = worldCamera.WorldToScreenPoint(targetWorldPosition);

        Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 screenPoint = new Vector2(targetScreenPoint3D.x, targetScreenPoint3D.y);

        bool targetBehindCamera = targetScreenPoint3D.z < 0f;

        // If the target is behind the camera, flip the screen direction
        // so the arrow still points the correct way.
        if (targetBehindCamera)
        {
            screenPoint = screenCenter - (screenPoint - screenCenter);
        }

        bool targetOnScreen =
            !targetBehindCamera &&
            screenPoint.x >= screenEdgePadding &&
            screenPoint.x <= Screen.width - screenEdgePadding &&
            screenPoint.y >= screenEdgePadding &&
            screenPoint.y <= Screen.height - screenEdgePadding;

        Vector2 arrowScreenPosition;
        Vector2 directionFromCenter;

        if (targetOnScreen)
        {
            // If the target is on-screen, place the arrow slightly above it.
            arrowScreenPosition = screenPoint + Vector2.up * onScreenArrowYOffset;
            directionFromCenter = arrowScreenPosition - screenCenter;
        }
        else
        {
            // If the target is off-screen, clamp the arrow to the screen edge.
            directionFromCenter = screenPoint - screenCenter;

            if (directionFromCenter.sqrMagnitude < 0.0001f)
                directionFromCenter = Vector2.up;

            arrowScreenPosition = GetClampedEdgePosition(screenCenter, directionFromCenter.normalized);
        }

        // Place the UI arrow.
        arrowRect.position = arrowScreenPosition;

        // Rotate the arrow so it points toward the target direction.
        float angle = Mathf.Atan2(directionFromCenter.y, directionFromCenter.x) * Mathf.Rad2Deg - 90f;
        arrowRect.rotation = Quaternion.Euler(0f, 0f, angle);

        // Pulse the arrow scale.
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * arrowPulseSpeed) * arrowPulseAmount;
        arrowRect.localScale = arrowBaseScale * pulse;
    }

    /// <summary>
    /// Finds the transition/final exit for the currently active floor
    /// that is marked as the intended progress exit.
    /// </summary>
    private Transform FindProgressTargetForCurrentFloor()
    {
        if (FloorManager.I == null)
            return null;

        Transform currentFloorRoot = FloorManager.I.CurrentFloorRoot;

        if (currentFloorRoot == null)
            return null;

        // First, try to find a normal floor transition that is marked as a progress exit.
        FloorTransition[] transitions = currentFloorRoot.GetComponentsInChildren<FloorTransition>(true);

        foreach (FloorTransition transition in transitions)
        {
            if (transition != null && transition.IsProgressExit)
                return transition.transform;
        }

        // If none was found, try the final car / level exit.
        FinalCarEscapeTrigger[] finalExits = currentFloorRoot.GetComponentsInChildren<FinalCarEscapeTrigger>(true);

        foreach (FinalCarEscapeTrigger finalExit in finalExits)
        {
            if (finalExit != null && finalExit.IsProgressExit)
                return finalExit.transform;
        }

        return null;
    }

    /// <summary>
    /// Clamps an arrow position to the visible screen edge
    /// while still keeping the direction correct.
    /// </summary>
    private Vector2 GetClampedEdgePosition(Vector2 screenCenter, Vector2 direction)
    {
        float halfWidth = (Screen.width * 0.5f) - screenEdgePadding;
        float halfHeight = (Screen.height * 0.5f) - screenEdgePadding;

        float distanceScale = float.MaxValue;

        if (Mathf.Abs(direction.x) > 0.0001f)
            distanceScale = Mathf.Min(distanceScale, halfWidth / Mathf.Abs(direction.x));

        if (Mathf.Abs(direction.y) > 0.0001f)
            distanceScale = Mathf.Min(distanceScale, halfHeight / Mathf.Abs(direction.y));

        return screenCenter + direction * distanceScale;
    }

    /// <summary>
    /// Shows or hides the arrow GameObject safely.
    /// </summary>
    private void SetArrowVisible(bool visible)
    {
        if (arrowRect == null)
            return;

        if (arrowRect.gameObject.activeSelf != visible)
            arrowRect.gameObject.SetActive(visible);
    }
}