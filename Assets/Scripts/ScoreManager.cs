using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The type of player kill used for scoring.
/// 
/// This is separate from WeaponType because the scoring system should only care
/// about how the enemy died, not every gameplay detail of the weapon.
/// </summary>
public enum ScoreKillMethod
{
    Unknown,
    Ranged,
    Melee
}

/// <summary>
/// Tracks the player's score for the current run.
/// 
/// Features:
/// - Melee kills are worth more than ranged kills.
/// - Fast kills build a combo.
/// - Faster level completion gives a time bonus.
/// - Score survives scene reloads after death.
/// - Score restores to the last floor checkpoint when the player dies.
/// - Final score can be shown on the ending screen.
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

    [Tooltip("Default score for killing a normal enemy with a melee weapon. Keep this higher than ranged kills.")]
    [SerializeField] private int meleeKillScore = 1000;

    [Tooltip("Score for killing a boss.")]
    [SerializeField] private int bossKillScore = 5000;

    [Header("Combo")]
    [Tooltip("How many seconds the player has after a kill to continue the combo.")]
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
    /// Stores information about the last player damage that hit a specific enemy.
    /// 
    /// Key:
    /// - victim GameObject instance ID
    /// 
    /// Value:
    /// - how the victim was damaged
    /// - which weapon caused the damage
    /// - when it happened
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

    // Static run state survives scene reloads.
    // This matters because your death restart reloads the gameplay scene.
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

    // Saved combo state when reaching a floor checkpoint.
    // Example: if the player enters Floor 2 with x7 combo and 5 seconds left,
    // dying on Floor 2 restores x7 combo with 5 seconds left.
    private static int checkpointComboCount;
    private static float checkpointComboTimer;

    private static bool runFinished;
    private static int finalTimeBonus;

    private static readonly Dictionary<int, DamageCredit> lastDamageByVictim =
        new Dictionary<int, DamageCredit>();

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

            // Combo should only drain during real gameplay too.
            // This prevents the combo from ticking down while dead,
            // paused, or watching dialogue.
            UpdateComboTimer();
        }

        RefreshLiveUI();
    }

    /// <summary>
    /// Returns true only when the player is actively playing.
    /// This prevents pause, death, ending screens, and dialogue cutscenes
    /// from making the final time worse.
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
    /// Registers that a specific enemy/boss was damaged by something.
    /// 
    /// This does NOT award score yet.
    /// Score is awarded later when that enemy actually dies.
    /// 
    /// This is important for bosses because they can take many hits.
    /// Only the final lethal hit should decide whether the kill was melee/ranged.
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

        int victimId = victimRoot.GetInstanceID();

        lastDamageByVictim[victimId] = new DamageCredit(
            sourceFaction,
            killMethod,
            weaponData,
            Time.unscaledTime
        );
    }

    /// <summary>
    /// Awards score for a killed enemy/boss.
    /// 
    /// Enemy.Die() and BossCharger.Die() should call this.
    /// </summary>
    public void RegisterKill(GameObject victimRoot, bool isBoss)
    {
        if (victimRoot == null)
            return;

        if (runFinished)
            return;

        // Do not award late kills after the player died.
        // This keeps trade-kill deaths from farming score.
        if (GameManager.I != null && GameManager.I.PlayerDead)
            return;

        int victimId = victimRoot.GetInstanceID();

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

        // Optional per-weapon override.
        // Example:
        // - Knife: 1200
        // - Baseball bat: 1000
        // - Shotgun: 600
        if (credit.weaponData != null && credit.weaponData.scoreOnKillOverride > 0)
        {
            baseScore = credit.weaponData.scoreOnKillOverride;
        }

        // Optional per-weapon multiplier.
        // Keep this at 1 on most weapons.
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
    /// Saves the score checkpoint when entering a new floor.
    /// 
    /// This saves:
    /// - score
    /// - kill count
    /// - kill score breakdown
    /// - combo bonus breakdown
    /// - current combo count
    /// - current combo remaining time
    /// 
    /// This does NOT save activeRunTime because the timer should continue
    /// for the whole level, even after death.
    /// </summary>
    public void SaveCheckpoint()
    {
        checkpointScore = runScore;
        checkpointTotalKills = totalKills;

        // If you added these from the score breakdown step, keep them.
        checkpointKillScore = totalKillScore;
        checkpointComboBonusScore = totalComboBonusScore;

        // This is the new important part.
        // Store the combo exactly as it was when the player entered the floor.
        checkpointComboCount = comboCount;
        checkpointComboTimer = comboTimer;

        // Clear old damage credits because enemies from the previous floor
        // should not matter after changing floors.
        lastDamageByVictim.Clear();

        RefreshLiveUI();
    }

    /// <summary>
    /// Restores score and combo to the latest floor checkpoint after death.
    /// 
    /// This restores:
    /// - score
    /// - kill count
    /// - score breakdown
    /// - combo count
    /// - combo remaining time
    /// 
    /// This does NOT restore activeRunTime because the timer should keep
    /// counting the whole level attempt.
    /// </summary>
    public static void RestoreToCheckpoint()
    {
        runScore = checkpointScore;
        totalKills = checkpointTotalKills;

        // If you added these from the score breakdown step, keep them.
        totalKillScore = checkpointKillScore;
        totalComboBonusScore = checkpointComboBonusScore;

        // This is the new important part.
        // Restore the combo from when the player entered the floor.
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
    /// Text used by GameManager's ending screen.
    /// Shows the final score breakdown in the order you want:
    /// kill score, combo score, time, time bonus, final score, rank.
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
    /// Simple rank calculation based on final score.
    /// Tune the thresholds in the Inspector.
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
    /// Resets the whole score run.
    /// Call this from the main menu when starting a new run,
    /// and from Restart Level From Beginning.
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