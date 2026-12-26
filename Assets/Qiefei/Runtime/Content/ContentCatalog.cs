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
        // 美术可在同一目录替换整张图集，两个版本共用同一组 UV 和材质入口。
        [SerializeField, InspectorName("追逐图集（1024 × 1024）")] Texture2D chaseArt;
        [SerializeField, InspectorName("追逐路线与冲刺着色器")] Shader chaseIce;
        [SerializeField, InspectorName("拖尾与尾流环")]
        private FlightWakeSettings flightWake = new FlightWakeSettings();
        [SerializeField, InspectorName("镜头与撞击反馈")]
        private FlightCameraSettings flightCamera = new FlightCameraSettings();

        public Material StageMaterial => stageMaterial;
        public Material WakeMaterial => wakeMaterial;
        public Font HudFont => hudFont;
        public Texture2D ChaseArt => chaseArt;
        public Shader ChaseIce => chaseIce;
        public FlightWakeSettings FlightWake => flightWake;
        public FlightCameraSettings FlightCamera => flightCamera;
    }
}
