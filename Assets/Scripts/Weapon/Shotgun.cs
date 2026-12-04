using UnityEngine;

public class Shotgun : Weapon
{
    public override WeaponType Type => WeaponType.Shotgun;

    protected override float GetProjectileDamage(CardWeapon weaponData, int projectileCount)
    {
        // Calculate the damage for each projectile based on the total damage and the number of projectiles
        return weaponData.damage / projectileCount;
    }
}
