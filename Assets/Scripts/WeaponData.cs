using UnityEngine;

public enum WeaponType
{
    Ranged,
    Melee
}

public enum WeaponSlot
{
    None = 0,
    Slot1 = 1,
    Slot2 = 2,
    Slot3 = 3
}

/// <summary>
/// Controls what full-body character pose should be used while holding a weapon.
///
/// This is different from WeaponType.
/// 
/// WeaponType controls gameplay:
/// - Ranged
/// - Melee
///
/// CharacterWeaponStance controls visuals:
/// - Pistol pose
/// - Shotgun pose
/// - Baseball bat pose
/// - etc.
/// </summary>
public enum CharacterWeaponStance
{
    Unarmed = 0,

    Pistol = 1,
    Shotgun = 2,
    SMG = 3,

    BaseballBat = 10,
    LeadPipe = 11,
    Machete = 12,
    Switchblade = 13,
    Sword = 14
}

[CreateAssetMenu(fileName = "WeaponData", menuName = "Paint the Ceiling/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("General")]
    public string weaponName = "New Weapon";
    public WeaponType weaponType = WeaponType.Ranged;
    public WeaponSlot weaponSlot = WeaponSlot.Slot1;

    [Tooltip("Sprite shown when the weapon is lying on the floor as a pickup.")]
    public Sprite worldSprite;

    [Tooltip(
        "Old hovering held weapon sprite. " +
        "For your new full-body weapon poses, this should usually be empty."
    )]
    public Sprite heldSprite;

    [Header("Held Visuals")]
    [Tooltip("Old-style local offset for separate hovering weapon sprites.")]
    public Vector3 heldLocalPosition = Vector3.zero;

    [Tooltip("Old-style local rotation for separate hovering weapon sprites.")]
    public Vector3 heldLocalRotation = Vector3.zero;

    [Tooltip("Old-style local scale for separate hovering weapon sprites.")]
    public Vector3 heldLocalScale = Vector3.one;

    [Header("Character Visuals")]
    [Tooltip(
        "Which full-body character pose the Animator should use while this weapon is equipped."
    )]
    public CharacterWeaponStance characterStance = CharacterWeaponStance.Unarmed;

    [Tooltip(
        "Turn this OFF for your new system where the weapon is drawn directly into the character sprite. " +
        "Turn it ON only if you still want an old separate hovering held weapon sprite."
    )]
    public bool showSeparateHeldWeaponSprite = false;

    [Header("Attack Visuals")]
    [Tooltip(
    "How long the torso swing animation should stay visible. " +
    "This only affects visuals. Damage is still handled by MeleeWeapon."
    )]
    public float attackAnimationDuration = 0.12f;

    [Header("Audio")]
    [Tooltip("Sound played when this weapon attacks. For ranged weapons, this is the gunshot. For melee weapons, this is the swing.")]
    public AudioClip attackSound;

    [Tooltip("Optional sound played when this weapon hits an enemy.")]
    public AudioClip hitSound;

    [Tooltip("Optional sound played when the player tries to fire an empty ranged weapon.")]
    public AudioClip emptySound;

    [Tooltip("Optional sound played when this weapon is picked up.")]
    public AudioClip pickupSound;

    [Tooltip("Optional sound played when this weapon is dropped.")]
    public AudioClip dropSound;

    [Header("Ranged")]
    public GameObject bulletPrefab;
    public float fireRate = 4f;
    public int damage = 1;
    public float bulletSpeed = 25f;
    public float spreadAngle = 0f;
    public int pelletCount = 1;
    public bool automatic = false;
    public float muzzleFlashOffset = 0.35f;
    public GameObject muzzleFlashPrefab;
    public int maxAmmo = 0;

    [Header("Melee")]
    public int meleeDamage = 1;
    public float meleeRange = 1.2f;
    public float meleeRadius = 0.45f;
    public float meleeCooldown = 0.2f;
    public LayerMask meleeHitMask;

    [Header("Scoring")]
    [Tooltip(
    "Optional. If greater than 0, this weapon uses this score instead of the default melee/ranged kill score. " +
    "Leave at 0 to use the ScoreManager defaults."
)]
    public int scoreOnKillOverride = 0;

    [Tooltip(
        "Optional multiplier applied after the base/override score. " +
        "Use 1 for normal weapons. Example: 1.25 makes this weapon worth 25% more."
    )]
    public float scoreMultiplier = 1f;

    [Header("AI")]
    public int aiPriority = 0;
}