using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("Qiefei.Rules.Tests")]

namespace Qiefei
{
    // Flow: final transitions -> bounded local history -> end-card medians. No input, seed, identity
    // or replay trace is persisted. Practice, automated proof and cancelled attempts are excluded.
    internal sealed class RecentRounds
    {
        internal const int Capacity = 10;
        const string Key = "qiefei.long-course.recent.v1";
        readonly bool persist;
        readonly List<Sample> entries = new List<Sample>(Capacity);
        readonly float[] scratch = new float[Capacity];
        bool eligible;

        [Serializable] struct Sample { public float Metres, Seconds; }
        [Serializable] sealed class Saved { public Sample[] Items; }

        internal int Count => entries.Count;
        internal float MedianMetres { get; private set; }
        internal float MedianSeconds { get; private set; }

        // Play Mode keeps an in-memory history and never reads a player's saved sample.
        internal RecentRounds(bool persist)
        {
            this.persist = persist;
            if (persist && PlayerPrefs.HasKey(Key)) Restore(PlayerPrefs.GetString(Key));
        }

        // Invalidate the complete attempt when practice is enabled during a pause.
        internal void ExcludeAttempt() => eligible = false;

        internal bool Observe(RunFrame before, RunFrame after, bool standardRound)
        {
            if (before.Phase == RunPhase.Ready) eligible = standardRound;
            eligible &= standardRound;
            if (!eligible || before.Phase == after.Phase ||
                after.Phase != RunPhase.Finished && after.Phase != RunPhase.Miss) return false;
            eligible = false;
            // A miss is a completed zero-metre attempt. A retry before settlement is not a sample.
            Sample result = new Sample {
                Metres = after.Phase == RunPhase.Miss ? 0 : after.Distance, Seconds = after.Time
            };
            if (!Valid(result)) return false;
            if (Count == Capacity) entries.RemoveAt(0);
            entries.Add(result);
            Refresh();
            if (persist)
            {
                PlayerPrefs.SetString(Key, Serialize());
                PlayerPrefs.Save();
            }
            return true;
        }

        // The two medians are independent. Keep chronological order for eviction and persistence.
        void Refresh()
        {
            for (int i = 0; i < Count; i++) scratch[i] = entries[i].Metres;
            MedianMetres = Median();
            for (int i = 0; i < Count; i++) scratch[i] = entries[i].Seconds;
            MedianSeconds = Median();
        }

        float Median()
        {
            if (Count == 0) return 0;
            Array.Sort(scratch, 0, Count);
            return .5f * scratch[(Count - 1) / 2] + .5f * scratch[Count / 2];
        }

        static bool Valid(Sample s) => s.Metres >= 0 && s.Metres < float.PositiveInfinity &&
            s.Seconds > 0 && s.Seconds < float.PositiveInfinity;

        internal string Serialize() => JsonUtility.ToJson(new Saved { Items = entries.ToArray() });

        // Malformed local data must neither break play nor replace a healthy in-memory window.
        internal void Restore(string json)
        {
            Sample[] saved;
            try { saved = JsonUtility.FromJson<Saved>(json)?.Items; }
            catch (ArgumentException) { return; }
            if (saved == null || saved.Length > Capacity || !Array.TrueForAll(saved, Valid)) return;
            entries.Clear();
            entries.AddRange(saved);
            Refresh();
        }
    }
}
