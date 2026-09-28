using UnityEngine;

public class BulletImpact : MonoBehaviour
{
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Sprite[] sprites;
    [SerializeField] float lifetime = 0.08f;
    [SerializeField] float minScale = 0.8f;
    [SerializeField] float maxScale = 1.2f;
    [SerializeField] int sortingOrder = 12;

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            if (sprites != null && sprites.Length > 0)
            {
                spriteRenderer.sprite = sprites[Random.Range(0, sprites.Length)];
            }

            spriteRenderer.sortingOrder = sortingOrder;
        }

        float scale = Random.Range(minScale, maxScale);
        transform.localScale = new Vector3(scale, scale, 1f);

        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        Destroy(gameObject, lifetime);
    }
}