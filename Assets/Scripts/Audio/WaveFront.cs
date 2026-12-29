using UnityEngine;

public class WaveFront
{
    public int Id;
    public Vector2 Origin;
    public float Radius;
    public float Speed;
    public float Energy;
    public float Age;
    public float MaxRadius;
    public GameObject Owner;
    public float Power;
    public Color Color;
    public bool IsPlayerWave;
    public float HighlightDuration;
    public float AfterglowDuration;
    public float AfterglowFloor;

    public static float ComputeEnergy(float age, float maxRadius, float speed, float power, float afterglowFloor, float afterglowDuration)
    {
        if (speed <= 0f || maxRadius <= 0f) return 0f;
        float lifeTime = maxRadius / speed;
        if (age <= lifeTime)
        {
            float t = Mathf.Clamp01(age / lifeTime);
            return Mathf.Lerp(power, afterglowFloor * power, t);
        }
        else
        {
            float afterglowAge = age - lifeTime;
            if (afterglowDuration <= 0f) return 0f;
            float t = Mathf.Clamp01(afterglowAge / afterglowDuration);
            return (1f - t) * (afterglowFloor * power);
        }
    }
}
