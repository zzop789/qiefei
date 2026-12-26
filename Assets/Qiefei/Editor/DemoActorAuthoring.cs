using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Qiefei
{
    // Creates native assets for the six actors from the project's existing painted meshes. Existing prefabs are kept.
    internal static class DemoActorAuthoring
    {
        const string Actors = "Assets/Qiefei/Actors/";
        enum DemoPose { Idle, Drop, Impact, Tumble, Glide, Caught, Slide, Charge, Swing, Miss, Recover, Catch, Coil, Release, Sweep, Run, Carry, Stack }
        const string Parameter = "Action";

        // Explicit one-off migration of the six original samples. Never touch the selected roster or third-party assets.
        public static void MigrateSamples()
        {
            foreach (string role in ActorAssetBuilder.Roles)
            {
                string path = Actors + role + "/" + role + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab || prefab.GetComponent<ActorArtTemplate>()) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    BindSample(role, root);
                    ActorAssetBuilder.ValidateTemplate(role, root);
                    if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new InvalidOperationException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            ActorAssetBuilder.Validate();
            Debug.Log("QIEFEI_DEMO_TEMPLATES_READY");
        }

        [MenuItem("Qiefei/角色动画/仅补建缺失的示例预制件")]
        public static void Generate()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (string role in ActorAssetBuilder.Roles)
                {
                    string path = Actors + role + "/" + role + ".prefab";
                    if (System.IO.File.Exists(path)) continue;
                    var root = new GameObject(role);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                    try
                    {
                        Create(role, root);
                        BindSample(role, root);
                        if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new InvalidOperationException(path);
                    }
                    finally { Object.DestroyImmediate(root); }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static void BindSample(string role, GameObject root)
        {
            var art = root.AddComponent<ActorArtTemplate>();
            art.role = role;
            art.modelRoot = root.transform;
            art.animator = root.GetComponent<Animator>();
            art.mode = ActorMotionMode.Controller;
            art.actionParameter = Parameter;
            var states = ActorClipAuthoring.States(role);
            int i = 0;
            art.actions = Array.ConvertAll(ActorArtTemplate.RequiredActions(role), action =>
            {
                var state = states[i++];
                return new ActorActionBinding {
                    action = action, statePath = "Base Layer." + state,
                    parameterValue = (int)Enum.Parse(typeof(DemoPose), state)
                };
            });
            Transform Socket(Transform parent, string name, Vector3 point)
            {
                var socket = Group(parent, name);
                socket.localPosition = point;
                return socket;
            }
            var t = root.transform;
            ActorReachDriver Rig(ActorReachDriver.Constraint type, string tip, string first = null)
            {
                var driver = root.AddComponent<ActorReachDriver>();
                driver.constraint = type;
                // 象鼻、长颈和野人手臂在自由阶段均有独立动画，接住后才交给挂点。
                driver.onlyWhileHolding = type == ActorReachDriver.Constraint.TwoLinks || type == ActorReachDriver.Constraint.Neck;
                driver.tip = t.Find(tip);
                driver.first = first != null ? t.Find(first) : null;
                return driver;
            }
            switch (role)
            {
                case "HeroPenguin":
                    // Bind only when reconstructing the bundled rig. Artists can omit this optional driver.
                    root.AddComponent<HeroWingPose>().wing = t.Find("Torso/RootBone/Wing");
                    art.bodyOrigin = Socket(t, "BodyOrigin", Vector3.zero);
                    art.beak = Socket(t.Find("Torso/RootBone/Spine"), "Beak", new Vector3(.72f,.075f,-.025f));
                    art.back = Socket(t, "Back", new Vector3(-.1f,.33f,0));
                    art.foot = Socket(t, "Foot", new Vector3(-.6f,-.26f,0));
                    break;
                case "SnowBatter":
                    art.offset = new Vector3(-.49f, 0, .01f);
                    art.grip = Rig(ActorReachDriver.Constraint.Aim, "Bat").tip;
                    break;
                case "Elephant":
                    art.offset = new Vector3(-1.47f, 0, .1f);
                    var trunk = Rig(ActorReachDriver.Constraint.TwoLinks, "LowerTrunk", "UpperTrunk");
                    trunk.shoulder = new Vector3(1.04f, 1.65f, -.13f);
                    trunk.bend = new Vector3(.02f, -.48f);
                    trunk.curl = new Vector3(-.52f, .23f);
                    trunk.heldBend = new Vector3(.98f, .86f, -.35f);
                    art.grip = Socket(trunk.tip, "Grip", Vector3.right);
                    break;
                case "Runner":
                    art.offset = new Vector3(-.63f, 0, .1f);
                    var arm = Rig(ActorReachDriver.Constraint.TwoLinks, "Palm", "Sleeve");
                    arm.shoulder = new Vector3(.14f, 1.34f, -.24f);
                    arm.bend = new Vector3(.035f, -.16f);
                    art.grip = Socket(arm.tip, "Grip", Vector3.right);
                    break;
                case "Giraffe":
                    art.offset = new Vector3(-1.05f, 0, .1f);
                    var head = Rig(ActorReachDriver.Constraint.Neck, "Head", "Neck");
                    head.shoulder = new Vector3(.38f, 1.68f);
                    head.joint = new Vector3(-.48f, .19f);
                    art.grip = head.tip;
                    break;
                case "RelayPenguin":
                    art.offset = new Vector3(0, .27f, .1f);
                    art.heldOffset = new Vector3(-.10f, 0, 0);
                    art.back = Socket(t, "Back", new Vector3(0,.33f,0));
                    break;
            }
        }

        static void Create(string role, GameObject root)
        {
            string dir = Actors + role + "/Model/";
            using (var palette = new ArcticPalette())
            {
                var actor = root.transform;
                var torso = Group(actor, "Torso");
                var hips = Group(torso, "RootBone");
                var spine = Group(hips, "Spine");
                var wing = Group(hips, "Wing");
                bool penguin = role.EndsWith("Penguin", StringComparison.Ordinal);
                spine.localPosition = penguin ? new Vector3(.1f, 0, 0) : Vector3.up * .8f;
                wing.localPosition = new Vector3(-.15f, 0, -.23f);
                var skin = Group(torso, "Skin").gameObject.AddComponent<SkinnedMeshRenderer>();
                var renderers = new List<Renderer> { skin };
                var atlas = new ArcticMesh(palette);
                Body(role)(atlas);
                Mesh mesh = atlas.Finish(role + " body");
                RigBody(mesh, skin, hips, spine, wing, penguin);
                if (role == "HeroPenguin") DemoHeroPenguinRecipe.AddStruggle(mesh, palette);
                skin.sharedMesh = Store(mesh, dir + "Body.asset");
                skin.localBounds = new Bounds(skin.sharedMesh.bounds.center, skin.sharedMesh.bounds.size * 1.65f);

                void Part(string name, Action<ArcticMesh> recipe)
                {
                    var build = new ArcticMesh(palette);
                    recipe(build);
                    var part = Group(actor, name);
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh = Store(build.Finish(name), dir + name + ".asset");
                    renderers.Add(part.gameObject.AddComponent<MeshRenderer>());
                }
                switch (role)
                {
                    case "SnowBatter": Part("Bat", DemoSnowBatterRecipe.Bat); break;
                    case "Elephant": Part("UpperTrunk", DemoElephantRecipe.UpperTrunk); Part("LowerTrunk", DemoElephantRecipe.LowerTrunk); break;
                    case "Giraffe": Part("Neck", DemoGiraffeRecipe.Neck); Part("Head", DemoGiraffeRecipe.Head); break;
                    case "Runner":
                        Part("LegA", DemoRunnerRecipe.Leg); Part("LegB", DemoRunnerRecipe.Leg);
                        Part("Sleeve", DemoRunnerRecipe.Sleeve); Part("Palm", DemoRunnerRecipe.Palm); break;
                }

                palette.Upload();
                var texture = Store(Object.Instantiate(palette.Atlas), dir + "Palette.asset");
                var material = new Material(palette.Material) { name = role + " paint" };
                material.SetTexture("_BaseMap", texture);
                material = Store(material, dir + "Paint.mat");
                foreach (var renderer in renderers)
                {
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }

            var controller = BuildController(role);
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            // Author the prefab rest pose as well as its animation so the Project preview shows the limbs.
            ActorClipAuthoring.SetRestPose(role, root.transform);
        }

        static Transform Group(Transform parent, string name) => ArcticStage.Group(parent, name);

        static Action<ArcticMesh> Body(string role)
        {
            switch (role)
            {
                case "HeroPenguin": return DemoHeroPenguinRecipe.Body;
                case "SnowBatter": return DemoSnowBatterRecipe.Body;
                case "Elephant": return DemoElephantRecipe.Body;
                case "Giraffe": return DemoGiraffeRecipe.Body;
                case "Runner": return DemoRunnerRecipe.Body;
                default: return DemoRelayPenguinRecipe.Body;
            }
        }

        // Assets are stable by path on retries after an interrupted bake; artists can replace any saved mesh or clip.
        internal static T Store<T>(T value, string path) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing) { Object.DestroyImmediate(value); return existing; }
            AssetDatabase.CreateAsset(value, path);
            return value;
        }

        internal static void RigBody(Mesh mesh, SkinnedMeshRenderer skin, Transform hips, Transform spine, Transform wing, bool penguin)
        {
            var bones = new[] { hips, spine, wing };
            var poses = new Matrix4x4[bones.Length];
            for (int i = 0; i < poses.Length; i++)
                poses[i] = bones[i].worldToLocalMatrix * skin.transform.localToWorldMatrix;
            var vertices = mesh.vertices;
            var weights = new BoneWeight[vertices.Length];
            var squash = new Vector3[vertices.Length];
            var stretch = new Vector3[vertices.Length];
            float height = Mathf.Max(.3f, mesh.bounds.size.y);
            for (int i = 0; i < vertices.Length; ++i)
            {
                Vector3 p = vertices[i];
                float high = penguin ? Mathf.InverseLerp(-.2f,.54f,p.x) : Mathf.InverseLerp(.38f,1.75f,p.y);
                float fin = penguin ? Mathf.InverseLerp(-.23f,-.34f,p.z) * Mathf.InverseLerp(.06f,-.28f,p.x) : 0;
                weights[i] = new BoneWeight { boneIndex0=0, boneIndex1=1, boneIndex2=2,
                    weight0=(1-high)*(1-fin), weight1=high*(1-fin), weight2=fin };
                float t = Mathf.InverseLerp(mesh.bounds.min.y, mesh.bounds.max.y, p.y);
                float belly = Mathf.Sin(t * Mathf.PI);
                squash[i] = new Vector3(p.x * .17f * belly, -height * .23f * t, p.z * .22f * belly);
                stretch[i] = new Vector3(-p.x * .08f * belly, height * .14f * t, -p.z * .1f * belly);
            }
            mesh.boneWeights = weights;
            mesh.bindposes = poses;
            mesh.AddBlendShapeFrame("Compression", 100, squash, null, null);
            mesh.AddBlendShapeFrame("Extension", 100, stretch, null, null);
            skin.bones = bones;
            skin.rootBone = hips;
        }

        // The same Action parameter drives Any State transitions in the inspector and the sampled gameplay pose.
        static void ConnectStates(AnimatorController controller)
        {
            if (!Array.Exists(controller.parameters,p => p.name == Parameter))
                controller.AddParameter(Parameter, AnimatorControllerParameterType.Int);
            var graph = controller.layers[0].stateMachine;
            foreach (var child in graph.states)
            {
                if (!Enum.TryParse(child.state.name, out DemoPose pose)) continue;
                if (Array.Exists(graph.anyStateTransitions, t => t.destinationState == child.state)) continue;
                var edge = graph.AddAnyStateTransition(child.state);
                edge.hasExitTime = false;
                edge.canTransitionToSelf = false;
                edge.duration = 0;
                edge.AddCondition(AnimatorConditionMode.Equals, (int)pose, Parameter);
            }
        }

        static AnimatorController BuildController(string role)
        {
            string dir = Actors + role + "/Animation/";
            string path = dir + role + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller) return controller;
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            int i = 0;
            foreach (string state in ActorClipAuthoring.States(role))
            {
                var clip = Store(ActorClipAuthoring.Clip(role, state), dir + state + ".anim");
                var node = machine.AddState(state, new Vector3(290 + (i%2)*195, 45 + (i/2)*80));
                node.motion = clip;
                if (i++ == 0) machine.defaultState = node;
            }
            ConnectStates(controller);
            return controller;
        }
    }
}
