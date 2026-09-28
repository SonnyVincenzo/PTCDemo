using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager I;

    [SerializeField] GameObject deathOverlay;
    [SerializeField] GameObject pauseOverlay;

    [Header("UI")]
    [SerializeField] TMP_Text EnemyCountDown;

    [Header("Game Complete UI")]
    [SerializeField] GameObject gameCompleteOverlay;
    [SerializeField] TMP_Text gameCompleteText;

    [TextArea(2, 4)]
    [SerializeField] string gameCompleteMessage = "CONGRATULATIONS\nYOU BEAT THE LEVEL\nYOU'RE PRETTY COOL";

    [Header("Floor Clear Rules")]
    [Tooltip(
        "How long the game waits before officially confirming that the floor is cleared. " +
        "This prevents a bug where the last enemy dies, shoots the player at almost the same time, " +
        "and the game still saves the floor as cleared."
    )]
    [SerializeField] float floorClearConfirmationDelay = 0.25f;

    int enemiesAlive;

    // Important change:
    // This used to be based directly on enemiesAlive <= 0.
    // Now the floor only counts as cleared after a short confirmation delay.
    bool currentFloorCleared = false;

    // Prevents multiple floor-clear confirmation coroutines from running at once.
    Coroutine floorClearConfirmationRoutine;

    public int EnemiesAlive => enemiesAlive;

    // Important change:
    // FloorTransition now reads this confirmed value.
    // This stops stairs/exits from unlocking during a trade-kill frame.
    public bool CurrentFloorCleared => currentFloorCleared;

    public bool PlayerDead { get; private set; }
    public bool IsPaused { get; private set; }
    public bool GameComplete { get; private set; }

    /// <summary>
    /// Fired only when the current floor is officially confirmed cleared.
    /// 
    /// This is no longer fired instantly when the last enemy dies.
    /// That prevents the FLOOR CLEARED text/arrow from appearing if the player
    /// also dies from a late bullet.
    /// </summary>
    public static event System.Action OnCurrentFloorJustCleared;

    bool acceptRestart = false;

    void Awake()
    {
        if (I != null)
        {
            Destroy(gameObject);
            return;
        }

        I = this;

        Time.timeScale = 1f;

        if (deathOverlay != null)
            deathOverlay.SetActive(false);

        if (pauseOverlay != null)
            pauseOverlay.SetActive(false);

        if (gameCompleteOverlay != null)
            gameCompleteOverlay.SetActive(false);

        GameComplete = false;

        acceptRestart = false;
        PlayerDead = false;
        IsPaused = false;
        currentFloorCleared = false;
    }

    void Start()
    {
        // If a FloorManager exists, it will recount enemies when it activates the starting/restart floor.
        // If this is an old test scene without a FloorManager, count all enemies normally.
        if (FindFirstObjectByType<FloorManager>() == null)
        {
            int aliveCount = 0;

            Enemy[] normalEnemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None);

            foreach (Enemy enemy in normalEnemies)
            {
                if (enemy != null && !enemy.IsDead)
                    aliveCount++;
            }

            BossCharger[] bosses = FindObjectsByType<BossCharger>(FindObjectsSortMode.None);

            foreach (BossCharger boss in bosses)
            {
                if (boss != null && !boss.IsDead)
                    aliveCount++;
            }

            SetEnemyCount(aliveCount);
        }
        else
        {
            UpdateEnemiesUI();
        }
    }

    public void SetEnemyCount(int amount)
    {
        enemiesAlive = Mathf.Max(0, amount);

        // When a floor is entered/recounted, the clear state should match the actual enemy count.
        //
        // Example:
        // - Floor has enemies: not cleared.
        // - Floor has no enemies because it was already cleared earlier: cleared.
        currentFloorCleared = enemiesAlive <= 0;

        // If enemies exist again, cancel any pending floor-clear check.
        if (!currentFloorCleared && floorClearConfirmationRoutine != null)
        {
            StopCoroutine(floorClearConfirmationRoutine);
            floorClearConfirmationRoutine = null;
        }

        UpdateEnemiesUI();
    }

    public void RecountEnemiesUnder(Transform floorRoot)
    {
        if (floorRoot == null)
        {
            SetEnemyCount(0);
            return;
        }

        int aliveCount = 0;

        Enemy[] enemiesOnFloor = floorRoot.GetComponentsInChildren<Enemy>(true);

        foreach (Enemy enemy in enemiesOnFloor)
        {
            if (enemy == null)
                continue;

            if (enemy.gameObject.activeInHierarchy && !enemy.IsDead)
                aliveCount++;
        }

        BossCharger[] bossesOnFloor = floorRoot.GetComponentsInChildren<BossCharger>(true);

        foreach (BossCharger boss in bossesOnFloor)
        {
            if (boss == null)
                continue;

            if (boss.gameObject.activeInHierarchy && !boss.IsDead)
                aliveCount++;
        }

        SetEnemyCount(aliveCount);
    }

    public void RegisterEnemy()
    {
        enemiesAlive++;

        // If an enemy gets added/spawned, the floor is definitely not cleared anymore.
        currentFloorCleared = false;

        if (floorClearConfirmationRoutine != null)
        {
            StopCoroutine(floorClearConfirmationRoutine);
            floorClearConfirmationRoutine = null;
        }

        UpdateEnemiesUI();
    }

    public void UnregisterEnemy()
    {
        // If the floor was already officially cleared, do not run the clear logic again.
        if (currentFloorCleared)
            return;

        enemiesAlive = Mathf.Max(0, enemiesAlive - 1);
        UpdateEnemiesUI();

        // The last enemy is dead, but we do NOT immediately confirm the clear.
        // A bullet from that enemy may still kill the player in the same moment.
        if (enemiesAlive <= 0)
        {
            BeginFloorClearConfirmation();
        }
    }

    void BeginFloorClearConfirmation()
    {
        // Do not start several identical confirmation checks.
        if (floorClearConfirmationRoutine != null)
            return;

        floorClearConfirmationRoutine = StartCoroutine(ConfirmFloorClearAfterDelay());
    }

    System.Collections.IEnumerator ConfirmFloorClearAfterDelay()
    {
        // Wait a tiny moment before officially saying the floor is cleared.
        // This catches trade-kill situations:
        // - player kills last enemy
        // - enemy bullet hits player almost immediately after
        yield return new WaitForSecondsRealtime(floorClearConfirmationDelay);

        floorClearConfirmationRoutine = null;

        // If the player died during the delay, this was NOT a valid clear.
        // The floor should reset normally when the player restarts.
        if (PlayerDead)
            yield break;

        // If something spawned or got recounted during the delay, do not clear the floor.
        if (enemiesAlive > 0)
            yield break;

        // Now the floor is officially cleared.
        currentFloorCleared = true;

        // Save the fact that this floor is cleared for the current run.
        if (FloorManager.I != null)
        {
            FloorManager.I.MarkCurrentFloorCleared();
        }

        // Tell UI scripts to show FLOOR CLEARED / arrow.
        OnCurrentFloorJustCleared?.Invoke();
    }

    void UpdateEnemiesUI()
    {
        if (EnemyCountDown != null)
            EnemyCountDown.text = $"Enemies left: {enemiesAlive}";
    }

    public void OnPlayerDied()
    {
        // If the last enemy died but the floor clear was still waiting to be confirmed,
        // cancel it. The player died, so the floor should not be saved as cleared.
        if (floorClearConfirmationRoutine != null)
        {
            StopCoroutine(floorClearConfirmationRoutine);
            floorClearConfirmationRoutine = null;
        }

        StartCoroutine(FreezeFrame(0.04f));

        if (deathOverlay != null)
            deathOverlay.SetActive(true);

        acceptRestart = true;
        PlayerDead = true;
    }

    void Update()
    {
        if (acceptRestart)
        {
            if (deathOverlay != null && !deathOverlay.activeSelf)
                return;

            if (Keyboard.current == null)
                return;

            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartCurrentFloor();
            }

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ReturnToMenu();
            }

            return;
        }

        // Do not allow pause/restart input while the ending screen is open.
        if (GameComplete)
            return;

        if (DialogueCutscene.IsAnyCutscenePlaying)
            return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SetPaused(!IsPaused);
        }
    }

    void SetPaused(bool paused)
    {
        if (PlayerDead)
            return;

        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;

        AudioManager.I?.SetMusicPaused(paused);

        if (pauseOverlay != null)
            pauseOverlay.SetActive(paused);
    }

    public void ResumeGame()
    {
        SetPaused(false);
    }

    public void ReturnToMenu()
    {
        Time.timeScale = 1f;

        // Gameplay music should not continue into the main menu.
        AudioManager.I?.StopMusic();

        SceneManager.LoadScene("MainMenu");
    }

    public void RestartImmediate()
    {
        RestartCurrentFloor();
    }

    void RestartCurrentFloor()
    {
        Time.timeScale = 1f;

        // Important:
        // Do NOT save the loadout here.
        // The player has already died, and PlayerHealth drops/unequips the weapon on death.
        // Saving loadout here would overwrite the checkpoint weapon with "no weapon."
        if (FloorManager.I != null)
            FloorManager.I.SaveCurrentFloorForRestart(false);

        // Restore score/time to the last checkpoint.
        // This prevents the player from keeping points earned on a failed floor attempt.
        ScoreManager.RestoreToCheckpoint();

        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(sceneIndex, LoadSceneMode.Single);
    }

    System.Collections.IEnumerator FreezeFrame(float seconds)
    {
        float oldTimeScale = Time.timeScale;

        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(seconds);

        Time.timeScale = oldTimeScale;
    }

    /// <summary>
    /// Called when the player reaches the final car / escape trigger.
    /// 
    /// This freezes gameplay and opens the final victory screen.
    /// UI buttons still work while Time.timeScale is 0.
    /// </summary>
    public void OnGameCompleted()
    {
        if (GameComplete)
            return;

        GameComplete = true;
        IsPaused = false;

        // Stop gameplay music before showing the ending screen.
        AudioManager.I?.StopMusic();

        // Freeze the world.
        Time.timeScale = 0f;

        // Make sure other overlays are not visible underneath.
        if (deathOverlay != null)
            deathOverlay.SetActive(false);

        if (pauseOverlay != null)
            pauseOverlay.SetActive(false);

        // Finalize score before showing the ending screen.
        string scoreSummary = "";

        if (ScoreManager.I != null)
        {
            ScoreManager.I.FinishRun();
            scoreSummary = "\n\n" + ScoreManager.I.GetFinalScoreSummary();
        }

        // Set ending text.
        // This shows the normal ending message, then score, kills, time, bonus, and rank.
        if (gameCompleteText != null)
            gameCompleteText.text = gameCompleteMessage + scoreSummary;

        // Show the ending screen.
        if (gameCompleteOverlay != null)
            gameCompleteOverlay.SetActive(true);
    }

    /// <summary>
    /// Used by the ending screen Restart Level button.
    /// 
    /// This starts the whole level/run over from the beginning,
    /// clears saved floor/checkpoint progress,
    /// clears cutscene progress,
    /// and requests the intro cutscene again.
    /// </summary>
    public void RestartLevelFromBeginning()
    {
        // Make sure the game is not frozen from the ending screen.
        Time.timeScale = 1f;

        // Clear floor progress, cleared floors, checkpoint position,
        // saved weapons, ammo, etc.
        FloorManager.ResetRunProgress();

        // Reset score for the new full run.
        ScoreManager.ResetRunScore();

        // Clear all cutscenes that were marked as already played this run.
        RunCutsceneState.ResetRun();

        // IMPORTANT:
        // ResetRun() turns the intro request off,
        // so we request it again immediately after resetting.
        //
        // This makes the intro cutscene play again when the scene reloads.
        RunCutsceneState.RequestIntroCutscene();

        // Reload the current gameplay scene from the beginning.
        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(sceneIndex, LoadSceneMode.Single);
    }
}