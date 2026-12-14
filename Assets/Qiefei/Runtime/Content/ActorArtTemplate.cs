using System;
using UnityEngine;

namespace Qiefei
{
    // Gameplay vocabulary only. A controller's layer, state names and optional parameter belong to its prefab.
    public enum ActorAction
    {
        Idle, Drop, Impact, Tumble, Glide, Caught, Slide, Charge, Swing, Miss, Recover, Catch, Hold, Release
    }

    public enum ActorMotionMode { Controller, Clips, Static }

    [Serializable]
    public sealed class ActorActionBinding
    {
        public ActorAction action;
        [Tooltip("含图层和子状态机的完整路径，例如 Flight.Air.Soar")]
        public string statePath;
        [Min(0)] public int layer;
        public AnimationClip clip;
        public int parameterValue;
    }

    // Flow: GameAssets.Actors -> catalog prefab -> ActorAnimator. All references are local to this prefab.
    [DisallowMultipleComponent]
    public sealed class ActorArtTemplate : MonoBehaviour
    {
        public string role;
        public ActorMotionMode mode = ActorMotionMode.Static;
        public Transform modelRoot;
        public Animator animator;
        [Tooltip("选填。仅在控制器需要一个整数动作参数时填写。")]
        public string actionParameter;
        public ActorActionBinding[] actions = Array.Empty<ActorActionBinding>();

        [Tooltip("相对规则锚点的外观校正，单位为米。主角使用旋转前的局部坐标。")]
        public Vector3 offset;
        [Tooltip("接力企鹅叠滑时逐渐叠加的视觉位置修正。")]
        public Vector3 heldOffset;
        [Tooltip("主角在绑定姿势下的躯干中心。留空使用模板原点。")]
        public Transform bodyOrigin;
        public Transform beak, back;
        [Tooltip("主角在被抱住时提供给接力末端的目标。留空时使用规则中心。接力角色可用其标记实际末端。")]
        public Transform grip;
        public Transform foot, trail;

        public ActorActionBinding Binding(ActorAction action)
        {
            if (actions != null)
                foreach (var binding in actions)
                    if (binding != null && binding.action == action) return binding;
            return null;
        }

        public static ActorAction[] RequiredActions(string role)
        {
            switch (role)
            {
                case "HeroPenguin":
                    return new[] { ActorAction.Drop, ActorAction.Impact, ActorAction.Tumble, ActorAction.Glide, ActorAction.Caught, ActorAction.Slide };
                case "SnowBatter":
                    return new[] { ActorAction.Idle, ActorAction.Charge, ActorAction.Swing, ActorAction.Miss, ActorAction.Recover };
                case "Elephant": case "Giraffe": case "Runner": case "RelayPenguin":
                    return new[] { ActorAction.Idle, ActorAction.Catch, ActorAction.Hold, ActorAction.Release, ActorAction.Recover };
                default: throw new ArgumentException("未知角色 " + role, nameof(role));
            }
        }
    }
}
