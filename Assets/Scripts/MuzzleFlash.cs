using UnityEngine;
using UnityEngine.Rendering.Universal;

public class MuzzleFlash : MonoBehaviour
{
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Light2D light2D;
    [SerializeField] float lifetime = 0.05f;
    [SerializeField] Vector2 randomScaleRange = new Vector2(0.9f, 1.1f);

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (light2D == null)
            light2D = GetComponent<Light2D>();

        float scale = Random.Range(randomScaleRange.x, randomScaleRange.y);
        transform.localScale = new Vector3(scale, scale, 1f);

        Destroy(gameObject, lifetime);
    }
}