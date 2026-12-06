using UnityEngine;

/// <summary>
/// Flying projectile for a thrown distraction item (Bottle / Brick).
/// Moves linearly toward the target point, then spawns a SoundWave on landing.
/// </summary>
public class DistractionProjectile : MonoBehaviour
{
    private Vector2 target;
    private float speed;
    private float soundRadius;
    private bool hasLanded = false;

    /// <summary>Configure the projectile before it starts moving.</summary>
    public void Init(Vector2 target, float speed, float soundRadius)
    {
        this.target = target;
        this.speed = speed;
        this.soundRadius = soundRadius;
    }

    private void Update()
    {
        if (hasLanded) return;

        Vector2 cur = transform.position;
        Vector2 dir = (target - cur).normalized;
        transform.position = Vector2.MoveTowards(cur, target, speed * Time.deltaTime);

        if (Vector2.Distance(transform.position, target) < 0.05f)
        {
            Land();
        }
    }

    private void Land()
    {
        hasLanded = true;
        SoundSystem.Emit(transform.position, soundRadius);
        Destroy(gameObject);
    }
}