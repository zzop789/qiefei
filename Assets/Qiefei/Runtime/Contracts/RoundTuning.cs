using System;

namespace Qiefei
{
    // A round receives one disconnected copy of the approved settings.
    [Serializable]
    public sealed class RoundTuning
    {
        public FlightSettings Flight = new FlightSettings();
        public CourseSettings Course = new CourseSettings();
        public CameraZoomTuning Camera = new CameraZoomTuning();
        // Presentation shares the published round boundary without changing any simulation inputs.
        public SnowTuning Snow = new SnowTuning();
        public RelayProfile[] Animals = {
            new RelayProfile(30, 1.55f, 0.56f, 37, 137),
            new RelayProfile(20, 1.32f, 1.02f, 28, 128),
            new RelayProfile(25, 1.34f, 0.54f, 9, 126),
            new RelayProfile(25, 0.90f, 0.84f, 0, 0)
        };
        public float[] Gains = { 0.42f, 0.24f, 0.54f, 0.30f, 0.37f, 0.32f, 0.75f };

        public RelayProfile Animal(AnimalKind kind) => Animals[(int)kind - 1];
    }

    [Serializable]
    public sealed class CourseSettings
    {
        // Flow: the first anchor is relative to launch. Each subsequent gap uses the same full interval.
        public float FirstMin = 52, FirstMax = 71, GapMin = 33, GapMax = 253;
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
