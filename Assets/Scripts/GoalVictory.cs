using System;
using UnityEngine;

/// <summary>
/// Meta del nivel. Cuando el centro del helicóptero entra en ella, lo detiene y avisa
/// (evento Reached) para que el HUD muestre la pantalla de victoria.
/// </summary>
public class GoalVictory : MonoBehaviour
{
    public bool HasWon { get; private set; }

    /// <summary>Se invoca una sola vez, al llegar a la meta.</summary>
    public event Action Reached;

    private Collider2D goalCollider;

    private void Awake()
    {
        goalCollider = GetComponent<Collider2D>();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (HasWon)
            return;

        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player == null || goalCollider == null || !goalCollider.OverlapPoint(player.transform.position))
            return;

        // Si acaba de perder la última vida, ya no cuenta como entrega.
        PlayerLives lives = player.GetComponent<PlayerLives>();
        if (lives != null && lives.IsDefeated)
            return;

        HasWon = true;
        StopPlayer(player);
        Reached?.Invoke();
    }

    /// <summary>El helicóptero se queda quieto sobre la meta: deja de moverse y de girar.</summary>
    private static void StopPlayer(PlayerMovement player)
    {
        player.SetCanMove(false);

        HelicopterRotation rotation = player.GetComponent<HelicopterRotation>();
        if (rotation != null)
            rotation.enabled = false;

        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
        }
    }
}
