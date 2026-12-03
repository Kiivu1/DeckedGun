using System.Collections;
using UnityEngine;

public class BulletBasicDebug : BulletParent
{
    [Header("Movement")]
    [SerializeField] private float speed = 10f;

    void Start()
    {
        // Start the timer to delete the bullet automatically
        StartCoroutine(DeleteBulletRoutine());
    }

    protected override void Update()
    {
        MoveBullet();
    }

    protected override void MoveBullet()
    {
        // Moves the bullet forward relative to its rotation
        transform.Translate(Vector3.forward * speed * Time.deltaTime);
    }

    protected override IEnumerator DeleteBulletRoutine()
    {
        yield return new WaitForSeconds(lifeTime);
        Destroy(gameObject);
    }
}