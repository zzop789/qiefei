using System;

namespace Qiefei
{
    // A round receives one disconnected copy of the approved settings.
    [Serializable]
    public sealed class RoundTuning
    {
        public FlightSettings Flight = new FlightSettings();
        public CourseSettings Course = new CourseSettings();
        public RelayProfile[] Animals = {
            new RelayProfile(30, 1.55f, 0.72f, 44, 20),
            new RelayProfile(20, 1.32f, 1.35f, 31, 18),
            new RelayProfile(25, 1.34f, 0.72f, 9, 22),
            new RelayProfile(25, 0.90f, 1.00f, 0, 0)
        };
        public float[] Gains = { 0.42f, 0.24f, 0.54f, 0.30f, 0.37f, 0.32f, 0.75f };

        public RelayProfile Animal(AnimalKind kind) => Animals[(int)kind - 1];
    }

    [Serializable]
    public sealed class CourseSettings
    {
        public float FirstMin = 10, FirstMax = 14, GapMin = 12, GapMax = 20;
    }

    [Serializable]
    public sealed class RelayProfile
    {
        public float Weight, Radius, HoldSeconds, LaunchDegrees, LaunchSpeed;
        public RelayProfile(float weight, float radius, float hold, float angle, float speed)
        {
            Weight = weight; Radius = radius; HoldSeconds = hold; LaunchDegrees = angle; LaunchSpeed = speed;
        }
    }

    // Indices in [FirstNear, EndNear) include all possible actor anchors in the queried interval.
    public interface ICourseBounds { int EndNear(float x); }

    public interface IRelayCourse
    {
        RelayProfile Profile(AnimalKind kind);
        void ParkPenguin(int index, float x);
        void ResetActors();
    }
}

