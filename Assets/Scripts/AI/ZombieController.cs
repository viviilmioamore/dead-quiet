using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(ZombieMover))]
public class ZombieController : MonoBehaviour, IHearSound
{
    public enum ZombieState
    {
        Idle,
        Patrol,
        Suspicious,
        Alert,
        Search
    }

    [Header("Configuration")]
    [Tooltip("Tunable zombie parameters: speeds, FOV, damage, hearing thresholds")]
    [SerializeField] private ZombieConfig config;

    [Header("Behavior Setup")]
    [Tooltip("If true, starts in Patrol mode; otherwise starts in Idle mode")]
    [SerializeField] private bool startInPatrol = false;

    [Tooltip("List of waypoint transforms for patrol route")]
    [SerializeField] private List<Transform> waypoints = new List<Transform>();

    [Tooltip("Initial direction zombie faces when Idle")]
    [SerializeField] private Vector2 initialFacingDirection = Vector2.up;

    [Header("Indicators (Above Head)")]
    [Tooltip("Child sprite renderer for question mark '?' and exclamation mark '!'")]
    [SerializeField] private SpriteRenderer indicatorRenderer;
    [SerializeField] private Sprite questionMarkSprite;
    [SerializeField] private Sprite exclamationMarkSprite;

    [Header("Runtime State (Debug)")]
    [SerializeField] private ZombieState currentState = ZombieState.Idle;
    [SerializeField] private bool canSeePlayer = false;

    private Rigidbody2D rb;
    private ZombieMover zombieMover;
    private Transform playerTarget;
    private PlayerHealth playerHealth;

    // State machine variables
    private int currentWaypointIndex = 0;
    private float waypointWaitTimer = 0f;
    private Vector2 targetSoundPosition;
    private float suspiciousWaitTimer = 0f;
    private bool arrivedAtSound = false;

    private Vector2 lastKnownPlayerPosition;
    private float lostSightTimer = 0f;
    private float lastAttackTime = -99f;
    private float lastScreamTime = -99f;
    private bool isScreaming = false;

    private float searchTimer = 0f;
    private float searchBaseAngle = 0f;

    public Vector2 ListenerPosition => transform.position;
    public ZombieState CurrentState => currentState;
    public ZombieConfig Config => config;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        zombieMover = GetComponent<ZombieMover>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        if (initialFacingDirection.sqrMagnitude > 0.001f)
        {
            float angle = Mathf.Atan2(initialFacingDirection.y, initialFacingDirection.x) * Mathf.Rad2Deg - 90f;
            transform.rotation = Quaternion.Euler(0, 0, angle);
        }
    }

    private void Start()
    {
        FindPlayer();
        currentState = startInPatrol ? ZombieState.Patrol : ZombieState.Idle;
        UpdateIndicator();
    }

    private void OnEnable()
    {
        SoundSystem.RegisterListener(this);
    }

    private void OnDisable()
    {
        SoundSystem.UnregisterListener(this);
    }

    private void FindPlayer()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            playerTarget = player.transform;
            playerHealth = player.GetComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        if (playerTarget == null)
        {
            FindPlayer();
        }

        CheckPlayerVision();

        switch (currentState)
        {
            case ZombieState.Idle:
                UpdateIdle();
                break;
            case ZombieState.Patrol:
                UpdatePatrol();
                break;
            case ZombieState.Suspicious:
                UpdateSuspicious();
                break;
            case ZombieState.Alert:
                UpdateAlert();
                break;
            case ZombieState.Search:
                UpdateSearch();
                break;
        }
    }

    private void FixedUpdate()
    {
        // Physics movement handled per state or velocity
    }

    private void CheckPlayerVision()
    {
        canSeePlayer = false;
        if (playerTarget == null || config == null) return;

        Vector2 toPlayer = (Vector2)playerTarget.position - (Vector2)transform.position;
        float dist = toPlayer.magnitude;

        if (dist <= config.VisionRange)
        {
            Vector2 facing = transform.up;
            float angle = Vector2.Angle(facing, toPlayer);

            if (angle <= config.VisionConeAngle * 0.5f)
            {
                // Line of sight raycast
                RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, toPlayer.normalized, dist);
                bool blocked = false;

                foreach (var hit in hits)
                {
                    if (hit.collider.gameObject == gameObject) continue;
                    if (hit.collider.transform == playerTarget || hit.collider.transform.IsChildOf(playerTarget)) continue;
                    if (hit.collider.GetComponent<SoundDummy>() != null) continue;

                    // Obstacle / Wall hit
                    blocked = true;
                    break;
                }

                if (!blocked)
                {
                    canSeePlayer = true;
                    lastKnownPlayerPosition = playerTarget.position;
                    lostSightTimer = 0f;

                    if (currentState != ZombieState.Alert)
                    {
                        SetState(ZombieState.Alert);
                    }
                }
            }
        }
    }

    public void OnHearSound(Vector2 soundOrigin, float soundRadius)
    {
        // Ignore sound from own scream
        if (isScreaming || Time.time < lastScreamTime + 0.15f) return;

        float loudThreshold = config != null ? config.LoudSoundThreshold : 12f;

        if (soundRadius >= loudThreshold)
        {
            // Loud sound: directly alerts zombie
            lastKnownPlayerPosition = soundOrigin;
            SetState(ZombieState.Alert);
        }
        else
        {
            // Quieter sound: triggers investigation unless already in Alert
            if (currentState != ZombieState.Alert)
            {
                targetSoundPosition = soundOrigin;
                SetState(ZombieState.Suspicious);
            }
        }
    }

    private void SetState(ZombieState newState)
    {
        if (currentState == newState) return;

        currentState = newState;
        if (zombieMover != null) zombieMover.Stop();
        UpdateIndicator();

        switch (currentState)
        {
            case ZombieState.Idle:
                rb.linearVelocity = Vector2.zero;
                break;

            case ZombieState.Patrol:
                waypointWaitTimer = 0f;
                break;

            case ZombieState.Suspicious:
                suspiciousWaitTimer = 0f;
                arrivedAtSound = false;
                break;

            case ZombieState.Alert:
                lostSightTimer = 0f;
                // Emit scream soundwave
                isScreaming = true;
                lastScreamTime = Time.time;
                float screamRad = config != null ? config.ScreamRadius : 5f;
                SoundSystem.Emit(transform.position, screamRad);
                isScreaming = false;
                break;

            case ZombieState.Search:
                searchTimer = 0f;
                searchBaseAngle = transform.eulerAngles.z;
                break;
        }
    }

    private void UpdateIdle()
    {
        rb.linearVelocity = Vector2.zero;
    }

    private void UpdatePatrol()
    {
        if (waypoints == null || waypoints.Count == 0)
        {
            if (zombieMover != null) zombieMover.Stop();
            return;
        }

        Transform targetWp = waypoints[currentWaypointIndex];
        if (targetWp == null) return;

        float dist = Vector2.Distance(transform.position, targetWp.position);

        if (dist > 0.4f)
        {
            float speed = config != null ? config.MoveSpeedPatrol : 1.8f;
            if (zombieMover != null)
            {
                zombieMover.SetDestination(targetWp.position);
                zombieMover.MoveAlongPath(speed);
            }
        }
        else
        {
            if (zombieMover != null) zombieMover.Stop();
            waypointWaitTimer += Time.deltaTime;
            float pauseTime = config != null ? config.WaypointPauseTime : 1f;

            if (waypointWaitTimer >= pauseTime)
            {
                waypointWaitTimer = 0f;
                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Count;
            }
        }
    }

    private void UpdateSuspicious()
    {
        if (!arrivedAtSound)
        {
            float dist = Vector2.Distance(transform.position, targetSoundPosition);

            if (dist > 0.5f)
            {
                float speed = config != null ? config.MoveSpeedPatrol : 1.8f;
                if (zombieMover != null)
                {
                    zombieMover.SetDestination(targetSoundPosition);
                    zombieMover.MoveAlongPath(speed);
                }
            }
            else
            {
                arrivedAtSound = true;
                if (zombieMover != null) zombieMover.Stop();
            }
        }
        else
        {
            if (zombieMover != null) zombieMover.Stop();
            suspiciousWaitTimer += Time.deltaTime;
            float waitTime = config != null ? config.SuspiciousWaitTime : 2f;

            if (suspiciousWaitTimer >= waitTime)
            {
                lastKnownPlayerPosition = targetSoundPosition;
                SetState(ZombieState.Search);
            }
        }
    }

    private void UpdateAlert()
    {
        Vector2 targetPos = canSeePlayer && playerTarget != null ? (Vector2)playerTarget.position : lastKnownPlayerPosition;
        float speed = config != null ? config.MoveSpeedChase : 4.2f;

        if (zombieMover != null)
        {
            zombieMover.SetDestination(targetPos);
            zombieMover.MoveAlongPath(speed);
        }

        // Attack check: surface distance (fixes the bug where colliders prevent center distance from reaching attack range)
        if (playerTarget != null)
        {
            float myRadius = 0.5f;
            var myCol = GetComponent<CircleCollider2D>();
            if (myCol != null) myRadius = myCol.radius * transform.lossyScale.x;

            float targetRadius = 0.5f;
            var pCol = playerTarget.GetComponent<CircleCollider2D>();
            if (pCol != null) targetRadius = pCol.radius * playerTarget.lossyScale.x;

            float centerDist = Vector2.Distance(transform.position, playerTarget.position);
            float surfaceDist = Mathf.Max(0f, centerDist - myRadius - targetRadius);

            if (surfaceDist <= (config != null ? config.AttackRange : 0.8f))
            {
                float cooldown = config != null ? config.AttackCooldown : 1f;
                if (Time.time >= lastAttackTime + cooldown)
                {
                    lastAttackTime = Time.time;
                    if (playerHealth == null) playerHealth = playerTarget.GetComponentInParent<PlayerHealth>();
                    if (playerHealth != null)
                    {
                        playerHealth.TakeDamage(config != null ? config.AttackDamage : 20f);
                    }
                }
            }
        }

        // Lost sight timeout check
        if (!canSeePlayer)
        {
            lostSightTimer += Time.deltaTime;
            float timeout = config != null ? config.LostSightTimeout : 1f;

            if (lostSightTimer >= timeout)
            {
                SetState(ZombieState.Search);
            }
        }
    }

    private void UpdateSearch()
    {
        float dist = Vector2.Distance(transform.position, lastKnownPlayerPosition);

        if (dist > 0.6f)
        {
            float speed = config != null ? config.MoveSpeedPatrol : 1.8f;
            if (zombieMover != null)
            {
                zombieMover.SetDestination(lastKnownPlayerPosition);
                zombieMover.MoveAlongPath(speed);
            }
        }
        else
        {
            if (zombieMover != null) zombieMover.Stop();
            searchTimer += Time.deltaTime;

            // Rotate left and right looking around
            float offsetAngle = Mathf.Sin(searchTimer * 2.5f) * 60f;
            rb.MoveRotation(searchBaseAngle + offsetAngle);

            float searchDur = config != null ? config.SearchDuration : 6f;
            if (searchTimer >= searchDur)
            {
                SetState(startInPatrol ? ZombieState.Patrol : ZombieState.Idle);
            }
        }
    }

    private void RotateTowards(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.001f)
        {
            float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            rb.MoveRotation(targetAngle);
        }
    }

    private void UpdateIndicator()
    {
        if (indicatorRenderer == null) return;

        switch (currentState)
        {
            case ZombieState.Suspicious:
                indicatorRenderer.enabled = true;
                indicatorRenderer.sprite = questionMarkSprite;
                indicatorRenderer.color = Color.yellow;
                break;

            case ZombieState.Alert:
                indicatorRenderer.enabled = true;
                indicatorRenderer.sprite = exclamationMarkSprite;
                indicatorRenderer.color = Color.red;
                break;

            default:
                indicatorRenderer.enabled = false;
                break;
        }
    }

    private void OnDrawGizmos()
    {
        float range = config != null ? config.VisionRange : 8f;
        float angle = config != null ? config.VisionConeAngle : 90f;

        Vector3 forward = transform.up;
        Vector3 leftDir = Quaternion.Euler(0, 0, angle * 0.5f) * forward;
        Vector3 rightDir = Quaternion.Euler(0, 0, -angle * 0.5f) * forward;

        Color gizmoColor = currentState switch
        {
            ZombieState.Alert => Color.red,
            ZombieState.Suspicious => Color.yellow,
            ZombieState.Search => new Color(1f, 0.5f, 0f),
            _ => Color.green
        };

        Gizmos.color = gizmoColor;
        Gizmos.DrawLine(transform.position, transform.position + leftDir * range);
        Gizmos.DrawLine(transform.position, transform.position + rightDir * range);

        int arcSegments = 16;
        Vector3 prevPoint = transform.position + leftDir * range;
        for (int i = 1; i <= arcSegments; i++)
        {
            float t = (float)i / arcSegments;
            float currentAngle = Mathf.Lerp(angle * 0.5f, -angle * 0.5f, t);
            Vector3 point = transform.position + Quaternion.Euler(0, 0, currentAngle) * forward * range;
            Gizmos.DrawLine(prevPoint, point);
            prevPoint = point;
        }

#if UNITY_EDITOR
        UnityEditor.Handles.color = gizmoColor;
        string info = $"{currentState}";
        if (currentState == ZombieState.Alert && canSeePlayer) info += " [LOS]";
        UnityEditor.Handles.Label(transform.position + Vector3.up * 0.9f, info);
#endif
    }
}
