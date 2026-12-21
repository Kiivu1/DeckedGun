using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InventoryCard inventory;
    [SerializeField] private Camera playerCamera;

    [Header("Avalible Weapons")]
    [SerializeField] private Weapon[] weapons;

    [Header("Shooting")]
    [SerializeField, Min(0f)] private float shotInterval = 0.2f;
    [SerializeField, Min(1f)] private float aimDistance = 100f;
    [SerializeField] private LayerMask aimMask = ~0;

    [Header("Spread")]
    // Maximum time between shots to consider them part of a rapid sequence.
    [SerializeField, Min(0f)] private float rapidShotWindow = 0.4f;

    // Spread added by each consecutive rapid shot, in degrees.
    [SerializeField, Min(0f)] private float spreadPerShot = 0.5f;

    private float nextShotTime;
    
    // Track the selected card instance, including duplicate weapon cards.
    private CardInst previousCard;

    // Finds the weapon component that matches the selected card's weapon type.
    private Weapon GetWeaponComponent(WeaponType weaponType)
    {
        if(weapons == null) return null;
        
        foreach (Weapon weapon in weapons)
        {
            // Skip empty entries and return the matching component.
            if (weapon != null && weapon.Type == weaponType)
                return weapon;
        }
        // No component is registered for this weapon type.
        return null;
    }

    void Update()
    {
        // Keep the visible model synchronized with the selected weapon.
        UpdateWeaponModel();

        // Con un menú abierto (tienda, ajustes) el jugador está bloqueado y no dispara.
        if (inventory == null || !inventory.isActiveAndEnabled || GameInput.PlayerBlocked || Time.timeScale == 0f)
            return;

        // Controles en Assets/InputSystem_Actions.inputactions (acción Player/Attack)
        if (GameInput.Attack.WasPressedThisFrame())
            TryShoot();
    }

    private void UpdateWeaponModel()
    {
        // Find the component associated with the selected card.
        CardWeapon weaponData = inventory != null ? inventory.GetCurrentWeapon() : null;

        Weapon selectedWeapon = weaponData != null ? GetWeapon(weaponData.weaponType) : null;

        CardInst currentCard = inventory != null ? inventory.GetCurrentCard() : null;

        if (currentCard != previousCard)
        {
            // Reset the spread when switching to a different card.
            if (selectedWeapon != null)
                selectedWeapon.ResetSpread();

            previousCard = currentCard;
        }

        if (weapons == null) return;

        // Show only the selected weapon's model.
        foreach (Weapon weapon in weapons)
        {
            if (weapon != null)
            {
                weapon.SetVisible(weapon == selectedWeapon);
            }
        }
    }

    // Finds the component that matches the selected weapon type.
    private Weapon GetWeapon(WeaponType weaponType)
    {
        if (weapons == null) return null;

        foreach (Weapon weapon in weapons)
        {
            if (weapon != null && weapon.Type == weaponType)
            {
                return weapon;
            }
        }

        // No matching weapon component was assigned.
        return null;
    }

   void TryShoot()
    {
        // Prevent firing before the cooldown has finished.
        if (Time.time < nextShotTime) return;

        // Try to reload if the current weapon cannot fire.
        if (!inventory.PuedeDisparar())
        {
            inventory.Recargar();
            return;
        }

        // Store the card that is shooting the projectile.
        CardInst firingCard = inventory.GetCurrentCard();

        // Check if the card and its weapon exist.
        if (firingCard == null || firingCard.weapon == null) return;

        // Get the weapon data from the selected card.
        CardWeapon weaponData = firingCard.weapon;

        Weapon selectedWeapon = GetWeapon(weaponData.weaponType);

        if (selectedWeapon == null)
        {
            Debug.LogWarning(
                "No weapon component assigned for type: " + weaponData.weaponType,
                this
            );
            return;
        }

        // Let the weapon handle aiming, spread, projectiles and damage.
        bool shotFired = selectedWeapon.Shoot(
            weaponData,
            playerCamera,
            inventory.transform,
            aimDistance,
            aimMask,
            rapidShotWindow,
            spreadPerShot,
            firingCard
        );

        // Failed shots must not consume ammo or start the cooldown.
        if (!shotFired) return;

        // Play one sound per shot, regardless of the projectile count.
        AudioManager.Play(weaponData.shootSound != null
            ? weaponData.shootSound
            : AudioManager.Sounds.GetShot(weaponData.weaponType));

        inventory.ConsumeAmmo();
        nextShotTime = Time.time + shotInterval;
    }
}