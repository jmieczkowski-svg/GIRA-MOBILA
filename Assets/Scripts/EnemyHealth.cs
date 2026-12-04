using System.Collections;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    public int maxHealth = 3;
    public int currentHealth;
    public int points = 1;

    private SpriteRenderer spriteRenderer;
    private Color originalColor;
    private Coroutine hitFlashRoutine;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;
    }

    void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(int damage)
    {
        currentHealth -= damage;
        if (damage > 0) PlayHitFlash();

        if (currentHealth <= 0)
        {
            PlayerScore playerScore = FindFirstObjectByType<PlayerScore>();

            if (playerScore != null)
            {
                playerScore.AddPoints(points);
            }

            Destroy(gameObject);
        }
    }

    private void PlayHitFlash()
    {
        if (spriteRenderer == null) return;
        if (hitFlashRoutine != null) StopCoroutine(hitFlashRoutine);
        hitFlashRoutine = StartCoroutine(HitFlash());
    }

    private IEnumerator HitFlash()
    {
        spriteRenderer.color = new Color32(255, 190, 148, 255);
        yield return new WaitForSeconds(.08f);
        if (spriteRenderer != null) spriteRenderer.color = originalColor;
        hitFlashRoutine = null;
    }
}
