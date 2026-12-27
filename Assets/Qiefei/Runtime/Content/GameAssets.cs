using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: HUD / stage -> catalog -> imported project asset. Callers own any runtime clones.
    public static class GameAssets
    {
        public const string CatalogKey = "QiefeiContent";
        private static ContentCatalog catalog;

        // Unity invalidates unloaded references. Resolve again if the catalog was released between scenes.
        public static ContentCatalog Catalog
        {
            get
            {
                if (!catalog) catalog = Resources.Load<ContentCatalog>(CatalogKey);
                if (!catalog) throw new InvalidOperationException("Missing Resources/" + CatalogKey + ".asset.");
                return catalog;
            }
        }

        static ActorPrefabCatalog actors;
        public static ActorPrefabCatalog Actors
        {
            get
            {
                if (!actors) actors = Resources.Load<ActorPrefabCatalog>("QiefeiActors");
                if (!actors) throw new InvalidOperationException("Missing Resources/QiefeiActors.asset.");
                return actors;
            }
        }

        public static Material StageMaterial => Require(Catalog.StageMaterial, nameof(ContentCatalog.StageMaterial));
        public static Shader WinterLight => Require(Catalog.WinterLight, nameof(ContentCatalog.WinterLight));
        public static Material WakeMaterial => Require(Catalog.WakeMaterial, nameof(ContentCatalog.WakeMaterial));
        public static Font HudFont => Require(Catalog.HudFont, nameof(ContentCatalog.HudFont));
        public static AudioClip FlightMusic => Require(Catalog.FlightMusic, nameof(ContentCatalog.FlightMusic));
        // Calls: 只共享导入资源。运行时材质由使用它的 HUD 创建和释放。
        public static Texture2D ChaseArt => Require(Catalog.ChaseArt, nameof(ContentCatalog.ChaseArt));
        public static Shader ChaseIce => Require(Catalog.ChaseIce, nameof(ContentCatalog.ChaseIce));

        public static Texture2D RescueBadge => Require(Catalog.RescueBadge, nameof(ContentCatalog.RescueBadge));
        public static Texture2D NodeFlag(int rank) => Require(Catalog.NodeFlag(rank), nameof(ContentCatalog.NodeFlag));

        private static T Require<T>(T asset, string field) where T : UnityEngine.Object
        {
            if (!asset) throw new InvalidOperationException(CatalogKey + ".asset is missing " + field + ".");
            return asset;
        }
    }
}
