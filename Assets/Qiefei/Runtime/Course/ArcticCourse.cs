using System;
using System.Collections.Generic;

namespace Qiefei
{
    // One seeded layout feeds physics and the camera. Asking about an old index consumes no random numbers.
    public sealed class ArcticCourse : ICourse, ICourseBounds, IRelayCourse
    {
        // Replay key: v3 samples the full gap interval at every distance, with two draws per anchor.
        public const int GeneratorVersion = 3;
        readonly List<ActorSpec> spawns = new List<ActorSpec>();
        readonly Dictionary<int, float> parked = new Dictionary<int, float>();
        readonly RoundTuning tuning;
        uint random;
        float maxOffset = 3.1f;
        public int Seed { get; }

        public ArcticCourse(int seed = 1, RoundTuning tuning = null)
        {
            Seed = seed;
            random = unchecked((uint)seed);
            this.tuning = tuning ?? new RoundTuning();
        }

        // Integer mixing makes the layout independent of UnityEngine.Random and platform RNG implementations.
        float Draw()
        {
            unchecked
            {
                uint z = (random += 0x9e3779b9u);
                z = (z ^ (z >> 16)) * 0x85ebca6bu;
                z = (z ^ (z >> 13)) * 0xc2b2ae35u;
                return ((z ^ (z >> 16)) >> 8) * (1f / 16777216f);
            }
        }

        public RelayProfile Profile(AnimalKind kind) => tuning.Animal(kind);

        public ActorSpec SpawnAt(int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            while (spawns.Count <= index) Append();
            return spawns[index];
        }

        void Append()
        {
            float total = 0;
            foreach (var animal in tuning.Animals) total += animal.Weight;
            float pick = Draw() * total;
            int species = 0;
            for (int i = 0; i < tuning.Animals.Length; i++)
            {
                if (tuning.Animals[i].Weight <= 0) continue;
                species = i;
                pick -= tuning.Animals[i].Weight;
                if (pick < 0) break;
            }
            var kind = (AnimalKind)(species + 1);
            int index = spawns.Count;
            var c = tuning.Course;
            float origin = index == 0 ? 0 : spawns[index - 1].X;
            // Keep drawing even for fixed gaps so changing spacing never rerolls the species sequence.
            float min = index == 0 ? c.FirstMin : c.GapMin;
            float max = index == 0 ? c.FirstMax : c.GapMax;
            float x = origin + min + (max - min) * Draw();
            float y = kind == AnimalKind.Elephant ? 2.05f : kind == AnimalKind.Giraffe ? 3.72f :
                kind == AnimalKind.Runner ? 1.42f : 0.54f;
            spawns.Add(new ActorSpec { Index = index, Kind = kind, X = x, Y = y, Radius = Profile(kind).Radius });
        }

        public ActorSpec ActorAt(int index, float time)
        {
            var actor = SpawnAt(index);
            if (actor.Kind == AnimalKind.Runner)
            {
                actor.X += 3.1f * (float)Math.Sin(time * 1.24f + index);
                actor.Y += 0.08f * (float)Math.Sin(time * 9f);
            }
            else if (parked.TryGetValue(index, out float x)) actor.X = x;
            return actor;
        }

        public void ParkPenguin(int index, float x)
        {
            var spawn = SpawnAt(index);
            if (spawn.Kind != AnimalKind.Penguin) return;
            parked[index] = x;
            maxOffset = Math.Max(maxOffset, Math.Abs(x - spawn.X));
        }

        public int FirstNear(float x) => LowerBound(x - maxOffset);
        public void ResetActors() { parked.Clear(); maxOffset = 3.1f; }
        public int EndNear(float x) => LowerBound(x + maxOffset + 0.001f);

        int LowerBound(float x)
        {
            while (spawns.Count == 0 || spawns[spawns.Count - 1].X < x) Append();
            int lo = 0, hi = spawns.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (spawns[mid].X < x) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        public SurfaceKind SurfaceAt(float x)
        {
            int band = Math.Max(0, (int)Math.Floor(x / 12f)) % 7;
            if (band == 1 || band == 2 || band == 5) return SurfaceKind.Ice;
            if (band == 4 || band == 6) return SurfaceKind.Powder;
            return SurfaceKind.Snow;
        }
    }
}
