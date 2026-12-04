using System.Collections.Generic;
using UnityEngine;

namespace Qiefei
{
    internal enum ActorPose { Idle, Drop, Impact, Tumble, Glide, Caught, Slide, Charge, Swing, Miss, Recover, Catch, Coil, Release, Sweep, Run, Carry, Stack }

    // The game clock samples editable Animator states. Pausing and replays therefore sample identical poses.
    internal sealed class ActorAnimator
    {
        static ActorPrefabCatalog catalog;
        internal const string Action = "Action";
        static readonly int ActionHash = Animator.StringToHash(Action);
        static readonly Dictionary<string,(int index,int path)> states = BuildStateTable();
        static Dictionary<string,(int index,int path)> BuildStateTable()
        {
            var table = new Dictionary<string,(int,int)>();
            foreach (ActorPose pose in System.Enum.GetValues(typeof(ActorPose)))
            {
                string name = pose.ToString();
                table.Add(name,((int)pose,Animator.StringToHash("Base Layer." + name)));
            }
            return table;
        }
        readonly Animator animator;
        int lastState;
        float lastTime = -1;
        internal Transform Root => animator.transform;

        internal ActorAnimator(string role, Transform parent)
        {
            if (!catalog) catalog = Resources.Load<ActorPrefabCatalog>("QiefeiActors");
            if (!catalog) throw new System.InvalidOperationException("Missing required Resources/QiefeiActors.asset");
            var instance = Object.Instantiate(catalog.Find(role), parent, false);
            animator = instance.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.speed = 0f;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        internal void Sample(string state, float progress)
        {
            if (!animator.isActiveAndEnabled) { ResetPose(); return; }
            var binding = states[state];
            int stateHash = binding.path;
            if (lastState == stateHash && lastTime == progress) return;
            if (lastState != stateHash) animator.SetInteger(ActionHash, binding.index);
            lastState = stateHash;
            lastTime = progress;
            animator.Play(stateHash, 0, Mathf.Clamp01(progress));
            animator.Update(0);
        }

        internal void ResetPose() { lastState = 0; lastTime = -1; }
    }
}
