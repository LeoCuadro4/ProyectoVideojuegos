

using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 4f;

    [Header("Hielo")]
    [Tooltip("Sobre el hielo la velocidad cambia como mucho esto por segundo (u/s²). Menos = más resbaladizo.")]
    [SerializeField] private float iceAcceleration = 4f;

    private Rigidbody2D rb;
    private Vector2 movementInput;
    private Vector2 velocity;
    private bool canMove = true;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public void SetCanMove(bool value)
    {
        canMove = value;
        // Un choque o un rebote corta el deslizamiento.
        if (!value)
            velocity = Vector2.zero;
    }

    private void Update()
    {
        movementInput = Vector2.zero;

        if (Keyboard.current == null)
            return;

        // Se suman las direcciones: si se pulsan teclas opuestas a la vez, se anulan.
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
            movementInput.y += 1;

        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
            movementInput.y -= 1;

        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
            movementInput.x -= 1;

        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
            movementInput.x += 1;

        movementInput = movementInput.normalized;
    }

    private void FixedUpdate()
    {
        if (!canMove)
            return;
        
        Vector2 targetVelocity = movementInput * moveSpeed;

        // Fuera del hielo el movimiento es el de siempre: responde al instante.
        // Sobre el hielo la velocidad cambia poco a poco: el helicóptero patina y tarda en frenar.
        velocity = IceZone.IsIce(rb.position)
            ? Vector2.MoveTowards(velocity, targetVelocity, iceAcceleration * Time.fixedDeltaTime)
            : targetVelocity;

        // Las cintas transportadoras arrastran al helicóptero además de su propio movimiento.
        Vector2 newPosition = rb.position + (velocity + ConveyorZone.PushAt(rb.position)) * Time.fixedDeltaTime;

        rb.MovePosition(newPosition);
    }
}

