using System.Collections;
using UnityEngine;

/// <summary>
/// Controls which floor is currently active.
/// 
/// This version remembers:
/// - which floor the player should restart on
/// - which floors have already been cleared
/// - what weapon/ammo the player had when reaching the floor checkpoint
/// 
/// The progress is temporary. It survives scene reloads,
/// but it resets when the game is closed or when a new run starts from the main menu.
/// </summary>
public class FloorManager : MonoBehaviour
{
    public static FloorManager I { get; private set; }

    [System.Serializable]
    public class Floor
    {
        [Tooltip("Readable name for this floor. Used mostly for debugging.")]
        public string floorName;

        [Tooltip("The root GameObject for this floor. Put tilemaps, enemies, pickups, props, and transitions under this.")]
        public GameObject floorRoot;

        [Tooltip("Fallback spawn point used if no matching named spawn point is found.")]
        public Transform fallbackSpawnPoint;
    }

    [Header("Floors")]
    [SerializeField] private Floor[] floors;

    [Header("Player")]
    [SerializeField] private Transform player;

    [Header("Starting Floor")]
    [SerializeField] private int startingFloorIndex = 0;

    [Tooltip("Spawn ID used when the level first starts. For example: StreetStart.")]
    [SerializeField] private string startingSpawnId = "StreetStart";

    [Header("Transition Rules")]
    [SerializeField] private float transitionCooldown = 0.5f;

    private int currentFloorIndex = -1;
    private string currentSpawnId = "";
    private float nextAllowedTransitionTime;

    public int CurrentFloorIndex => currentFloorIndex;

    /// <summary>
    /// Returns the root transform of the currently active floor.
    /// 
    /// Dropped weapons and blood decals use this so they belong to the floor
    /// where they were created.
    /// 
    /// Example:
    /// If the player is currently on Floor_01, this returns Floor_01.transform.
    /// </summary>
    public Transform CurrentFloorRoot
    {
        get
        {
            if (floors == null)
                return null;

            if (currentFloorIndex < 0 || currentFloorIndex >= floors.Length)
                return null;

            if (floors[currentFloorIndex] == null || floors[currentFloorIndex].floorRoot == null)
                return null;

            return floors[currentFloorIndex].floorRoot.transform;
        }
    }

    // Static run progress.
    // This survives SceneManager.LoadScene during the same play session.
    static bool runProgressStarted = false;
    static int savedRestartFloorIndex = 0;
    static string savedRestartSpawnId = "";
    static bool[] clearedFloors;

    void Awake()
    {
        if (I != null && I != this)
        {
            Destroy(gameObject);
            return;
        }

        I = this;

        EnsureClearedFloorsArray();

        if (player == null)
        {
            PlayerController playerController = FindFirstObjectByType<PlayerController>();

            if (playerController != null)
                player = playerController.transform;
        }

        // Start with every floor disabled.
        // Start() will enable the correct floor.
        if (floors != null)
        {
            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null && floors[i].floorRoot != null)
                    floors[i].floorRoot.SetActive(false);
            }
        }
    }

    void Start()
    {
        if (floors == null || floors.Length == 0)
        {
            Debug.LogWarning("FloorManager: No floors assigned.");
            return;
        }

        if (!runProgressStarted)
        {
            runProgressStarted = true;
            savedRestartFloorIndex = startingFloorIndex;
            savedRestartSpawnId = startingSpawnId;
        }

        savedRestartFloorIndex = Mathf.Clamp(savedRestartFloorIndex, 0, floors.Length - 1);

        // Scene reload cleanup only.
        // Do this once at startup so cleared floors stay cleared after death/restart.
        ApplyClearedFloorsAfterSceneLoad();

        EnterFloorInternal(savedRestartFloorIndex, savedRestartSpawnId, true, false);

        StartCoroutine(RestoreOrCaptureLoadoutAfterSceneStart());
    }

    IEnumerator RestoreOrCaptureLoadoutAfterSceneStart()
    {
        yield return null;

        WeaponHolder holder = GetPlayerWeaponHolder();

        if (holder == null)
            yield break;

        if (RunCheckpoint.HasSavedLoadout)
        {
            // Death/restart case:
            // restore the weapon/ammo from the current floor checkpoint.
            RunCheckpoint.RestoreLoadout(holder);
        }
        else
        {
            // Fresh run case:
            // save whatever the player starts with.
            RunCheckpoint.SaveLoadout(holder);
        }
    }

    public void EnterFloor(int floorIndex)
    {
        EnterFloor(floorIndex, "");
    }

    public void EnterFloor(int floorIndex, string spawnId)
    {
        // Normal floor transitions should save a checkpoint loadout.
        EnterFloorInternal(floorIndex, spawnId, false, true);
    }

    void EnterFloorInternal(int floorIndex, string spawnId, bool ignoreCooldown, bool saveLoadoutCheckpoint)
    {
        if (!ignoreCooldown && Time.unscaledTime < nextAllowedTransitionTime)
            return;

        nextAllowedTransitionTime = Time.unscaledTime + transitionCooldown;

        if (floors == null || floorIndex < 0 || floorIndex >= floors.Length)
        {
            Debug.LogWarning($"FloorManager: Floor index {floorIndex} is out of range.");
            return;
        }

        Floor targetFloor = floors[floorIndex];

        if (targetFloor == null || targetFloor.floorRoot == null)
        {
            Debug.LogWarning($"FloorManager: Floor {floorIndex} is missing a floor root.");
            return;
        }

        // If the player is leaving a cleared floor, remember that it is cleared.
        if (currentFloorIndex >= 0 &&
            currentFloorIndex < floors.Length &&
            currentFloorIndex != floorIndex &&
            GameManager.I != null &&
            GameManager.I.CurrentFloorCleared)
        {
            MarkFloorCleared(currentFloorIndex);
        }

        // Disable the old floor.
        if (currentFloorIndex >= 0 && currentFloorIndex < floors.Length)
        {
            Floor oldFloor = floors[currentFloorIndex];

            if (oldFloor != null && oldFloor.floorRoot != null)
                oldFloor.floorRoot.SetActive(false);
        }

        // Enable the new floor.
        targetFloor.floorRoot.SetActive(true);

        currentFloorIndex = floorIndex;
        currentSpawnId = spawnId;

        Transform chosenSpawn = FindSpawnPoint(targetFloor, spawnId);

        if (player != null && chosenSpawn != null)
        {
            player.position = chosenSpawn.position;
            player.rotation = chosenSpawn.rotation;

            Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();

            if (playerRb != null)
            {
                playerRb.linearVelocity = Vector2.zero;
                playerRb.angularVelocity = 0f;
            }
        }
        else
        {
            Debug.LogWarning($"FloorManager: Could not move player. Missing player or spawn point on {targetFloor.floorName}.");
        }

        SaveCurrentFloorForRestart(saveLoadoutCheckpoint);

        if (GameManager.I != null)
        {
            GameManager.I.RecountEnemiesUnder(targetFloor.floorRoot.transform);
        }

        Debug.Log($"Entered floor: {targetFloor.floorName}, Spawn ID: {spawnId}");
    }

    /// <summary>
    /// Saves which floor/spawn the player should restart at.
    /// 
    /// saveLoadout should be true when the player reaches a real checkpoint,
    /// like entering Floor 2.
    /// 
    /// saveLoadout should be false when restarting after death,
    /// because PlayerHealth drops the weapon on death and we do not want
    /// to overwrite the checkpoint with "no weapon."
    /// </summary>
    public void SaveCurrentFloorForRestart(bool saveLoadout = true)
    {
        if (currentFloorIndex < 0)
            return;

        runProgressStarted = true;
        savedRestartFloorIndex = currentFloorIndex;
        savedRestartSpawnId = currentSpawnId;

        if (saveLoadout)
        {
            WeaponHolder holder = GetPlayerWeaponHolder();
            RunCheckpoint.SaveLoadout(holder);

            // Save score/time at the same moment as the weapon checkpoint.
            // If the player dies on the next floor, score restores to this point.
            ScoreManager.I?.SaveCheckpoint();
        }
    }

    public void MarkCurrentFloorCleared()
    {
        MarkFloorCleared(currentFloorIndex);
    }

    public void MarkFloorCleared(int floorIndex)
    {
        EnsureClearedFloorsArray();

        if (clearedFloors == null)
            return;

        if (floorIndex < 0 || floorIndex >= clearedFloors.Length)
            return;

        clearedFloors[floorIndex] = true;
    }

    public bool IsFloorCleared(int floorIndex)
    {
        EnsureClearedFloorsArray();

        if (clearedFloors == null)
            return false;

        if (floorIndex < 0 || floorIndex >= clearedFloors.Length)
            return false;

        return clearedFloors[floorIndex];
    }

    /// <summary>
    /// Removes only living enemies from a floor that was already cleared.
    ///
    /// Important:
    /// Dead enemies are skipped so their corpse sprites can remain on the floor.
    /// This lets the player return to Floor 1 later and still see the bodies.
    /// </summary>
    void RemoveLivingEnemiesFromFloor(Floor floor)
    {
        if (floor == null || floor.floorRoot == null)
            return;

        Enemy[] enemies = floor.floorRoot.GetComponentsInChildren<Enemy>(true);

        foreach (Enemy enemy in enemies)
        {
            if (enemy == null)
                continue;

            // Keep dead bodies.
            // The corpse sprite is still attached to the Enemy GameObject,
            // so destroying this object destroys the body too.
            if (enemy.IsDead)
                continue;

            // Only remove enemies that are still alive.
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }

        BossCharger[] bosses = floor.floorRoot.GetComponentsInChildren<BossCharger>(true);

        foreach (BossCharger boss in bosses)
        {
            if (boss == null)
                continue;

            // Keep dead boss corpses.
            if (boss.IsDead)
                continue;

            // Remove living bosses from already-cleared floors.
            boss.gameObject.SetActive(false);
            Destroy(boss.gameObject);
        }
    }

    /// <summary>
    /// After a scene reload, runtime-spawned corpses/blood/dropped weapons are gone
    /// because Unity recreated the scene from scratch.
    ///
    /// However, clearedFloors is static and survives the reload.
    /// So this removes living enemies from floors that were already cleared,
    /// preventing old cleared floors from becoming dangerous again after death/restart.
    ///
    /// Important:
    /// This should only run once during scene startup, NOT every time the player
    /// walks back and forth between floors.
    /// </summary>
    void ApplyClearedFloorsAfterSceneLoad()
    {
        if (floors == null)
            return;

        for (int i = 0; i < floors.Length; i++)
        {
            if (IsFloorCleared(i))
            {
                RemoveLivingEnemiesFromFloor(floors[i]);
            }
        }
    }

    Transform FindSpawnPoint(Floor floor, string spawnId)
    {
        if (floor == null || floor.floorRoot == null)
            return null;

        if (!string.IsNullOrWhiteSpace(spawnId))
        {
            FloorSpawnPoint[] spawnPoints = floor.floorRoot.GetComponentsInChildren<FloorSpawnPoint>(true);

            foreach (FloorSpawnPoint spawnPoint in spawnPoints)
            {
                if (spawnPoint == null)
                    continue;

                if (spawnPoint.SpawnId == spawnId)
                    return spawnPoint.transform;
            }

            Debug.LogWarning($"FloorManager: No spawn point with ID '{spawnId}' found on {floor.floorName}. Using fallback spawn.");
        }

        return floor.fallbackSpawnPoint;
    }

    WeaponHolder GetPlayerWeaponHolder()
    {
        if (player == null)
            return null;

        return player.GetComponent<WeaponHolder>();
    }

    void EnsureClearedFloorsArray()
    {
        if (floors == null)
            return;

        if (clearedFloors != null && clearedFloors.Length == floors.Length)
            return;

        bool[] resized = new bool[floors.Length];

        if (clearedFloors != null)
        {
            int copyCount = Mathf.Min(clearedFloors.Length, resized.Length);

            for (int i = 0; i < copyCount; i++)
                resized[i] = clearedFloors[i];
        }

        clearedFloors = resized;
    }

    public static void ResetRunProgress()
    {
        runProgressStarted = false;
        savedRestartFloorIndex = 0;
        savedRestartSpawnId = "";
        clearedFloors = null;

        // Also clear the saved weapon/ammo checkpoint.
        RunCheckpoint.ResetRun();
    }

    /// <summary>
    /// Runtime parent for things that should remain on the current floor after combat:
    /// - dead enemy corpses
    /// - blood decals
    /// - dropped weapons
    ///
    /// This object is created as a child of the active floor root.
    /// That means when Floor_01 is hidden, its aftermath hides too.
    /// When Floor_01 is shown again, its aftermath returns.
    /// </summary>
    public Transform CurrentFloorAftermathRoot
    {
        get
        {
            Transform floorRoot = CurrentFloorRoot;

            if (floorRoot == null)
                return null;

            Transform existingAftermathRoot = floorRoot.Find("Aftermath");

            if (existingAftermathRoot != null)
                return existingAftermathRoot;

            GameObject aftermathRoot = new GameObject("Aftermath");

            // false means it keeps clean local position/rotation/scale under the floor.
            aftermathRoot.transform.SetParent(floorRoot, false);

            return aftermathRoot.transform;
        }
    }
}