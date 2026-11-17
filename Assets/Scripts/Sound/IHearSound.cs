using UnityEngine;

public interface IHearSound
{
    Vector2 ListenerPosition { get; }
    void OnHearSound(Vector2 soundOrigin, float soundRadius);
}
