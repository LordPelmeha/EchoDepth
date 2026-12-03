public class ClickCooldown
{
    public float Remaining { get; set; }

    public bool TryStart(float cooldownSec)
    {
        if (Remaining <= 0f)
        {
            Remaining = cooldownSec;
            return true;
        }
        return false;
    }

    public void Tick(float dt)
    {
        if (Remaining > 0f)
        {
            Remaining -= dt;
            if (Remaining < 0f)
            {
                Remaining = 0f;
            }
        }
    }
}
