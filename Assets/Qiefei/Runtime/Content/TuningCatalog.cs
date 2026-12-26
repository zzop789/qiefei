using System;
using UnityEngine;

namespace Qiefei
{
    // Published by the editor after all rows pass validation. A running round never shares mutable settings with the asset.
    public sealed class TuningCatalog : ScriptableObject
    {
        [SerializeField, HideInInspector] string snapshot, revision;
        public string Revision => revision;
        // A pre-snow snapshot may still be open in the editor while the CSV is being migrated.
        public RoundTuning OpenRound()
        {
            var profile = JsonUtility.FromJson<RoundTuning>(snapshot);
            profile.Snow ??= new SnowTuning();
            // 兼容未带追逐组的整份旧快照，新值在数值工作台重新发布时固化。
            profile.Chase ??= new ChaseTuning();
            return profile;
        }
        public static TuningCatalog Load() => Resources.Load<TuningCatalog>("RoundTuning") ??
            throw new InvalidOperationException("缺少数值目录。请在 Qiefei → 数值工作台生成配置。");
#if UNITY_EDITOR
        public void Publish(RoundTuning value, string hash)
        {
            snapshot = JsonUtility.ToJson(value);
            revision = hash;
        }
#endif
    }
}

