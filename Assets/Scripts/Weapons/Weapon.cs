using UnityEngine;

public abstract class Weapon : MonoBehaviour
{

    [SerializeField] protected Transform shootPoint;
    // Visual object shown while this weapon is selected.
    [SerializeField] private GameObject weaponModel;

    public abstract WeaponType Type {get; }

    private float lastShootTime = float.NegativeInfinity;
    private float currentSpread;
    private CardWeapon lastShotData;

    // Reference to the boomerang currently in the air.
    private Bullet_Boomerang activeBoomerang;

    protected virtual float GetProjectileDamage(CardWeapon weaponData, int projectileCount)
    {
        return weaponData.damage;
    }

    public void SetVisible(bool visible) 
    {
        if(weaponModel != null && weaponModel.activeSelf != visible)
            weaponModel.SetActive(visible);
    }

    public void ResetSpread()
    {
        lastShootTime = float.NegativeInfinity;
        currentSpread = 0f;
        lastShotData = null;
    }

    public virtual bool Shoot(
        CardWeapon weaponData,
        Camera playerCamera,
        Transform owner,
        float aimDistance,
        LayerMask aimMask,
        float rapidShotWindow,
        float spreadPerShot,
        CardInst firingCard )
    {

        if(weaponData == null || weaponData.bulletPrefab == null) return false;

        //Prevent shooting another boomerang while one is active.
        if (Type == WeaponType.Boomerang)
        {
            if (activeBoomerang != null)
                return false;
        }

        if(shootPoint == null){
            Debug.LogWarning("Shoot point is not assigned for weapon: " + gameObject.name, this);
            return false;
        }

        //Busca el impacto más cercano al centro de la pantalla. Si no encuentra ninguno, apunta a un punto situado a aimDistance.
        if (playerCamera == null)
        {
            Debug.LogWarning("No player camera assigned.", this);
            return false;
        }

        Ray aimRay = playerCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        Vector3 targetPoint = aimRay.GetPoint(aimDistance);
        float nearestDistance = aimDistance;

        RaycastHit[] hits = Physics.RaycastAll(
            aimRay,
            aimDistance,
            aimMask,
            QueryTriggerInteraction.Collide
        );

        foreach (RaycastHit hit in hits)
        {
            if (owner != null && hit.collider.transform.IsChildOf(owner))
                continue;

            if (hit.collider.GetComponentInParent<BulletParent>() != null)
                continue;

            if (hit.distance >= nearestDistance)
                continue;

            nearestDistance = hit.distance;
            targetPoint = hit.point;
        }

        Vector3 aimDirection = targetPoint - shootPoint.position;

        if (aimDirection.sqrMagnitude < 0.0001f ||
            Vector3.Dot(aimDirection, aimRay.direction) <= 0f)
        {
            aimDirection = aimRay.direction;
        }

        Quaternion aimRotation = Quaternion.LookRotation(aimDirection);

        // Update the current spread based on the time since the last shot
        bool isRapidShot = lastShotData == weaponData && Time.time - lastShootTime <= rapidShotWindow;

        float shotSpread = isRapidShot ? Mathf.Min(currentSpread + spreadPerShot, weaponData.spreadAngle) : 0f;

        float totalSpread = weaponData.baseSpreadAngle + shotSpread;

        float spreadRadius = Mathf.Tan(totalSpread * Mathf.Deg2Rad);
        
        // Calculate the number of projectiles to shoot based on the weapon data
        int projectileCount = Mathf.Max(1, weaponData.projectilesPerShot);

        float projectileDamage = GetProjectileDamage(weaponData, projectileCount);

        for(int i = 0;i < projectileCount; i++)
        {
      
            Vector2 spread = Random.insideUnitCircle * spreadRadius;

            Vector3 localDirection = new Vector3(spread.x, spread.y, 1f).normalized; 

            Vector3 worldDirection = aimRotation * localDirection;

            GameObject bulletObject  = Instantiate(
                weaponData.bulletPrefab,
                shootPoint.position,
                Quaternion.LookRotation(worldDirection, shootPoint.up)
            );

            BulletParent bulletParent = bulletObject.GetComponentInParent<BulletParent>();

            if(bulletParent != null)
            {
                bulletParent.Damage = projectileDamage;
                
                // Remember the active boomerang and its original card.
                if (bulletParent is Bullet_Boomerang boomerang)
                {
                    activeBoomerang = boomerang;
                    boomerang.Initialize(shootPoint, firingCard);
                }
            }
            else
            {
                Debug.LogWarning("The bullet prefab needs a component derived from BulletParent.", bulletObject);
            }
        }
 
        currentSpread = shotSpread;
        lastShootTime = Time.time;
        lastShotData = weaponData;

        return true;
    }
 
}
