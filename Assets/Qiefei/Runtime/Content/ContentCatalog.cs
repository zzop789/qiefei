using UnityEngine;

namespace Qiefei
{
    // Runtime/Content/Resources/QiefeiContent.asset owns the shared, serialized references.
    public sealed class ContentCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("Shared URP material cloned by the runtime stage.")]
        private Material stageMaterial = null;
        [SerializeField, Tooltip("Font used for the in-game Chinese HUD.")]
        private Font hudFont = null;

        public Material StageMaterial => stageMaterial;
        public Font HudFont => hudFont;
    }
}
