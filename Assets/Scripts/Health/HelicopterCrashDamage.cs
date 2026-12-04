using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Collision damage + explosion for helicopters (player or enemy).
/// Put this on the same GameObject as the Rigidbody and the HealthComponent.
///
///  - Gentle touches (below minImpactSpeed)        -> nothing
///  - Medium hits (min..lethal)                    -> damage, scaled by impact speed
///  - Hard hits (lethalImpactSpeed and up)         -> explodes immediately
///  - Already wrecked (critical spin / dead) + any
///    decent hit (crashImpactSpeed)                -> explodes
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(HealthComponent))]
public class HelicopterCrashDamage : MonoBehaviour
{
    [Header("Impact Thresholds (m/s straight into the surface)")]
    [Tooltip("Below this speed nothing happens. Keep it above your normal landing speed (max descent speed is 10 by default).")]
    [SerializeField] private float minImpactSpeed = 12f;

    [Tooltip("At or above this speed the helicopter explodes instantly.")]
    [SerializeField] private float lethalImpactSpeed = 30f;

    [Header("Damage (fraction of max health, 0..1)")]
    [Tooltip("Damage taken by a hit right at minImpactSpeed.")]
    [Range(0f, 1f)] [SerializeField] private float damageAtMinSpeed = 0.1f;

    [Tooltip("Damage taken by a hit just under lethalImpactSpeed.")]
    [Range(0f, 1f)] [SerializeField] private float damageAtLethalSpeed = 0.9f;

    [Tooltip("Minimum seconds between two damaging hits (stops one landing counting several times).")]
    [SerializeField] private float damageCooldown = 0.4f;

    [Header("Crash (helicopter already wrecked)")]
    [Tooltip("When health is at or below this fraction, any hit of 'Crash Impact Speed' makes it explode. " +
             "0 = only when dead (player). For the enemy set it to the same value as its control loss threshold (0.2).")]
    [Range(0f, 1f)] [SerializeField] private float crashHealthFraction = 0f;

    [Tooltip("Impact speed that makes a wrecked helicopter explode.")]
    [SerializeField] private float crashImpactSpeed = 3f;

    [Header("Explosion")]
    [Tooltip("Spawned at the helicopter's position. Optional. Give it an auto-destroy so it cleans itself up.")]
    [SerializeField] private GameObject explosionPrefab;

    [Tooltip("Destroy this GameObject when it explodes. Turn off if you want to handle it yourself via OnExploded.")]
    [SerializeField] private bool destroyOnExplode = true;

    [Tooltip("Hook up extra effects here (camera shake, game over screen, sound...).")]
    public UnityEvent OnExploded;

    [Header("Filtering")]
    [Tooltip("Collisions with objects on these layers are ignored.")]
    [SerializeField] private LayerMask ignoredLayers;

    private HealthComponent health;
    private bool exploded;
    private float nextDamageTime;

    private void Awake()
    {
        health = GetComponent<HealthComponent>();
    }

    private void OnValidate()
    {
        minImpactSpeed = Mathf.Max(0f, minImpactSpeed);
        lethalImpactSpeed = Mathf.Max(minImpactSpeed + 0.01f, lethalImpactSpeed);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (exploded)
            return;

        if ((ignoredLayers.value & (1 << collision.gameObject.layer)) != 0)
            return;

        float impact = GetImpactSpeed(collision);

        float healthFraction = health.MaxHealth > 0f
            ? health.CurrentHealth / health.MaxHealth
            : 0f;

        // 1) Already wrecked (e.g. critical spin): hitting the ground or anything else blows it up.
        if (healthFraction <= crashHealthFraction && impact >= crashImpactSpeed)
        {
            Explode();
            return;
        }

        // 2) Hit hard enough to destroy it outright.
        if (impact >= lethalImpactSpeed)
        {
            Explode();
            return;
        }

        // 3) Medium hit: scaled damage.
        if (impact < minImpactSpeed || Time.time < nextDamageTime)
            return;

        float t = Mathf.InverseLerp(minImpactSpeed, lethalImpactSpeed, impact);
        float fraction = Mathf.Lerp(damageAtMinSpeed, damageAtLethalSpeed, t);

        DealDamage(fraction * health.MaxHealth);
        nextDamageTime = Time.time + damageCooldown;
    }

    /// <summary>Blows the helicopter up. Also callable from other scripts.</summary>
    public void Explode()
    {
        AudioManager.Instance.PlayOneShot(FMODEvents.Instance.Explosion_Destroyed,transform.position);
        if (exploded)
            return;

        exploded = true;

        // Make sure the health component registers the death (events, score, etc.).
        if (health.CurrentHealth > 0f)
            DealDamage(health.CurrentHealth);

        if (explosionPrefab != null)
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);

        OnExploded?.Invoke();

        if (destroyOnExplode)
            Destroy(gameObject);
    }

    // Speed straight into the surface, so scraping along a wall barely counts
    // but flying head-on into it does.
    private float GetImpactSpeed(Collision collision)
    {
        Vector3 normal = collision.contactCount > 0
            ? collision.GetContact(0).normal
            : Vector3.up;

        return Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
    }

    private void DealDamage(float amount)
    {
        health.Damage(amount);
    }
}
