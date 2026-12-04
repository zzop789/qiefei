using System;
using UnityEngine;

namespace Qiefei
{
    // Stable names bridge the course actors and editable native prefabs without a scene dependency.
    public sealed class ActorPrefabCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public string id; public GameObject prefab; }
        public Entry[] actors = Array.Empty<Entry>();
        public GameObject Find(string id)
        {
            foreach (var item in actors)
                if (item.id == id && item.prefab != null) return item.prefab;
            throw new InvalidOperationException("Missing actor prefab in QiefeiActors: " + id);
        }
    }
}
