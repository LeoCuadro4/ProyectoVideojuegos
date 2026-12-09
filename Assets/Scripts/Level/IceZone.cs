using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Suelo de hielo resbaladizo (casillas 'I' del mapa). Va en el Tilemap que pinta el hielo.
/// No tiene colisión: PlayerMovement pregunta si la cabina del helicóptero está sobre una
/// casilla de hielo y, si lo está, conserva el impulso en lugar de pararse en seco.
/// </summary>
[RequireComponent(typeof(Tilemap))]
public class IceZone : MonoBehaviour
{
    private static readonly List<IceZone> Active = new List<IceZone>();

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

    /// <summary>True si el punto (en el mundo) está sobre una casilla de hielo.</summary>
    public static bool IsIce(Vector2 worldPosition)
    {
        for (int i = 0; i < Active.Count; i++)
        {
            Tilemap map = Active[i].tilemap;
            if (map != null && map.HasTile(map.WorldToCell(worldPosition)))
                return true;
        }
        return false;
    }
}
