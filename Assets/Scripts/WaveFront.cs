using System.Collections.Generic;
using UnityEngine;

public class WaveFront
{
    public Vector2 Origin;
    public float Radius;
    public float Speed;
    public float InitialSpeed;
    public float Energy;
    public float InitialEnergy;
    public int Generation;
    public float Age;
    public Collider2D SourceCollider;
    [System.NonSerialized] public HashSet<Collider2D> ReflectedColliders = new HashSet<Collider2D>();
    public float MaxRadius;
}
