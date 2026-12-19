using System;

namespace Qiefei
{
    // The primary button has one unambiguous meaning on each committed frame.
    public enum StuntAction { None, WingFlap, BellyHop }

    // Flow: PenguinRun clips each rotation at the first contact, then publishes this value with RunFrame.
    // The bank survives handoffs. Only the current flight owns the incomplete turn and the spending lock.
    public struct StuntState
    {
        public const int Cost = 100;
        const double Circle = 2 * Math.PI;
        double radians;
        int direction, heldAcrossCatch;

        public int Points { get; private set; }
        public int Turns { get; private set; }
        public int Flaps { get; private set; }
        public int Hops { get; private set; }
        public float TurnFraction => (float)(radians / Circle);
        public int TurnDirection => direction;
        public bool NeedsNewTilt => heldAcrossCatch != 0;
        public bool SpentThisFlight { get; private set; }
        public StuntAction Available { get; private set; }
        public StuntAction LastUse { get; private set; }
        public float UsedAt { get; private set; }
        public float FilledAt { get; private set; }

        // Continue to steer normally across a handoff. A held key must be lifted or changed to earn again.
        internal void ObserveTilt(float tilt)
        {
            if (heldAcrossCatch != 0 && tilt * heldAcrossCatch <= 0) heldAcrossCatch = 0;
        }

        // Calls: ResolveTravel before Catch/Land. Only actual reversal breaks the turn. Braking or
        // releasing the control still lets existing angular momentum finish it in the same direction.
        internal bool Rotate(float delta, float inputAcceleration, float time)
        {
            if (SpentThisFlight || NeedsNewTilt || delta == 0) return false;
            if (delta * direction < 0) ClearArc();
            if (direction == 0)
            {
                if (delta * inputAcceleration <= 0) return false;
                direction = delta > 0 ? 1 : -1;
            }
            radians += delta * direction;
            if (radians < Circle) return false;
            radians -= Circle;
            Turns++;
            if (Points == Cost) return false;
            Points = Cost;
            FilledAt = time;
            return true;
        }

        internal void ClearArc()
        {
            direction = 0;
            radians = 0;
        }

        // No carry, stack or release animation contributes rotation. The next launch is eligible again.
        internal void OnCatch(float tilt)
        {
            ClearArc();
            SpentThisFlight = false;
            heldAcrossCatch = Math.Sign(tilt);
        }

        // The HUD reads this same decision. Reject a flap at the ceiling and a jump after sliding stops.
        internal void Offer(RunPhase phase, float lockRemaining, float heightLeft, float vx, float vy)
        {
            Available = StuntAction.None;
            if (Points != Cost) return;
            if (phase == RunPhase.Flight && lockRemaining <= 0 && (heightLeft > .05f || vy < 0))
                Available = StuntAction.WingFlap;
            else if (phase == RunPhase.Slide && Math.Abs(vx) >= .025f)
                Available = StuntAction.BellyHop;
        }

        // Spend once on the input edge. A jump or flap cannot recharge itself before another catch.
        internal StuntAction Spend(float time)
        {
            if (Available == StuntAction.None) return StuntAction.None;
            LastUse = Available;
            if (LastUse == StuntAction.WingFlap) Flaps++; else Hops++;
            UsedAt = time;
            SpentThisFlight = true;
            Points = 0;
            Available = StuntAction.None;
            ClearArc();
            return LastUse;
        }
    }
}
