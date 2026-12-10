using UnityEngine;

namespace Qiefei
{
    // Runtime/Content/Resources/QiefeiContent.asset owns the shared, serialized references.
    public sealed class ContentCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("Shared URP material cloned by the runtime stage.")]
        private Material stageMaterial = null;
        [SerializeField, Tooltip("Transparent vertex-colour material shared by the flight wake lines.")]
        private Material wakeMaterial = null;
        [SerializeField, Tooltip("Font used for the in-game Chinese HUD.")]
        private Font hudFont = null;

        public Material StageMaterial => stageMaterial;
        public Material WakeMaterial => wakeMaterial;
        public Font HudFont => hudFont;
    }
}
