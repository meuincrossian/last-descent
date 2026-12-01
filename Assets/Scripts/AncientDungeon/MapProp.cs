using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Marker on every map prop so gameplay code can query what it is.</summary>
    public class MapProp : MonoBehaviour
    {
        public string baseName;
        public PropCategory category;
        public bool destructible;
        public bool explosive;
    }
}
