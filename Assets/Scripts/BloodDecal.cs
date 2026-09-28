using UnityEngine;

public class BloodDecal : MonoBehaviour
{
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Sprite[] bloodSprites;
    [SerializeField] float minScale = 0.9f;
    [SerializeField] float maxScale = 1.2f;
    [SerializeField] int sortingOrder = -20;

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            if (bloodSprites != null && bloodSprites.Length > 0)
            {
                spriteRenderer.sprite = bloodSprites[Random.Range(0, bloodSprites.Length)];
            }

            spriteRenderer.sortingOrder = sortingOrder;
        }

        float scale = Random.Range(minScale, maxScale);
        transform.localScale = new Vector3(scale, scale, 1f);

        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
    }
}