using UnityEngine;

public enum CameraSceneType
{
    Raid = 0,
    Van = 1,
    Map = 2
}

// Per-scene-type camera orthographic scale, zoom range, and follow smoothness (ScriptableObject).
[CreateAssetMenu(fileName = "CameraSettings", menuName = "DeadQuiet/Camera Settings")]
public class CameraSettings : ScriptableObject
{
    public CameraSceneType sceneType = CameraSceneType.Raid;

    [Header("Orthographic Scale")]
    [Tooltip("Default orthographic size (Raid ~6 => ~22x12 tiles at 16:9; Van ~4 => ~14x8 tiles)")]
    public float defaultOrthographicSize = 6f;
    public float minOrthographicSize = 5f;
    public float maxOrthographicSize = 8f;

    [Header("Mouse Wheel Zoom")]
    public bool allowMouseWheelZoom = true;
    public float zoomStep = 0.8f;
    public float zoomSmoothSpeed = 10f;

    [Header("Follow")]
    public float followSmoothSpeed = 10f;
    public float zOffset = -10f;

    [Header("Bounds & Clamping")]
    [Tooltip("Padding added around calculated Tilemap bounds (0 = exact Tilemap edge)")]
    public float boundsPadding = 0f;
    [Tooltip("Max world units camera shake is allowed to exceed scene bounds")]
    public float shakeBoundsOverflow = 0.25f;
    [Tooltip("Dark camera background color matching the scene")]
    public Color backgroundColor = new Color(0.04f, 0.04f, 0.06f, 1f);
}
