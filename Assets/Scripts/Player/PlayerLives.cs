using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Vidas del helicóptero. Cada choque resta una vida y deja al jugador
/// invulnerable un momento (parpadeando) para que un roce no quite varias seguidas.
/// Avisa con eventos cuando cambian las vidas y cuando se llega a cero.
/// </summary>
[DisallowMultipleComponent]
public class PlayerLives : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxLives = 3;

    [Header("Invulnerabilidad tras un choque")]
    [SerializeField, Min(0f)] private float invulnerabilityDuration = 1f;
    [SerializeField, Min(0.02f)] private float blinkInterval = 0.1f;

    public int MaxLives => maxLives;
    public int CurrentLives { get; private set; }
    public bool IsInvulnerable { get; private set; }
    public bool IsDefeated => CurrentLives <= 0;

    /// <summary>Se invoca con las vidas restantes cada vez que cambian.</summary>
    public event Action<int> LivesChanged;

    /// <summary>Se invoca una sola vez al perder la última vida.</summary>
    public event Action Defeated;

    private SpriteRenderer[] spriteRenderers;

    private void Awake()
    {
        CurrentLives = maxLives;
        spriteRenderers = GetComponentsInChildren<SpriteRenderer>();
    }

    public void LoseLife()
    {
        if (IsInvulnerable || IsDefeated)
            return;

        CurrentLives--;
        LivesChanged?.Invoke(CurrentLives);

        if (IsDefeated)
        {
            Defeated?.Invoke();
            return;
        }

        StartCoroutine(InvulnerabilityRoutine());
    }

    private IEnumerator InvulnerabilityRoutine()
    {
        IsInvulnerable = true;

        float elapsed = 0f;
        bool visible = true;
        while (elapsed < invulnerabilityDuration)
        {
            visible = !visible;
            SetVisible(visible);
            yield return new WaitForSeconds(blinkInterval);
            elapsed += blinkInterval;
        }

        SetVisible(true);
        IsInvulnerable = false;
    }

    private void SetVisible(bool visible)
    {
        foreach (SpriteRenderer spriteRenderer in spriteRenderers)
        {
            if (spriteRenderer != null)
                spriteRenderer.enabled = visible;
        }
    }
}
