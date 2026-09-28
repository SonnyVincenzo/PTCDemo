using UnityEngine;
using TMPro;

public class AmmoUI : MonoBehaviour
{
    [SerializeField] TMP_Text ammoText;
    [SerializeField] WeaponHolder playerWeaponHolder;
    [SerializeField] string noAmmoText = "";

    void Awake()
    {
        if (playerWeaponHolder == null)
        {
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player != null)
                playerWeaponHolder = player.GetComponent<WeaponHolder>();
        }
    }

    void Update()
    {
        if (ammoText == null)
            return;

        if (playerWeaponHolder == null || !playerWeaponHolder.HasRangedWeaponEquipped)
        {
            ammoText.text = noAmmoText;
            return;
        }

        ammoText.text = $"{playerWeaponHolder.CurrentAmmo}/{playerWeaponHolder.MaxAmmo}";
    }
}