// Item.cs
// Simple data class for inventory items.
// No namespace – matches the rest of the project (global scope).

using UnityEngine;

[System.Serializable]
public class Item
{
    public string name;
    public int count = 1;
    public Sprite icon; // optional, can be null if no sprite assigned.

    public Item() { }
    public Item(string name, int count = 1)
    {
        this.name = name;
        this.count = count;
    }

    // Helper for displaying in UI
    public string DisplayName => count > 1 ? $"{name} x{count}" : name;
}
