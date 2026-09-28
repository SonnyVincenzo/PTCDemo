using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Handles a dialogue overlay.
/// 
/// The actual gameplay scene remains visible behind the UI.
/// This script only shows UI panels, portraits, and typewriter text.
/// 
/// The cutscene can freeze gameplay by setting Time.timeScale to 0.
/// It also disables selected player scripts so the player cannot shoot,
/// dodge, move, or pick up weapons during the dialogue.
/// </summary>
public class DialogueCutscene : MonoBehaviour
{

    [Header("Auto Play")]
    [SerializeField] private bool playFromMainMenuStart = false;

    /// <summary>
    /// Lets other scripts know a cutscene is currently blocking gameplay.
    /// GameManager can use this to ignore pause input during the cutscene.
    /// </summary>
    public static bool IsAnyCutscenePlaying { get; private set; }

    [System.Serializable]
    public class DialogueLine
    {
        [Tooltip("Name shown above or beside the dialogue text. Example: PHONE, PLAYER, CONTRACTOR.")]
        public string speakerName = "PHONE";

        [Tooltip("Portrait shown during this line. Use your phone sprite, player portrait, etc.")]
        public Sprite portrait;

        [TextArea(2, 5)]
        [Tooltip("The text that appears in the dialogue box.")]
        public string text;
    }

    [Header("Cutscene UI")]
    [Tooltip("The full UI root object for the cutscene. This should contain the portrait panel and dialogue panel.")]
    [SerializeField] GameObject cutsceneRoot;

    [Tooltip("Text object used for the speaker name.")]
    [SerializeField] TMP_Text speakerText;

    [Tooltip("Text object used for the main dialogue.")]
    [SerializeField] TMP_Text dialogueText;

    [Tooltip("Small text like 'PRESS ENTER' or 'CLICK TO CONTINUE'.")]
    [SerializeField] TMP_Text continuePromptText;

    [Tooltip("Image used for the speaker portrait, phone sprite, mask sprite, etc.")]
    [SerializeField] Image portraitImage;

    [Header("Dialogue")]
    [SerializeField] DialogueLine[] lines;

    [Tooltip("Characters typed per second. Higher number means faster text.")]
    [SerializeField] float charactersPerSecond = 45f;

    [Header("Gameplay Blocking")]
    [Tooltip("If true, gameplay physics and enemy movement stop during the cutscene.")]
    [SerializeField] bool freezeTimeDuringCutscene = true;

    [Tooltip("Player-related scripts to disable during the cutscene. Usually PlayerController and WeaponHolder.")]
    [SerializeField] MonoBehaviour[] scriptsToDisableDuringCutscene;

    [Tooltip("Optional UI objects to hide during the cutscene, like ammo/enemy counters.")]
    [SerializeField] GameObject[] objectsToHideDuringCutscene;

    int currentLineIndex;
    bool isPlaying;
    bool isTyping;
    string currentFullText = "";
    Coroutine typingCoroutine;

    float previousTimeScale = 1f;

    bool[] previousScriptEnabledStates;
    bool[] previousObjectActiveStates;

    void Awake()
    {
        // Start hidden. The gameplay scene should be visible normally.
        if (cutsceneRoot != null)
            cutsceneRoot.SetActive(false);

        if (continuePromptText != null)
            continuePromptText.gameObject.SetActive(false);
    }

    void Start()
    {
        // Only the intro phone call controller should have this enabled.
        // Boss cutscenes and other floor cutscenes should leave it disabled.
        if (!playFromMainMenuStart)
            return;

        if (RunCutsceneState.ConsumeIntroCutsceneRequest())
        {
            BeginCutscene();
        }
    }

    void Update()
    {
        if (!isPlaying)
            return;

        if (AdvancePressedThisFrame())
        {
            AdvanceDialogue();
        }
    }

    /// <summary>
    /// Starts the dialogue cutscene.
    /// You can also call this from another script later for mid-level story moments.
    /// </summary>
    public void BeginCutscene()
    {
        if (isPlaying)
            return;

        if (lines == null || lines.Length == 0)
        {
            Debug.LogWarning("DialogueCutscene: No dialogue lines assigned.");
            return;
        }

        isPlaying = true;
        IsAnyCutscenePlaying = true;
        currentLineIndex = 0;

        // Show the whole overlay.
        if (cutsceneRoot != null)
            cutsceneRoot.SetActive(true);

        // Hide normal gameplay UI if assigned.
        StoreAndHideObjects();

        // Disable player control scripts if assigned.
        StoreAndDisableScripts();

        // Freeze the world behind the UI.
        if (freezeTimeDuringCutscene)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        ShowLine(currentLineIndex);
    }

    /// <summary>
    /// Checks all valid cutscene advance inputs.
    /// This uses the new Input System, matching your current project.
    /// </summary>
    bool AdvancePressedThisFrame()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null)
        {
            if (keyboard.enterKey.wasPressedThisFrame)
                return true;

            if (keyboard.spaceKey.wasPressedThisFrame)
                return true;

            if (keyboard.eKey.wasPressedThisFrame)
                return true;
        }

        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            return true;

        return false;
    }

    /// <summary>
    /// Advances the cutscene.
    /// 
    /// If the current line is still typing, pressing the button instantly completes it.
    /// If the current line is already complete, pressing the button moves to the next line.
    /// </summary>
    void AdvanceDialogue()
    {
        if (isTyping)
        {
            CompleteCurrentLineImmediately();
            return;
        }

        currentLineIndex++;

        if (currentLineIndex >= lines.Length)
        {
            EndCutscene();
            return;
        }

        ShowLine(currentLineIndex);
    }

    /// <summary>
    /// Displays one dialogue line and starts the typewriter effect.
    /// </summary>
    void ShowLine(int index)
    {
        DialogueLine line = lines[index];

        if (speakerText != null)
            speakerText.text = line.speakerName;

        if (portraitImage != null)
        {
            portraitImage.sprite = line.portrait;
            portraitImage.enabled = line.portrait != null;
        }

        if (continuePromptText != null)
            continuePromptText.gameObject.SetActive(false);

        currentFullText = line.text;

        if (typingCoroutine != null)
            StopCoroutine(typingCoroutine);

        typingCoroutine = StartCoroutine(TypeLine(currentFullText));
    }

    /// <summary>
    /// Types text one character at a time.
    /// Uses WaitForSecondsRealtime because Time.timeScale is usually 0 during the cutscene.
    /// </summary>
    IEnumerator TypeLine(string textToType)
    {
        isTyping = true;

        if (dialogueText != null)
            dialogueText.text = "";

        float delay = 1f / Mathf.Max(1f, charactersPerSecond);

        for (int i = 0; i < textToType.Length; i++)
        {
            if (dialogueText != null)
                dialogueText.text += textToType[i];

            yield return new WaitForSecondsRealtime(delay);
        }

        isTyping = false;

        if (continuePromptText != null)
        {
            continuePromptText.text = "PRESS ENTER";
            continuePromptText.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Skips the typewriter effect and shows the whole current line.
    /// </summary>
    void CompleteCurrentLineImmediately()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        if (dialogueText != null)
            dialogueText.text = currentFullText;

        isTyping = false;

        if (continuePromptText != null)
        {
            continuePromptText.text = "PRESS ENTER";
            continuePromptText.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Ends the cutscene and returns control to the player.
    /// </summary>
    void EndCutscene()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        isTyping = false;
        isPlaying = false;
        IsAnyCutscenePlaying = false;

        if (cutsceneRoot != null)
            cutsceneRoot.SetActive(false);

        if (freezeTimeDuringCutscene)
            Time.timeScale = previousTimeScale;

        RestoreDisabledScripts();
        RestoreHiddenObjects();
    }

    /// <summary>
    /// Stores which scripts were enabled before the cutscene,
    /// force-stops important gameplay scripts,
    /// then disables them for the cutscene.
    /// </summary>
    void StoreAndDisableScripts()
    {
        if (scriptsToDisableDuringCutscene == null)
            return;

        previousScriptEnabledStates = new bool[scriptsToDisableDuringCutscene.Length];

        for (int i = 0; i < scriptsToDisableDuringCutscene.Length; i++)
        {
            MonoBehaviour script = scriptsToDisableDuringCutscene[i];

            if (script == null)
                continue;

            previousScriptEnabledStates[i] = script.enabled;

            // If this is the player controller, clear movement and animation first.
            PlayerController playerController = script as PlayerController;
            if (playerController != null)
            {
                playerController.ForceStopForCutscene();
            }

            // If this is the weapon holder, stop firing first.
            WeaponHolder weaponHolder = script as WeaponHolder;
            if (weaponHolder != null)
            {
                weaponHolder.StopAttack();
            }

            script.enabled = false;
        }
    }

    /// <summary>
    /// Restores scripts to whatever enabled/disabled state they had before the cutscene.
    /// </summary>
    void RestoreDisabledScripts()
    {
        if (scriptsToDisableDuringCutscene == null || previousScriptEnabledStates == null)
            return;

        int count = Mathf.Min(scriptsToDisableDuringCutscene.Length, previousScriptEnabledStates.Length);

        for (int i = 0; i < count; i++)
        {
            MonoBehaviour script = scriptsToDisableDuringCutscene[i];

            if (script == null)
                continue;

            script.enabled = previousScriptEnabledStates[i];
        }
    }

    /// <summary>
    /// Stores which optional objects were active before the cutscene,
    /// then hides them.
    /// </summary>
    void StoreAndHideObjects()
    {
        if (objectsToHideDuringCutscene == null)
            return;

        previousObjectActiveStates = new bool[objectsToHideDuringCutscene.Length];

        for (int i = 0; i < objectsToHideDuringCutscene.Length; i++)
        {
            GameObject obj = objectsToHideDuringCutscene[i];

            if (obj == null)
                continue;

            previousObjectActiveStates[i] = obj.activeSelf;
            obj.SetActive(false);
        }
    }

    /// <summary>
    /// Restores optional hidden objects to their previous active state.
    /// </summary>
    void RestoreHiddenObjects()
    {
        if (objectsToHideDuringCutscene == null || previousObjectActiveStates == null)
            return;

        int count = Mathf.Min(objectsToHideDuringCutscene.Length, previousObjectActiveStates.Length);

        for (int i = 0; i < count; i++)
        {
            GameObject obj = objectsToHideDuringCutscene[i];

            if (obj == null)
                continue;

            obj.SetActive(previousObjectActiveStates[i]);
        }
    }
}