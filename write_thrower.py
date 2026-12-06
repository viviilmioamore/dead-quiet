content = r'''using UnityEngine;

/// <summary>
/// Throws an equipped distraction item (Bottle / Brick) toward the mouse cursor.
/// On landing, spawns a SoundWave that distracts zombies into Suspicious state.
/// Requires PlayerController and PlayerInventory on the same GameObject.
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerInventory))]
public class ItemThrower : MonoBehaviour
{
    [Tooltip("Key used to throw the equipped distraction item.")]
    public KeyCode throwKey = KeyCode.G;

    [Header("References")]
    [SerializeField] private Camera mainCamera;

    private PlayerController player;
    private PlayerInventory inventory;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        inventory = GetComponent<PlayerInventory>();
        if (mainCamera == null) mainCamera = Camera.main;
    }

    private void Update()
    {
        if (Input.GetKeyDown(throwKey))
        {
            TryThrow();
        }
    }

    private void TryThrow()
    {
        var item = GetEquippedDistractionItem();
        if (item == null) return;

        // Target point: mouse cursor on the ground plane, clamped to max throw distance.
        Vector2 mouseWorld = GetMouseWorldPosition();

        Vector2 origin = player.transform.position;
        Vector2 toMouse = (mouseWorld - origin);
        float dist = toMouse.magnitude;
        Vector2 target = dist > item.data.maxThrowDistance
            ? origin + toMouse.normalized * item.data.maxThrowDistance
            : mouseWorld;

        SpawnProjectile(item, target);

        // Consume one copy of the item.
        inventory.RemoveOne(item.itemData);
    }

    private DistractionItemSlot GetEquippedDistractionItem()
    {
        foreach (var slot in inventory.Slots)
        {
            if (slot.item is DistractionItemData data)
            {
                return new DistractionItemSlot(data, slot);
            }
        }
        return null;
    }

    private Vector2 GetMouseWorldPosition()
    {
        if (mainCamera == null) return Vector2.zero;
        Vector2 mouseScreen = Input.mousePosition;
        float planeDist = Mathf.Abs(mainCamera.transform.position.z - player.transform.position.z);
        Vector3 world = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, planeDist));
        return new Vector2(world.x, world.y);
    }

    private void SpawnProjectile(DistractionItemSlot slot, Vector2 target)
    {
        GameObject projectileObj;
        if (slot.data.throwPrefab != null)
        {
            projectileObj = Instantiate(slot.data.throwPrefab, player.transform.position, Quaternion.identity);
        }
        else
        {
            projectileObj = new GameObject("DistractionProjectile");
            projectileObj.transform.position = player.transform.position;
            var sr = projectileObj.AddComponent<SpriteRenderer>();
            sr.color = slot.data.color;
            sr.size = Vector2.one * 0.3f;
        }

        var projectile = projectileObj.GetComponent<DistractionProjectile>();
        if (projectile == null)
        {
            projectile = projectileObj.AddComponent<DistractionProjectile>();
        }
        projectile.Init(target, slot.data.throwSpeed, slot.data.soundRadius);
    }

    // Lightweight pairing of the data asset with its inventory slot (keeps item type reference).
    private sealed class DistractionItemSlot
    {
        public readonly DistractionItemData data;
        public readonly ItemData itemData;
        public DistractionItemSlot(DistractionItemData data, PlayerInventory.InventorySlot slot)
        {
            this.data = data;
            this.itemData = slot.item;
        }
    }
}
'''
with open('d:/User/DeadQuite_/Assets/Scripts/Core/ItemThrower.cs', 'w', encoding='utf-8') as f:
    f.write(content)
print('Done')