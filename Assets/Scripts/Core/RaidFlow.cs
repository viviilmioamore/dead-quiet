using UnityEngine;
using UnityEngine.SceneManagement;

// Scene names + loading helpers for the Van <-> Raid loop.
public static class RaidFlow
{
    public const string VanScene = "Van";
    public const string RaidScene = "Prototype";

    public static void LoadVan()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(VanScene);
    }

    public static void LoadRaid()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(RaidScene);
    }

    /// <summary>Loads the raid scene of a chosen building (falls back to the default raid scene).</summary>
    public static void LoadRaid(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(string.IsNullOrEmpty(sceneName) ? RaidScene : sceneName);
    }
}
