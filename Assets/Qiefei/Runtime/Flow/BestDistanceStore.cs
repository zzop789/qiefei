using UnityEngine;

namespace Qiefei
{
    // Owns the existing local-save key. Proof runs keep their best in memory and never touch a player's record.
    internal sealed class BestDistanceStore
    {
        const string BestKey = "qiefei.demo.best.v1";
        readonly bool persist;
        internal float Best { get; private set; }

        internal BestDistanceStore(bool persist)
        {
            this.persist = persist;
            Best = persist ? PlayerPrefs.GetFloat(BestKey, 0f) : 0f;
        }

        internal void RecordFinish(RunFrame previous, RunFrame frame)
        {
            if (frame.Phase != RunPhase.Finished || previous.Phase == RunPhase.Finished || frame.Distance <= Best) return;
            Best = frame.Distance;
            if (!persist) return;
            PlayerPrefs.SetFloat(BestKey, Best);
            PlayerPrefs.Save();
        }
    }
}
