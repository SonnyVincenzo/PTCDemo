using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Adds a small moving 2D light to a bullet.
///
/// Put this on the Bullet prefab, either:
/// - on the same GameObject as the Bullet script, or
/// - on a child object that has the Light2D component.
///
/// The actual bullet movement, damage, and destruction are still handled by Bullet.cs.
/// This script only controls the visual light effect while the bullet is alive.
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
        // Try to find the Light2D automatically if it was not assigned in the Inspector.
        if (bulletLight == null)
            bulletLight = GetComponent<Light2D>();

        // This lets you place the light on a child object called something like "BulletLight".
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

        // Fade in almost instantly, but just enough to avoid a harsh pop.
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

        // This only matters if the Light2D type is Point.
        // If you use a different Light2D type, you can remove this line.
        bulletLight.pointLightOuterRadius = outerRadius;
    }
}