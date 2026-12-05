using UnityEngine;

public class Gun : Weapon
{
    // Use the shared shooting behavior for Gun cards.
    public override WeaponType Type => WeaponType.Gun;
}   
