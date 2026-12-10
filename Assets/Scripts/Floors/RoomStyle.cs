using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum Turn { None, Left, Half, Right }
public enum Spot { Anywhere, Wall, Corner, Middle, Row, Island }
[Flags] public enum Shapes { None = 0, Cut = 1, Holes = 2, Corridor = 4 }

[Serializable]
public class Ring
{
    public TileBase corner;
    public TileBase[] side = new TileBase[0];
    [Tooltip("only if the left/right edges have their own art, otherwise the top pieces get rotated")]
    public TileBase[] sideV = new TileBase[0];
    public TileBase nearCorner;
    [Tooltip("the corner where a wall turns back in on itself, inner corner of an L or the corners of a block in the middle. drawn as the top left one. empty = uses the normal corner")]
    public TileBase inside;
    public Turn sideFix, cornerFix, insideFix;

    public bool Has => side != null && side.Length > 0;
}

[Serializable]
public class Prop
{
    public string name;
    [Tooltip("random pick per cell")] public TileBase[] tiles = new TileBase[0];
    [Tooltip("painted in the wall/row behind it. bathroom stalls use this")] public TileBase[] backs = new TileBase[0];
    public GameObject prefab;
    public Spot spot;
    public bool solid = true;
    public Vector2Int count = new Vector2Int(0, 2);
    [Tooltip("bigger than 1x1 = the tiles are one piece, listed left to right, top row first. like a sofa or a pool table")]
    public Vector2Int size = Vector2Int.one;
    public Turn turn;
    [Tooltip("flip the last tile of each row, for end caps")]
    public bool mirrorEnd;

    public bool Block => size != Vector2Int.one;
}

[CreateAssetMenu(menuName = "Accomodation/Room Style", fileName = "Style")]
public class RoomStyle : ScriptableObject
{
    [Tooltip("which rooms can use this, by how many doors they have. hallways like 2-4, toilets 1-2")]
    public Vector2Int doors = new Vector2Int(1, 4);

    [Header("floor")]
    public TileBase[] floor = new TileBase[0];
    [Range(0, 1)] public float floorMix = 0.15f;
    public Ring floorEdge = new Ring();

    [Header("walls")]
    public Ring wall = new Ring();
    [Tooltip("leave empty for 1 thick walls")]
    public Ring innerWall = new Ring();

    [Header("doors")]
    [Tooltip("doorway art drawn for the LEFT wall, top to bottom, 3 of them")]
    public TileBase[] doorOuter = new TileBase[0];
    public TileBase[] doorInner = new TileBase[0];
    [Tooltip("drawn over the player on the ceiling map, across the gap")]
    public TileBase doorCap;
    public Sprite doorShut;
    public Color doorTint = new Color(0.35f, 0.22f, 0.15f);

    [Header("shape")]
    [Tooltip("cut = L/plus shapes, holes = walls in the middle, corridor = skinny rooms that just join the doors. only used if the walls have inside corner art")]
    public Shapes shapes = Shapes.Cut | Shapes.Holes;
    [Range(0, 1)] public float shapeChance = 0.6f;

    [Header("obstacles")]
    [Tooltip("solid stuff for the obstacle patterns (grids, lines, clumps...). one type per room")]
    public TileBase[] obstacles = new TileBase[0];
    [Range(0, 1)] public float obstacleChance = 0.6f;

    [Header("dressing")]
    public Prop[] props = new Prop[0];
    public TileBase[] posters = new TileBase[0];
    public TileBase[] junk = new TileBase[0];
    [Tooltip("rug corner drawn as the bottom right, laid as 2x2 turned round")]
    public TileBase[] rugs = new TileBase[0];
    [Range(0, 1)] public float mess = 0.4f;
    [Range(0, 1)] public float symmetry = 0.5f;

    public int Thick => innerWall.Has ? 2 : 1;
    public bool CanTurn => wall.inside && (!innerWall.Has || innerWall.inside);
    public bool Fits(int doorCount) => doorCount >= doors.x && doorCount <= doors.y;
}
