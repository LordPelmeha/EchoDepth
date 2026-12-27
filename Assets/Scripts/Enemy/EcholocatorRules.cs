public static class EcholocatorRules
{
    public static bool DetectsMovement(float speedSquared) => speedSquared > 0f;
    public static bool IsWithinHearing(float distance, float waveRadius) => distance <= waveRadius;
    public static bool ShouldCountWave(bool isOwnWave) => !isOwnWave;
    public static bool NeighborShouldGainInterest(float playerDistance, float waveRadius) => playerDistance <= waveRadius;
    public static bool NeighborBlockedByWall(bool raycastHit) => raycastHit;
    public static bool CanDealContactDamage(bool isActive, bool isStunned, bool isWaiting) => isActive && !isStunned && !isWaiting;
    public static float GetEffectiveClickRadius(float baseRadius, bool postStun, float multiplier) => postStun ? baseRadius * multiplier : baseRadius;
}