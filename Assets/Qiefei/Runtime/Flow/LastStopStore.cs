using UnityEngine;

namespace Qiefei
{
    // Flow: a naturally settled normal round -> its actual resting place -> the NEXT round's frozen target.
    // This record is independent of the best distance and of the ten-round statistics, which count misses.
    internal sealed class LastStopStore
    {
        const string Key = "qiefei.last-snow-stop.v1";
        readonly bool persist;
        float saved, origin;
        bool eligible, simulated;
        internal float Target { get; private set; }
        // A first natural finish teaches the meaning of the mark on the next attempt.
        internal float SettledMetres { get; private set; }

        // No editor audition or automated player proof can read or write a person's saved landmark.
        internal LastStopStore(bool persist)
        {
            this.persist = persist;
            if (persist) saved = Valid(PlayerPrefs.GetFloat(Key));
        }

        static float Valid(float value) => value > 0f && value < float.PositiveInfinity ? value : 0f;

        // The pivot's starting X is also RunDistance's origin. Rebase the saved metres for each new shot.
        internal void Begin(float launchX, float preview)
        {
            origin = launchX;
            float test = Valid(preview);
            Target = test > 0f ? test : saved;
            SettledMetres = 0f;
            simulated = test > 0f;
            eligible = !simulated;
        }

        // Switching practice during a pause disqualifies the whole attempt even if the switch is undone.
        internal void ExcludeAttempt() => eligible = false;

        internal void Observe(RunFrame previous, RunFrame frame, bool regular)
        {
            // Match RecentRounds: changing a seed while still ready does not taint a later normal shot.
            // A simulated landmark stays isolated even if practice is unlocked before the first press.
            if (previous.Phase == RunPhase.Ready) eligible = regular && !simulated;
            eligible &= regular;
            if (!eligible || previous.Phase == RunPhase.Finished || frame.Phase != RunPhase.Finished) return;
            eligible = false;
            // Do not use the score high-water mark: a carrier can move the pivot back after a forward excursion.
            float stop = Valid(frame.X - origin);
            if (stop == 0f) return;
            saved = stop;
            SettledMetres = stop;
            if (!persist) return;
            PlayerPrefs.SetFloat(Key, saved);
            PlayerPrefs.Save();
        }
    }
}
