using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Casilla de cinta transportadora (> < ^ v en el mapa). Se dibuja animada con sus fotogramas
/// y guarda hacia dónde empuja. No tiene colisión: el empuje lo aplica PlayerMovement.
/// </summary>
[CreateAssetMenu(menuName = "Heli Express/Conveyor Tile")]
public class ConveyorTile : TileBase
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private Vector2 direction = Vector2.right;
    [SerializeField] private float framesPerSecond = 12f;

    public Vector2 Direction => direction;

    public void Configure(Sprite[] animationFrames, Vector2 pushDirection)
    {
        frames = animationFrames;
        direction = pushDirection;
    }

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        tileData.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
        tileData.color = Color.white;
        tileData.colliderType = Tile.ColliderType.None;
        tileData.flags = TileFlags.LockTransform | TileFlags.LockColor;
    }

    public override bool GetTileAnimationData(Vector3Int position, ITilemap tilemap, ref TileAnimationData tileAnimationData)
    {
        if (frames == null || frames.Length < 2)
            return false;

        tileAnimationData.animatedSprites = frames;
        tileAnimationData.animationSpeed = framesPerSecond;
        tileAnimationData.animationStartTime = 0f;
        return true;
    }
}
