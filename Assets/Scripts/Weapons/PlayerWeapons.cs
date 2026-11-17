using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Player weapon loadout: Hunting Knife (melee) and 9mm Pistol (ranged).
/// All tunable values come from WeaponConfig ScriptableObject.
/// </summary>
public class PlayerWeapons : MonoBehaviour
{
    public enum WeaponSlot
    {
        Knife = 0,
        Pistol = 1
    }

    [Header("Configuration")]
    [SerializeField] private WeaponConfig weaponConfig;

    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private LayerMask hitMask = ~0;

    [Header("Runtime State")]
    [SerializeField] private WeaponSlot currentWeapon = WeaponSlot.Knife;
    [SerializeField] private bool hasSuppressor = false;
    [SerializeField] private int magazineAmmo;
    [SerializeField] private int reserveAmmo;
    [SerializeField] private int suppressorShotsRemaining;

    private float nextAttackTime;
    private float reloadEndTime;
    private bool isReloading;
    private Vector2 mouseWorldPos;

    public WeaponSlot CurrentWeapon => currentWeapon;
    public bool HasSuppressor => hasSuppressor;
    public bool IsReloading => isReloading;
    public int MagazineAmmo => magazineAmmo;
    public int ReserveAmmo => reserveAmmo;
    public int MagazineSize => weaponConfig != null ? weaponConfig.PistolMagazineSize : 12;
    public WeaponConfig Config => weaponConfig;

    public string WeaponStatusText
    {
        get
        {
            if (currentWeapon == WeaponSlot.Knife)
            {
                return "Knife";
            }

            string suppressor = hasSuppressor ? " [Silenced]" : "";
            if (isReloading) return $"Pistol{suppressor}  RELOADING...";
            return $"Pistol{suppressor}  {magazineAmmo}/{MagazineSize}  ({reserveAmmo})";
        }
    }

    private void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;

        if (weaponConfig != null)
        {
            magazineAmmo = weaponConfig.PistolMagazineSize;
            reserveAmmo = weaponConfig.PistolStartingReserveAmmo;
            suppressorShotsRemaining = weaponConfig.SuppressorDurability;
        }
        else
        {
            magazineAmmo = 12;
            reserveAmmo = 24;
            suppressorShotsRemaining = 10;
        }
    }

    private void Update()
    {
        UpdateMouseWorldPos();
        HandleWeaponSwitch();
        HandleReloadInput();
        HandleSuppressorToggle();
        HandleAttackInput();
        UpdateReload();
    }

    private void UpdateMouseWorldPos()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
            if (mainCamera == null) return;
        }

        if (Mouse.current == null) return;

        Vector2 mouseScreen = Mouse.current.position.ReadValue();
        float planeDistance = Mathf.Abs(mainCamera.transform.position.z - transform.position.z);
        Vector3 worldPos = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, planeDistance));
        mouseWorldPos = worldPos;
    }

    private void HandleWeaponSwitch()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
        {
            SwitchWeapon(WeaponSlot.Knife);
        }
        else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
        {
            SwitchWeapon(WeaponSlot.Pistol);
        }
    }

    private void SwitchWeapon(WeaponSlot slot)
    {
        if (currentWeapon == slot) return;
        // Cancel reload when switching away from pistol
        isReloading = false;
        currentWeapon = slot;
    }

    private void HandleReloadInput()
    {
        if (currentWeapon != WeaponSlot.Pistol) return;
        if (isReloading) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
        {
            TryStartReload();
        }
    }

    private void HandleSuppressorToggle()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        // T = toggle suppressor (prototype convenience)
        if (keyboard.tKey.wasPressedThisFrame)
        {
            hasSuppressor = !hasSuppressor;
            if (hasSuppressor && suppressorShotsRemaining <= 0)
            {
                suppressorShotsRemaining = weaponConfig != null ? weaponConfig.SuppressorDurability : 10;
            }
        }
    }

    private void HandleAttackInput()
    {
        if (isReloading) return;
        if (Time.time < nextAttackTime) return;

        bool attackPressed = false;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            attackPressed = true;
        }

        var gamepad = Gamepad.current;
        if (gamepad != null && gamepad.rightTrigger.wasPressedThisFrame)
        {
            attackPressed = true;
        }

        if (!attackPressed) return;

        if (currentWeapon == WeaponSlot.Knife)
        {
            PerformKnifeAttack();
        }
        else
        {
            PerformPistolShot();
        }
    }

    private void PerformKnifeAttack()
    {
        float cooldown = weaponConfig != null ? weaponConfig.KnifeAttackCooldown : 0.45f;
        float range = weaponConfig != null ? weaponConfig.KnifeRange : 1.3f;
        float arc = weaponConfig != null ? weaponConfig.KnifeArcDegrees : 60f;
        float noise = weaponConfig != null ? weaponConfig.KnifeNoiseRadius : 2.5f;
        float damage = weaponConfig != null ? weaponConfig.KnifeDamage : 50f;
        float backstabMult = weaponConfig != null ? weaponConfig.KnifeBackstabMultiplier : 10f;
        float backstabAngle = weaponConfig != null ? weaponConfig.BackstabAngle : 60f;

        nextAttackTime = Time.time + cooldown;

        SoundSystem.Emit(transform.position, noise);

        Vector2 facing = transform.up;
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, range, hitMask);

        foreach (var hit in hits)
        {
            if (hit == null || hit.gameObject == gameObject) continue;

            ZombieHealth health = hit.GetComponent<ZombieHealth>();
            if (health == null) health = hit.GetComponentInParent<ZombieHealth>();
            if (health == null || health.IsDead) continue;

            Vector2 toTarget = (Vector2)hit.transform.position - (Vector2)transform.position;
            if (toTarget.sqrMagnitude < 0.001f) continue;

            float angleToTarget = Vector2.Angle(facing, toTarget);
            if (angleToTarget > arc * 0.5f) continue;

            bool isBackstab = IsBackstab(hit.transform, backstabAngle);
            bool undetected = IsZombieUndetected(hit.transform);

            float finalDamage = (isBackstab && undetected) ? damage * backstabMult : damage;
            health.TakeDamage(finalDamage);
            break; // One target per swing
        }
    }

    private bool IsBackstab(Transform zombie, float backstabAngle)
    {
        Vector2 zombieForward = zombie.up;
        Vector2 fromZombieToPlayer = ((Vector2)transform.position - (Vector2)zombie.position).normalized;
        // Attack from behind: player is roughly opposite of where zombie faces
        float angleFromBack = Vector2.Angle(-zombieForward, fromZombieToPlayer);
        return angleFromBack <= backstabAngle * 0.5f;
    }

    private bool IsZombieUndetected(Transform zombie)
    {
        var controller = zombie.GetComponent<ZombieController>();
        if (controller == null) controller = zombie.GetComponentInParent<ZombieController>();
        if (controller == null) return true;

        return controller.CurrentState != ZombieController.ZombieState.Alert
            && controller.CurrentState != ZombieController.ZombieState.Search;
    }

    private void PerformPistolShot()
    {
        if (magazineAmmo <= 0)
        {
            TryStartReload();
            return;
        }

        float fireRate = weaponConfig != null ? weaponConfig.PistolFireRate : 0.3f;
        float range = weaponConfig != null ? weaponConfig.PistolRange : 25f;
        float damage = weaponConfig != null ? weaponConfig.PistolDamage : 80f;
        float noiseUnsuppressed = weaponConfig != null ? weaponConfig.PistolNoiseRadiusUnsuppressed : 18f;
        float noiseSuppressed = weaponConfig != null ? weaponConfig.PistolNoiseRadiusSuppressed : 7f;

        nextAttackTime = Time.time + fireRate;
        magazineAmmo--;

        bool suppressed = hasSuppressor && suppressorShotsRemaining > 0;
        float noise = suppressed ? noiseSuppressed : noiseUnsuppressed;
        SoundSystem.Emit(transform.position, noise);

        if (suppressed)
        {
            suppressorShotsRemaining--;
            if (suppressorShotsRemaining <= 0)
            {
                hasSuppressor = false;
                Debug.Log("Suppressor broke!");
            }
        }

        Vector2 origin = transform.position;
        Vector2 aimDir = mouseWorldPos - origin;
        if (aimDir.sqrMagnitude < 0.001f)
        {
            aimDir = transform.up;
        }
        aimDir.Normalize();

        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, aimDir, range, hitMask);
        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.gameObject == gameObject) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;

            // Skip sound dummies / triggers that are not zombies
            ZombieHealth health = hit.collider.GetComponent<ZombieHealth>();
            if (health == null) health = hit.collider.GetComponentInParent<ZombieHealth>();

            if (health != null)
            {
                health.TakeDamage(damage);
                Debug.DrawLine(origin, hit.point, Color.yellow, 0.15f);
                return;
            }

            // Hit a solid obstacle (wall) — stop the bullet
            if (!hit.collider.isTrigger)
            {
                Debug.DrawLine(origin, hit.point, Color.gray, 0.15f);
                return;
            }
        }

        Debug.DrawRay(origin, aimDir * range, Color.yellow, 0.1f);
    }

    private void TryStartReload()
    {
        if (isReloading) return;
        if (reserveAmmo <= 0) return;
        if (magazineAmmo >= MagazineSize) return;

        isReloading = true;
        float reloadTime = weaponConfig != null ? weaponConfig.PistolReloadTime : 1.8f;
        reloadEndTime = Time.time + reloadTime;
    }

    private void UpdateReload()
    {
        if (!isReloading) return;
        if (Time.time < reloadEndTime) return;

        int needed = MagazineSize - magazineAmmo;
        int taken = Mathf.Min(needed, reserveAmmo);
        magazineAmmo += taken;
        reserveAmmo -= taken;
        isReloading = false;
    }

    private void OnDrawGizmosSelected()
    {
        if (weaponConfig == null) return;

        Gizmos.color = new Color(1f, 1f, 0f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, weaponConfig.KnifeRange);

        Vector3 forward = transform.up;
        float halfArc = weaponConfig.KnifeArcDegrees * 0.5f;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(transform.position, transform.position + Quaternion.Euler(0, 0, halfArc) * forward * weaponConfig.KnifeRange);
        Gizmos.DrawLine(transform.position, transform.position + Quaternion.Euler(0, 0, -halfArc) * forward * weaponConfig.KnifeRange);
    }
}
