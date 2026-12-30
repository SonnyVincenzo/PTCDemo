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
/// Defines the character's visual weapon stance independently of WeaponType, which determines
/// the weapon's gameplay behavior.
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

    [Tooltip("Optional standalone held-weapon sprite. Unused when the weapon is integrated into the character artwork.")]
    public Sprite heldSprite;

    [Header("Held Visuals")]
    [Tooltip("Local position offset for the standalone held-weapon sprite.")]
    public Vector3 heldLocalPosition = Vector3.zero;

    [Tooltip("Local rotation for the standalone held-weapon sprite.")]
    public Vector3 heldLocalRotation = Vector3.zero;

    [Tooltip("Local scale for the standalone held-weapon sprite.")]
    public Vector3 heldLocalScale = Vector3.one;

    [Header("Character Visuals")]
    [Tooltip("Character animation stance used while the weapon is equipped.")]
    public CharacterWeaponStance characterStance = CharacterWeaponStance.Unarmed;

    [Tooltip("Displays the standalone held-weapon sprite. Disabled when the weapon is integrated into the character artwork.")]
    public bool showSeparateHeldWeaponSprite = false;

    [Header("Attack Visuals")]
    [Tooltip("Duration of the torso attack animation. Affects visuals only; MeleeWeapon handles damage.")]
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
    [Tooltip("Optional kill-score override. Values greater than zero replace the default score; zero uses the ScoreManager defaults.")]
    public int scoreOnKillOverride = 0;

    [Tooltip("Multiplier applied to the base or override kill score. A value of 1 leaves the score unchanged.")]
    public float scoreMultiplier = 1f;

    [Header("AI")]
    public int aiPriority = 0;
}