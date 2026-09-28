using System.Collections.Generic;

/// <summary>
/// Stores temporary cutscene state for the current run.
/// 
/// This is static, so it survives scene reloads after death.
/// That is exactly what we want:
/// - intro cutscene plays after starting from main menu
/// - boss cutscene plays once when reaching floor 4
/// - neither replay after dying and restarting
/// </summary>
public static class RunCutsceneState
{
    /// <summary>
    /// True when the next gameplay scene load should begin with the intro cutscene.
    /// </summary>
    public static bool ShouldPlayIntroCutscene { get; private set; }

    /// <summary>
    /// Stores cutscenes that have already played during this run.
    /// Example IDs:
    /// - IntroPhoneCall
    /// - Floor4BossIntro
    /// </summary>
    static HashSet<string> playedCutsceneIds = new HashSet<string>();

    /// <summary>
    /// Called by the main menu when starting a new run.
    /// </summary>
    public static void RequestIntroCutscene()
    {
        ShouldPlayIntroCutscene = true;
    }

    /// <summary>
    /// Used by the intro cutscene controller.
    /// Returns true only once.
    /// </summary>
    public static bool ConsumeIntroCutsceneRequest()
    {
        if (!ShouldPlayIntroCutscene)
            return false;

        ShouldPlayIntroCutscene = false;
        return true;
    }

    /// <summary>
    /// Checks if a named cutscene has already played this run.
    /// </summary>
    public static bool HasPlayedCutscene(string cutsceneId)
    {
        if (string.IsNullOrWhiteSpace(cutsceneId))
            return false;

        return playedCutsceneIds.Contains(cutsceneId);
    }

    /// <summary>
    /// Marks a named cutscene as played.
    /// </summary>
    public static void MarkCutscenePlayed(string cutsceneId)
    {
        if (string.IsNullOrWhiteSpace(cutsceneId))
            return;

        playedCutsceneIds.Add(cutsceneId);
    }

    /// <summary>
    /// Clears all cutscene progress.
    /// Call this when starting a new game from the main menu.
    /// </summary>
    public static void ResetRun()
    {
        ShouldPlayIntroCutscene = false;
        playedCutsceneIds.Clear();
    }
}