using UnityEngine;

[CreateAssetMenu(fileName = "LevelCatalog", menuName = "Cam Tuzağı/Level Catalog")]
public class LevelCatalog : ScriptableObject
{
    [SerializeField] private LevelData[] levels;

    public int Count => levels != null ? levels.Length : 0;

    public LevelData Get(int index) => levels != null && index >= 0 && index < levels.Length ? levels[index] : null;
}
