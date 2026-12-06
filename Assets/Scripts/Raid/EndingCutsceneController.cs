using UnityEngine;

/// <summary>
/// Hook for the future Timeline escape cutscene.
/// Subscribes to BlockpostController.OnBlockpostCompleted and immediately opens EndingScreen for now.
/// </summary>
public class EndingCutsceneController : MonoBehaviour
{
    [Header("Configuration (ScriptableObject)")]
    public CreditsData creditsData;

    void OnEnable()
    {
        BlockpostController.OnBlockpostCompleted += PlayEnding;
    }

    void OnDisable()
    {
        BlockpostController.OnBlockpostCompleted -= PlayEnding;
    }

    /// <summary>
    /// Entry point for the ending sequence. Replace body with Timeline PlayableDirector later.
    /// </summary>
    public void PlayEnding()
    {
        EndingScreen.Show(creditsData);
    }
}
