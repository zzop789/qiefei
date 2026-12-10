using System;
using UnityEngine;

namespace Qiefei
{
    // Published by the editor after all rows pass validation. A running round never shares mutable settings with the asset.
    public sealed class TuningCatalog : ScriptableObject
    {
        [SerializeField, HideInInspector] string snapshot, revision;
        public string Revision => revision;
        public RoundTuning OpenRound() => JsonUtility.FromJson<RoundTuning>(snapshot);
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

