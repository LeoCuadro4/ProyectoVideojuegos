using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Capa de cintas transportadoras (casillas > < ^ v del mapa). Va en el Tilemap que las pinta.
/// No tiene colisión: PlayerMovement pregunta qué empuje hay bajo la cabina del helicóptero
/// y lo suma a su movimiento.
/// </summary>
[RequireComponent(typeof(Tilemap))]
public class ConveyorZone : MonoBehaviour
{
    private static readonly List<ConveyorZone> Active = new List<ConveyorZone>();

    [Tooltip("Velocidad a la que arrastran las cintas (u/s). El helicóptero vuela a 4.")]
    [SerializeField] private float speed = 2.75f;

    private Tilemap tilemap;

    private void Awake()
    {
        tilemap = GetComponent<Tilemap>();
    }

    private void OnEnable()
    {
        if (!Active.Contains(this))
            Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    /// <summary>Velocidad con la que arrastra la cinta que hay en ese punto, o cero si no hay ninguna.</summary>
    public static Vector2 PushAt(Vector2 worldPosition)
    {
        for (int i = 0; i < Active.Count; i++)
        {
            ConveyorZone zone = Active[i];
            if (zone.tilemap == null)
                continue;
            ConveyorTile tile = zone.tilemap.GetTile<ConveyorTile>(zone.tilemap.WorldToCell(worldPosition));
            if (tile != null)
                return tile.Direction * zone.speed;
        }
        return Vector2.zero;
    }
}
