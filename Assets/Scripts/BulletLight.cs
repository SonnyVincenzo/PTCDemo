using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Controls a projectile's Light2D effect. The light may be attached to the projectile or a
/// child object. Movement, damage and lifetime are handled by Bullet.
/// </summary>
public class BulletLight : MonoBehaviour
{
    [Header("Reference")]

    [Tooltip("The Light2D used as the bullet glow. If empty, the script finds one automatically.")]
    [SerializeField] private Light2D bulletLight;

    [Header("Light Settings")]

    [Tooltip("Main brightness of the bullet light.")]
    [SerializeField] private float baseIntensity = 1.25f;

    [Tooltip("How wide the bullet light reaches.")]
    [SerializeField] private float outerRadius = 1.2f;

    [Tooltip("Small random intensity variation so the light feels alive instead of perfectly static.")]
    [SerializeField] private float flickerAmount = 0.2f;

    [Tooltip("How fast the bullet light flickers.")]
    [SerializeField] private float flickerSpeed = 35f;

    [Tooltip("Tiny fade-in so the light does not pop harshly on the exact spawn frame.")]
    [SerializeField] private float fadeInDuration = 0.015f;

    float aliveTime;
    float randomSeed;

    void Awake()
    {
        // Resolve the Light2D reference if unassigned.
        if (bulletLight == null)
            bulletLight = GetComponent<Light2D>();

        // Search child objects for the light component.
        if (bulletLight == null)
            bulletLight = GetComponentInChildren<Light2D>(true);

        randomSeed = Random.Range(0f, 1000f);

        ApplyBaseLightSettings();
    }

    void OnEnable()
    {
        aliveTime = 0f;
        randomSeed = Random.Range(0f, 1000f);

        ApplyBaseLightSettings();
    }

    void Update()
    {
        if (bulletLight == null)
            return;

        aliveTime += Time.deltaTime;

        // Apply a short fade-in to avoid abrupt brightness changes.
        float fadeMultiplier = fadeInDuration > 0f
            ? Mathf.Clamp01(aliveTime / fadeInDuration)
            : 1f;

        // Perlin noise gives a smoother flicker than pure random values.
        float noise = Mathf.PerlinNoise(randomSeed, Time.time * flickerSpeed);

        // Converts noise from 0..1 into a brightness multiplier around 1.
        float flickerMultiplier = 1f + Mathf.Lerp(-flickerAmount, flickerAmount, noise);

        bulletLight.intensity = baseIntensity * fadeMultiplier * flickerMultiplier;
    }

    /// <summary>
    /// Applies settings that should stay mostly constant while the bullet is alive.
    /// </summary>
    void ApplyBaseLightSettings()
    {
        if (bulletLight == null)
            return;

        bulletLight.intensity = baseIntensity;

        // Configure the radius of the point light.
        bulletLight.pointLightOuterRadius = outerRadius;
    }
}