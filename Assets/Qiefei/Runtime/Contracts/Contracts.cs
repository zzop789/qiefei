namespace Qiefei
{
    // Shared vocabulary at the simulation boundary. No Unity types cross into Rules.
    // Append phases so recorded numeric values from older players retain their meaning.
    public enum RunPhase { Ready, Drop, Flight, Slide, Held, Stacked, Miss, Finished, Charging }
    public enum AnimalKind { None, Elephant, Runner, Giraffe, Penguin }
    public enum SurfaceKind { Ice, Snow, Powder }
    // 保持历史回放的事件编号。冲刺只改变已有风层，不能当成新一次击球。
    public enum EventKind { Swing, Hit, Miss, Land, Catch, Release, Finish, StuntReady, WingFlap, BellyHop, SnowBurst }

    // Flow: App captures button edges once and samples tilt for each fixed step.
    public struct RunInput
    {
        // A fresh primary edge starts a strike or requests the action offered on the previous snapshot.
        public bool Pressed, Released;
        public float Tilt;
    }

    // Contact anchor of an actor in world metres. Index stays stable as its view is recycled.
    public struct ActorSpec
    {
        public int Index;
        public AnimalKind Kind;
        public float X, Y, Radius;
    }

    public interface ICourse
    {
        // Index may grow indefinitely. ActorAt returns the moving anchor at run time.
        ActorSpec ActorAt(int index, float time);
        int FirstNear(float x);
        SurfaceKind SurfaceAt(float x);
    }

    // Immutable by convention after publication. Angles are radians from +X, CCW positive.
    public struct RunFrame
    {
        public RunPhase Phase;
        public float Time, PhaseTime, X, Y, Vx, Vy, Angle, Omega;
        public float Distance, Charge, Swing, Area, LockRemaining, Impact;
        // ShotTime runs from press through contact (or ground). FallTime starts at release.
        // LineDegrees points from the moving bat tip to the pivot. Only Launch* describe a hit.
        public bool ChargeReturning;
        public float ShotTime, FallTime, SwingDelay, LineDegrees, LaunchSpeed, LaunchDegrees;
        // Most recent free-flight substep. Angular quantities are radians; drag is a positive m/s².
        public float AttackAngle, InputAcceleration, AlignmentAcceleration, DampingAcceleration, DragAcceleration;
        public bool CeilingContact;
        public bool GravityFree;
        // The score remains the high-water distance. This bank is local to one run.
        public StuntState Stunts;
        // Flow: 计分确认到达 -> 一次性推进 -> 镜头、风声和小地图共读。
        public ChaseState Chase;
        public int HolderIndex;
        public AnimalKind HolderKind;
        public SurfaceKind Surface;
    }

    public struct RunEvent
    {
        public EventKind Kind;
        public AnimalKind Animal;
        public float Strength;
        public RunEvent(EventKind kind, AnimalKind animal = AnimalKind.None, float strength = 1f)
        { Kind = kind; Animal = animal; Strength = strength; }
    }
}
