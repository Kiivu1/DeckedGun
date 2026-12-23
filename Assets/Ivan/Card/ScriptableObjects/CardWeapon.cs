using UnityEngine;
using System.Collections;

public enum WeaponType
{
    Gunny,     //1 DMG
    Gun,        //3 DMG
    Revolver,   //5 DMG
    Shotgun,    //15 DMG repartido entre los perdigones
    Cannon,     //20 DMG
    Boomerang  //5 DMG, atraviesa enemigos
}

// Tipo de munición. Las armas con el mismo tipo comparten las balas de reserva
// (por ejemplo, todas las escopetas gastan cartuchos)
public enum TipoMunicion
{
    Pistola,
    Gun,
    Revolver,
    Cartuchos,
    Cannonball,
    Boomerang
}

[CreateAssetMenu(fileName = "CardWeapon", menuName = "Cards/Item/Weapon")]
public class CardWeapon : CardItem
{
    public int cardAmmoBase;        //The BaseAmmo
    public GameObject bulletPrefab; //thing to shoot

    public float damage = 10f;      //damage of each bullet (en la escopeta es el daño total del disparo, repartido entre los perdigones)

    [Header("Starting Ammo")]
    [Tooltip("Reserve ammo granted when acquiring this weapon. -1 uses the default reserve calculation.")]
    [Min(-1)]
    public int initialReserveAmmo = -1; // Ammo granted when acquiring this weapon. -1 uses the default reserve calculation.

    [Header("Recarga")]
    [Min(1)] public int tamanoCargador = 10;     // Balas que caben en el cargador
    [Min(0f)] public float tiempoRecarga = 1.2f; // Segundos que tarda en recargar (tecla R). Si recarga de 1 en 1, es lo que tarda cada bala
    public bool recargaUnoAUno = false;          // Mete las balas de una en una, como una escopeta
    public TipoMunicion tipoMunicion = TipoMunicion.Pistola; // Qué balas de reserva gasta al recargar
    public bool municionInfinita = false;        // Si está activado, recarga sin gastar balas de reserva

    [Header("Weapon Type")]
    public WeaponType weaponType = WeaponType.Gunny;

    [Header("Projectiles")]
    //Num of projectiles
    [Min(1)]
    public int projectilesPerShot = 1;

     // Spread applied to every shot, including the first one.
    [Range(0f, 15f)]
    public float baseSpreadAngle = 0f;

    [Header("Rapid Fire Spread")]
    [Range(0f, 15f)]
    public float spreadAngle = 0f;

    [Header("Sound")]
    // Optional. If empty, the default shot for its weapon type is used (Resources/AudioConfig)
    public SoundData shootSound;
}
