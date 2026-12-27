using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Qiefei
{
    // Flow: semantic action -> prefab binding -> paused controller or a manually evaluated clip graph.
    // The wrapper receives gameplay placement. Animator and animated model transforms remain below it.
    internal sealed class ActorAnimator : IDisposable
    {
        internal Transform Root { get; }
        internal ActorArtTemplate Template { get; }
        internal Vector3 BodyOffset { get; }
        readonly ActorPoseDriver[] drivers;
        readonly ActorClipSampler clips;
        ActorAction lastAction;
        float lastTime = -1;

        internal ActorAnimator(string role, Transform parent, ActorPrefabCatalog catalog)
        {
            var source = catalog.Find(role);
            Root = ArcticStage.Group(parent, role + " placement");
            var instance = UnityEngine.Object.Instantiate(source, Root, false);
            Template = instance.GetComponent<ActorArtTemplate>();
            if (!Template) throw new InvalidOperationException(role + " 缺少 ActorArtTemplate");
            drivers = instance.GetComponents<ActorPoseDriver>();
            if (Template.bodyOrigin)
                BodyOffset = Root.InverseTransformPoint(Template.bodyOrigin.position);
            Prepare(Template);
            if (Template.mode == ActorMotionMode.Clips) clips = new ActorClipSampler(Template);
        }

        internal static void Prepare(ActorArtTemplate art)
        {
            var animator = art.animator;
            // Stop nested auto-players on this instance, including legacy clips shipped with imported props.
            foreach (var child in art.GetComponentsInChildren<Animator>(true))
                if (child != animator || art.mode == ActorMotionMode.Static) child.enabled = false;
            foreach (var legacy in art.GetComponentsInChildren<Animation>(true)) legacy.enabled = false;
            if (art.mode == ActorMotionMode.Static) return;
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = 0;
        }

        internal void Sample(ActorAction action, float time01)
        {
            if (Template.mode == ActorMotionMode.Static) return;
            if (!Template.animator.isActiveAndEnabled) { ResetPose(); return; }
            time01 = Mathf.Clamp01(time01);
            if (lastAction == action && lastTime == time01) return;
            var binding = Require(Template, action);
            if (clips != null) clips.Sample(binding, time01);
            else PlayState(Template, binding, time01);
            lastAction = action;
            lastTime = time01;
        }

        static ActorActionBinding Require(ActorArtTemplate art, ActorAction action) =>
            art.Binding(action) ?? throw new InvalidOperationException(art.name + " 缺少动作 " + action);

        static void PlayState(ActorArtTemplate art, ActorActionBinding binding, float time01)
        {
            var animator = art.animator;
            if (!string.IsNullOrEmpty(art.actionParameter)) animator.SetInteger(art.actionParameter, binding.parameterValue);
            // Only layers addressed by the template participate. Preserve unrelated decorative layer weights.
            foreach (var slot in art.actions)
                if (slot.layer > 0 && slot.layer != binding.layer) animator.SetLayerWeight(slot.layer, 0);
            if (binding.layer > 0) animator.SetLayerWeight(binding.layer, 1f);
            animator.Play(binding.statePath, binding.layer, time01);
            animator.Update(0);
            // 速度为零仍会重写控制骨。对象池复用时 Unity 可能重建图，按当前实例关闭自动求值。
            var graph = animator.playableGraph;
            if (graph.IsValid() && graph.GetTimeUpdateMode() != DirectorUpdateMode.Manual)
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        }

#if UNITY_EDITOR
        // The preview owns the prepared instance and keeps its clip graph for the
        // lifetime of that instance, just as a pooled runtime actor does.
        internal static void SampleTemplate(ActorArtTemplate art, ActorAction action, float time01, ActorClipSampler sampler)
        {
            if (art.mode == ActorMotionMode.Static) return;
            var binding = Require(art, action);
            time01 = Mathf.Clamp01(time01);
            if (art.mode == ActorMotionMode.Clips) sampler.Sample(binding, time01);
            else PlayState(art, binding, time01);
        }
#endif

        // Pass optional post-clip motion to prefab drivers without imposing a bone layout on replacements.
        internal void Contact(Vector3 target, Vector3 origin, float progress, bool holding, float wingStroke = 0,
                              float gripFade = 0, float approachWeight = 0, float approachHeight = 0)
        {
            if (drivers.Length == 0) return;
            Vector3 Local(Vector3 p) => Template.transform.InverseTransformPoint(Root.parent.TransformPoint(p));
            var contact = new ActorContact(Local(target), Local(origin), progress, holding, wingStroke, gripFade,
                approachWeight, approachHeight);
            foreach (var driver in drivers)
                if (driver.isActiveAndEnabled) driver.PrepareContact(contact);
            foreach (var driver in drivers)
                if (driver.isActiveAndEnabled) driver.Apply(contact);
        }

        internal void Rescue(float clock, float buried)
        {
            foreach (var driver in drivers)
                if (driver.isActiveAndEnabled) driver.ApplyRescue(clock, buried);
        }

        internal void ResetPose()
        {
            lastTime = -1;
            foreach (var driver in drivers) driver.ResetPose();
        }

        public void Dispose() => clips?.Dispose();
    }

    // One graph per pooled clip template. Mixing all bindings at zero weight restores unkeyed channels on a switch.
    internal sealed class ActorClipSampler : IDisposable
    {
        PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly ActorActionBinding[] bindings;
        int active = -1;

        internal ActorClipSampler(ActorArtTemplate art)
        {
            bindings = art.actions;
            graph = PlayableGraph.Create(art.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, bindings.Length);
            for (int i = 0; i < bindings.Length; i++)
            {
                var input = AnimationClipPlayable.Create(graph, bindings[i].clip);
                input.SetApplyFootIK(false);
                mixer.ConnectInput(i, input, 0, 0);
            }
            AnimationPlayableOutput.Create(graph, "Pose", art.animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        internal void Sample(ActorActionBinding binding, float time01)
        {
            if (active >= 0) mixer.SetInputWeight(active, 0);
            active = Array.IndexOf(bindings, binding);
            mixer.SetInputWeight(active, 1);
            mixer.GetInput(active).SetTime(binding.clip.length * time01);
            graph.Evaluate(0);
        }

        public void Dispose() { if (graph.IsValid()) graph.Destroy(); }
    }
}
