using UnityEngine;

namespace Qiefei
{
    // Runtime/Content/Resources/QiefeiContent.asset owns the shared, serialized references.
    public sealed class ContentCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("Shared URP material cloned by the runtime stage.")]
        private Material stageMaterial = null;
        [SerializeField, InspectorName("冬日天空与山岚")] Shader winterLight;
        [SerializeField, Tooltip("Transparent vertex-colour material shared by the flight wake lines.")]
        private Material wakeMaterial = null;
        [SerializeField, Tooltip("Font used for the in-game Chinese HUD.")]
        private Font hudFont = null;
        [SerializeField, InspectorName("背景音乐"), Tooltip("循环播放的立体声曲目。和回合计时、风声及接力音效独立。")]
        AudioClip flightMusic;
        // 美术可在同一目录替换整张图集，两个版本共用同一组 UV 和材质入口。
        [SerializeField, InspectorName("追逐图集（1024 × 1024）")] Texture2D chaseArt;
        [SerializeField, InspectorName("追逐路线与冲刺着色器")] Shader chaseIce;
        // 从普通到高阶排列。地面、卷起、地图与面板都通过这里解析旗面。
        [SerializeField, InspectorName("节点旗面（每五面升一级）"), Tooltip("带透明通道的 4:3 旗布，左侧贴旗杆。可单独更换各个级别。")]
        Texture2D[] nodeFlags;
        [SerializeField, InspectorName("场景旗布着色器")] Shader flagCloth;
        [SerializeField, InspectorName("地面旗与卷飞")] WorldFlagSettings worldFlags = new WorldFlagSettings();
        [SerializeField, InspectorName("伙伴救援标志")] Texture2D rescueBadge;
        // 调整预制体外的公共气流，不要求替换角色带某一种粒子系统。
        [SerializeField, InspectorName("拖尾与自然气流")]
        private FlightWakeSettings flightWake = new FlightWakeSettings();
        [SerializeField, InspectorName("镜头与撞击反馈")]
        private FlightCameraSettings flightCamera = new FlightCameraSettings();

        public Material StageMaterial => stageMaterial;
        public Shader WinterLight => winterLight;
        public Material WakeMaterial => wakeMaterial;
        public Font HudFont => hudFont;
        public AudioClip FlightMusic => flightMusic;
        public Texture2D ChaseArt => chaseArt;
        public Shader ChaseIce => chaseIce;
        public Shader FlagCloth => flagCloth;
        public WorldFlagSettings WorldFlags => worldFlags;
        public Texture2D RescueBadge => rescueBadge;
        public int FlagKinds => nodeFlags?.Length ?? 0;
        // 短数组使用最后一张旗面兜底，计数仍然按真实等级合并。
        public Texture2D NodeFlag(int rank) => FlagKinds == 0 ? null : nodeFlags[Mathf.Clamp(rank,0,FlagKinds-1)];
        public FlightWakeSettings FlightWake => flightWake;
        public FlightCameraSettings FlightCamera => flightCamera;
    }
}
