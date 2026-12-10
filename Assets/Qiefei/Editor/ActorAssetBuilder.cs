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
    public static class ActorAssetBuilder
    {
        const string Actors = "Assets/Qiefei/Actors/";
        public const string Catalog = "Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset";
        internal static readonly string[] Roles = { "HeroPenguin", "SnowBatter", "Elephant", "Giraffe", "Runner", "RelayPenguin" };

        [MenuItem("Qiefei/角色动画/生成缺失的预制件")]
        public static void Generate()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var entries = new List<ActorPrefabCatalog.Entry>();
                foreach (var role in Roles)
                {
                    string path = Actors + role + "/" + role + ".prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (!prefab)
                    {
                        var root = new GameObject(role);
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
                        try
                        {
                            Create(role, root);
                            prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                            if (!prefab) throw new InvalidOperationException("Cannot save " + path);
                        }
                        finally { Object.DestroyImmediate(root); }
                    }
                    ConnectStates((AnimatorController)prefab.GetComponent<Animator>().runtimeAnimatorController);
                    entries.Add(new ActorPrefabCatalog.Entry { id = role, prefab = prefab });
                }
                var catalog = AssetDatabase.LoadAssetAtPath<ActorPrefabCatalog>(Catalog);
                if (!catalog)
                {
                    catalog = ScriptableObject.CreateInstance<ActorPrefabCatalog>();
                    AssetDatabase.CreateAsset(catalog, Catalog);
                }
                catalog.actors = entries.ToArray();
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                Debug.Log("QIEFEI_ACTORS_READY " + entries.Count);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        [MenuItem("Qiefei/角色动画/检查角色资产")]
        public static void Validate()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ActorPrefabCatalog>(Catalog);
            if (!catalog || catalog.actors.Length != Roles.Length) throw new InvalidOperationException("Missing six roles in " + Catalog);
            foreach (string role in Roles)
            {
                var prefab = catalog.Find(role);
                var rig = prefab.GetComponent<Animator>();
                var skin = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
                if (!rig || rig.applyRootMotion || !skin || !skin.sharedMaterial || !skin.sharedMesh ||
                    skin.bones.Length < 2 || skin.sharedMesh.bindposes.Length != skin.bones.Length ||
                    skin.sharedMesh.GetBlendShapeIndex("Compression") < 0 || skin.sharedMesh.GetBlendShapeIndex("Extension") < 0)
                    throw new InvalidOperationException(role + ": incomplete model, skin or root-motion configuration.");
                var controller = rig.runtimeAnimatorController as AnimatorController;
                if (!controller) throw new InvalidOperationException(role + ": missing controller.");
                var machine = controller.layers[0].stateMachine;
                foreach (string name in ActorClipAuthoring.States(role))
                {
                    var state = Array.Find(machine.states,s => s.state.name == name).state;
                    var clip = state ? state.motion as AnimationClip : null;
                    if (!clip || !Array.Exists(machine.anyStateTransitions,edge => edge.destinationState == state) ||
                        !Array.Exists(AnimationUtility.GetCurveBindings(clip), b => b.propertyName == "blendShape.Compression"))
                        throw new InvalidOperationException(role + ": incomplete action " + name);
                }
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
                    case "SnowBatter": Part("Bat", SnowBatterVisual.Bat); break;
                    case "Elephant": Part("UpperTrunk", ElephantVisual.UpperTrunk); Part("LowerTrunk", ElephantVisual.LowerTrunk); break;
                    case "Giraffe": Part("Neck", GiraffeVisual.Neck); Part("Head", GiraffeVisual.Head); break;
                    case "Runner":
                        Part("LegA", RunnerVisual.Leg); Part("LegB", RunnerVisual.Leg);
                        Part("Sleeve", RunnerVisual.Sleeve); Part("Palm", RunnerVisual.Palm); break;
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
                case "HeroPenguin": return HeroPenguinVisual.Body;
                case "SnowBatter": return SnowBatterVisual.Body;
                case "Elephant": return ElephantVisual.Body;
                case "Giraffe": return GiraffeVisual.Body;
                case "Runner": return RunnerVisual.Body;
                default: return RelayPenguinVisual.Body;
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

        static void RigBody(Mesh mesh, SkinnedMeshRenderer skin, Transform hips, Transform spine, Transform wing, bool penguin)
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
            if (!Array.Exists(controller.parameters,p => p.name == ActorAnimator.Action))
                controller.AddParameter(ActorAnimator.Action, AnimatorControllerParameterType.Int);
            var graph = controller.layers[0].stateMachine;
            foreach (var child in graph.states)
            {
                if (!Enum.TryParse(child.state.name, out ActorPose pose)) continue;
                if (Array.Exists(graph.anyStateTransitions, t => t.destinationState == child.state)) continue;
                var edge = graph.AddAnyStateTransition(child.state);
                edge.hasExitTime = false;
                edge.canTransitionToSelf = false;
                edge.duration = 0;
                edge.AddCondition(AnimatorConditionMode.Equals, (int)pose, ActorAnimator.Action);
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
            return controller;
        }
    }
}
