using UnityEngine;

/// <summary>
/// World interaction point for Highway 66 Blockpost objectives (keycard reader,
/// backup generator, boom gate lever, control booth zone, and van finish trigger).
/// Uses UIStyleHelper world prompts with zero sprite highlight.
/// </summary>
public class BlockpostInteractable : MonoBehaviour
{
    public enum Kind
    {
        ControlBoothZone,
        KeycardReader,
        Generator,
        BoomGateLever,
        VanFinishZone
    }

    public Kind kind;
    public float interactRange = 2.2f;
    public BlockpostController controller;

    Transform player;
    bool inRange;
    bool triggerInside;
    float holdProgress;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (IsPlayerCollider(other))
        {
            triggerInside = true;
            if (kind == Kind.VanFinishZone && controller != null && !controller.IsBarrierRaised)
                controller.NotifyVanBarrierStillDown();
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (IsPlayerCollider(other))
            triggerInside = false;
    }

    static bool IsPlayerCollider(Collider2D other)
    {
        if (other == null) return false;
        return other.GetComponent<PlayerController>() != null
            || other.GetComponentInParent<PlayerController>() != null
            || other.CompareTag("Player");
    }

    void Update()
    {
        if (controller == null) controller = BlockpostController.Instance;
        if (controller == null || PlayerController.InputLocked)
        {
            inRange = false;
            holdProgress = 0f;
            return;
        }

        if (player == null)
        {
            if (PlayerInventory.Instance != null) player = PlayerInventory.Instance.transform;
            else
            {
                var pc = FindFirstObjectByType<PlayerController>();
                if (pc != null) player = pc.transform;
            }
        }
        if (player == null) return;

        float dist = Vector2.Distance(transform.position, player.position);
        inRange = triggerInside || dist <= interactRange;

        if (!inRange)
        {
            holdProgress = 0f;
            return;
        }

        if (kind == Kind.ControlBoothZone)
        {
            controller.NotifyReachedControlBooth();
            return;
        }

        if (kind == Kind.VanFinishZone)
        {
            if (!controller.IsBarrierRaised)
            {
                controller.NotifyVanBarrierStillDown();
            }
            else if (KeyInput.InteractPressed())
            {
                controller.TryTriggerFinish();
            }
            return;
        }

        if (!controller.CanInteract(kind))
        {
            holdProgress = 0f;
            return;
        }

        if (kind == Kind.Generator)
        {
            if (KeyInput.InteractHeld())
            {
                float dur = controller.GeneratorHoldDuration;
                holdProgress += Time.deltaTime / Mathf.Max(0.2f, dur);
                if (holdProgress >= 1f)
                {
                    holdProgress = 0f;
                    controller.ActivateGenerator(transform.position);
                }
            }
            else
            {
                holdProgress = 0f;
            }
        }
        else if (KeyInput.InteractPressed())
        {
            if (kind == Kind.KeycardReader)
                controller.TryInsertKeycard();
            else if (kind == Kind.BoomGateLever)
                controller.RaiseBoomGate();
        }
    }

    void OnGUI()
    {
        if (!inRange || controller == null || PlayerController.InputLocked || Camera.main == null) return;
        if (kind == Kind.ControlBoothZone) return;

        if (kind == Kind.VanFinishZone)
        {
            if (!controller.IsBarrierRaised || controller.CurrentStage == BlockpostController.Stage.Completed)
                return;
            string prompt = controller.GetPromptFor(kind, 0f);
            if (!string.IsNullOrEmpty(prompt))
                UIStyleHelper.DrawWorldPrompt(transform.position, prompt, 54f);
            return;
        }

        if (!controller.CanInteract(kind)) return;

        string p = controller.GetPromptFor(kind, holdProgress);
        if (!string.IsNullOrEmpty(p))
            UIStyleHelper.DrawWorldPrompt(transform.position, p, 54f);
    }
}
