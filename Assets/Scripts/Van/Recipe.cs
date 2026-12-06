using System.Collections.Generic;
using UnityEngine;

// One workbench recipe: inputs (item + count) -> output (item + count).
// Create via: Right click in Project > Create > DeadQuiet > Recipe
[CreateAssetMenu(menuName = "DeadQuiet/Recipe", fileName = "NewRecipe")]
public class Recipe : ScriptableObject
{
    [System.Serializable]
    public class Ingredient
    {
        public ItemData item;
        public int count = 1;
    }

    public string displayName = "Recipe";
    public List<Ingredient> inputs = new List<Ingredient>();
    public ItemData output;
    public int outputCount = 1;
}
