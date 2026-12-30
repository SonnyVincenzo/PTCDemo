using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Classifies player kills for scoring independently of the weapon's gameplay category.
/// </summary>
public enum ScoreKillMethod
{
    Unknown,
    Ranged,
    Melee
}

/// <summary>
/// Tracks score, kill and combo bonuses, active gameplay time and completion bonuses. Run
/// state persists across scene reloads and score checkpoints support floor restarts.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    public static ScoreManager I { get; private set; }

    [Header("Live UI")]
    [Tooltip("Optional TMP text for showing the current score during gameplay.")]
    [SerializeField] private TMP_Text scoreText;

    [Tooltip("Optional TMP text for showing the active combo during gameplay.")]
    [SerializeField] private TMP_Text comboText;

    [Tooltip("Optional TMP text for showing the active run timer during gameplay.")]
    [SerializeField] private TMP_Text timerText;

    [Header("Base Kill Scores")]
    [Tooltip("Default score for killing a normal enemy with a gun.")]
    [SerializeField] private int rangedKillScore = 500;

    [Tooltip("Default score awarded for melee kills. Typically higher than the ranged kill score.")]
    [SerializeField] private int meleeKillScore = 1000;

    [Tooltip("Score for killing a boss.")]
    [SerializeField] private int bossKillScore = 5000;

    [Header("Combo")]
    [Tooltip("Time in seconds after a kill during which the combo can be extended.")]
    [SerializeField] private float comboWindow = 2.0f;

    [Tooltip("Extra points added for every combo level after the first kill.")]
    [SerializeField] private int comboBonusPerStack = 250;

    [Header("Time Bonus")]
    [Tooltip("Target clear time in seconds. Finishing faster than this gives bonus points.")]
    [SerializeField] private float targetClearTimeSeconds = 180f;

    [Tooltip("Points gained for every second under the target clear time.")]
    [SerializeField] private int timeBonusPerSecondUnderTarget = 25;

    [Header("Rank Thresholds")]
    [SerializeField] private int sRankScore = 30000;
    [SerializeField] private int aRankScore = 20000;
    [SerializeField] private int bRankScore = 12000;
    [SerializeField] private int cRankScore = 6000;

    /// <summary>
    /// Maps each victim instance ID to the most recent player damage event, including attack
    /// type, weapon and time.
    /// </summary>
    private struct DamageCredit
    {
        public Faction sourceFaction;
        public ScoreKillMethod killMethod;
        public WeaponData weaponData;
        public float unscaledTime;

        public DamageCredit(
            Faction sourceFaction,
            ScoreKillMethod killMethod,
            WeaponData weaponData,
            float unscaledTime
        )
        {
            this.sourceFaction = sourceFaction;
            this.killMethod = killMethod;
            this.weaponData = weaponData;
            this.unscaledTime = unscaledTime;
        }
    }

    // Static run state persists across scene reloads.
    private static bool runInitialized;
    private static int runScore;
    private static int checkpointScore;
    private static int totalKills;
    private static int checkpointTotalKills;
    private static int totalKillScore;
    private static int checkpointKillScore;

    private static int totalComboBonusScore;
    private static int checkpointComboBonusScore;

    private static float activeRunTime;
    private static float checkpointActiveRunTime;

    private static int comboCount;
    private static float comboTimer;

    // Stores the combo count and remaining combo time at the floor checkpoint.
    private static int checkpointComboCount;
    private static float checkpointComboTimer;

    private static bool runFinished;
    private static int finalTimeBonus;

    private static readonly Dictionary<EntityId, DamageCredit> lastDamageByVictim =
        new Dictionary<EntityId, DamageCredit>();

    public int RunScore => runScore;
    public int TotalKills => totalKills;
    public float ActiveRunTime => activeRunTime;

    private void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;

        if (!runInitialized)
        {
            ResetRunScore();
        }

        RefreshLiveUI();
    }

    private void OnDestroy()
    {
        if (I == this)
            I = null;
    }

    private void Update()
    {
        if (runFinished)
        {
            RefreshLiveUI();
            return;
        }

        bool gameplayTimeIsRunning = ShouldCountGameplayTime();

        // Count only active gameplay time.
        // This excludes pause, cutscenes, death screen, and ending screen.
        if (gameplayTimeIsRunning)
        {
            activeRunTime += Time.deltaTime;

            // Advance the combo timer only during active gameplay.
            UpdateComboTimer();
        }

        RefreshLiveUI();
    }

    /// <summary>
    /// Returns whether active gameplay is in progress, excluding pause, dialogue, death and
    /// ending screens.
    /// </summary>
    private bool ShouldCountGameplayTime()
    {
        if (GameManager.I == null)
            return true;

        if (GameManager.I.PlayerDead)
            return false;

        if (GameManager.I.IsPaused)
            return false;

        if (GameManager.I.GameComplete)
            return false;

        if (DialogueCutscene.IsAnyCutscenePlaying)
            return false;

        return true;
    }

    /// <summary>
    /// Records damage attribution without awarding points. The final lethal hit determines
    /// the attack type credited when the target dies.
    /// </summary>
    public void RegisterDamage(
        GameObject victimRoot,
        Faction sourceFaction,
        ScoreKillMethod killMethod,
        WeaponData weaponData
    )
    {
        if (victimRoot == null)
            return;

        if (runFinished)
            return;

        // Only player kills should create score credit.
        if (sourceFaction != Faction.Player)
            return;

        if (GameManager.I != null && GameManager.I.PlayerDead)
            return;

        EntityId victimId = victimRoot.GetEntityId();

        lastDamageByVictim[victimId] = new DamageCredit(
            sourceFaction,
            killMethod,
            weaponData,
            Time.unscaledTime
        );
    }

    /// <summary>
    /// Awards kill score when an enemy or boss dies.
    /// </summary>
    public void RegisterKill(GameObject victimRoot, bool isBoss)
    {
        if (victimRoot == null)
            return;

        if (runFinished)
            return;

        // Ignore kills registered after player death to avoid scoring on failed attempts.
        if (GameManager.I != null && GameManager.I.PlayerDead)
            return;

        EntityId victimId = victimRoot.GetEntityId();

        if (!lastDamageByVictim.TryGetValue(victimId, out DamageCredit credit))
            return;

        lastDamageByVictim.Remove(victimId);

        if (credit.sourceFaction != Faction.Player)
            return;

        int baseScore = GetBaseKillScore(credit, isBoss);

        // Combo starts at 1.
        // The first kill gets no combo bonus.
        // The second fast kill gets one stack of bonus, etc.
        if (comboTimer > 0f)
            comboCount++;
        else
            comboCount = 1;

        comboTimer = comboWindow;

        int comboBonus = Mathf.Max(0, comboCount - 1) * comboBonusPerStack;
        int earnedScore = baseScore + comboBonus;

        // Store the parts separately so the ending screen can show a breakdown.
        totalKillScore += baseScore;
        totalComboBonusScore += comboBonus;

        // runScore is still the combined live score.
        runScore += earnedScore;

        totalKills++;

        RefreshLiveUI();
    }

    /// <summary>
    /// Calculates the base score before combo bonus.
    /// </summary>
    private int GetBaseKillScore(DamageCredit credit, bool isBoss)
    {
        if (isBoss)
            return bossKillScore;

        int baseScore;

        switch (credit.killMethod)
        {
            case ScoreKillMethod.Melee:
                baseScore = meleeKillScore;
                break;

            case ScoreKillMethod.Ranged:
                baseScore = rangedKillScore;
                break;

            default:
                baseScore = rangedKillScore;
                break;
        }

        // Optional weapon-specific base score override.
        if (credit.weaponData != null && credit.weaponData.scoreOnKillOverride > 0)
        {
            baseScore = credit.weaponData.scoreOnKillOverride;
        }

        // Optional weapon-specific score multiplier; 1 leaves the base score unchanged.
        if (credit.weaponData != null)
        {
            float safeMultiplier = Mathf.Max(0f, credit.weaponData.scoreMultiplier);
            baseScore = Mathf.RoundToInt(baseScore * safeMultiplier);
        }

        return baseScore;
    }

    /// <summary>
    /// Updates the combo countdown.
    /// </summary>
    private void UpdateComboTimer()
    {
        if (comboCount <= 0)
            return;

        if (comboTimer <= 0f)
            return;

        comboTimer -= Time.deltaTime;

        if (comboTimer <= 0f)
        {
            comboTimer = 0f;
            comboCount = 0;
        }
    }

    /// <summary>
    /// Saves score, kill count, score breakdown and combo state at the floor checkpoint.
    /// Active run time is not checkpointed and continues accumulating across attempts.
    /// </summary>
    public void SaveCheckpoint()
    {
        checkpointScore = runScore;
        checkpointTotalKills = totalKills;

        // Store the kill and combo score breakdown.
        checkpointKillScore = totalKillScore;
        checkpointComboBonusScore = totalComboBonusScore;

        // Store the active combo count and remaining time.
        checkpointComboCount = comboCount;
        checkpointComboTimer = comboTimer;

        // Clear old damage credits because enemies from the previous floor
        // should not matter after changing floors.
        lastDamageByVictim.Clear();

        RefreshLiveUI();
    }

    /// <summary>
    /// Restores score, kill count, score breakdown and combo state from the checkpoint.
    /// Active run time is not restored.
    /// </summary>
    public static void RestoreToCheckpoint()
    {
        runScore = checkpointScore;
        totalKills = checkpointTotalKills;

        // Restore the kill and combo score breakdown.
        totalKillScore = checkpointKillScore;
        totalComboBonusScore = checkpointComboBonusScore;

        // Restore the checkpoint combo count and remaining time.
        comboCount = checkpointComboCount;
        comboTimer = checkpointComboTimer;

        runFinished = false;
        finalTimeBonus = 0;

        lastDamageByVictim.Clear();

        if (I != null)
            I.RefreshLiveUI();
    }

    /// <summary>
    /// Finishes the run and adds the time bonus once.
    /// Call this when the player reaches the final car/exit.
    /// </summary>
    public void FinishRun()
    {
        if (runFinished)
            return;

        runFinished = true;

        comboCount = 0;
        comboTimer = 0f;

        finalTimeBonus = CalculateTimeBonus();
        runScore += finalTimeBonus;

        RefreshLiveUI();
    }

    /// <summary>
    /// Calculates bonus points for finishing under the target time.
    /// </summary>
    private int CalculateTimeBonus()
    {
        float secondsUnderTarget = targetClearTimeSeconds - activeRunTime;

        if (secondsUnderTarget <= 0f)
            return 0;

        return Mathf.RoundToInt(secondsUnderTarget * timeBonusPerSecondUnderTarget);
    }

    /// <summary>
    /// Returns the ending-screen score breakdown, including kill score, combo score, elapsed
    /// time, time bonus, final score and rank.
    /// </summary>
    public string GetFinalScoreSummary()
    {
        return
            $"KILL SCORE: {totalKillScore}\n" +
            $"COMBO BONUS: +{totalComboBonusScore}\n" +
            $"TIME: {FormatTime(activeRunTime)}\n" +
            $"TIME BONUS: +{finalTimeBonus}\n" +
            $"FINAL SCORE: {runScore}\n" +
            $"RANK: {GetRank()}";
    }

    /// <summary>
    /// Determines the final rank using configured score thresholds.
    /// </summary>
    private string GetRank()
    {
        if (runScore >= sRankScore) return "S";
        if (runScore >= aRankScore) return "A";
        if (runScore >= bRankScore) return "B";
        if (runScore >= cRankScore) return "C";
        return "D";
    }

    /// <summary>
    /// Resets all score and timer state for a new run.
    /// </summary>
    public static void ResetRunScore()
    {
        runInitialized = true;

        runScore = 0;
        checkpointScore = 0;

        totalKillScore = 0;
        checkpointKillScore = 0;

        totalComboBonusScore = 0;
        checkpointComboBonusScore = 0;

        totalKills = 0;
        checkpointTotalKills = 0;

        activeRunTime = 0f;

        comboCount = 0;
        comboTimer = 0f;

        checkpointComboCount = 0;
        checkpointComboTimer = 0f;

        runFinished = false;
        finalTimeBonus = 0;

        lastDamageByVictim.Clear();

        if (I != null)
            I.RefreshLiveUI();
    }

    /// <summary>
    /// Updates optional live TMP text.
    /// </summary>
    private void RefreshLiveUI()
    {
        if (scoreText != null)
            scoreText.text = $"SCORE: {runScore}";

        if (comboText != null)
        {
            if (comboCount > 1 && comboTimer > 0f)
                comboText.text = $"x{comboCount} COMBO";
            else
                comboText.text = "";
        }

        if (timerText != null)
            timerText.text = FormatTime(activeRunTime);
    }

    /// <summary>
    /// Formats seconds as MM:SS.
    /// </summary>
    private string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int minutes = totalSeconds / 60;
        int remainingSeconds = totalSeconds % 60;

        return $"{minutes:00}:{remainingSeconds:00}";
    }
}