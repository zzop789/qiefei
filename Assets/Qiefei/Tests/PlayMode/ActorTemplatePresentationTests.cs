#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Qiefei.Tests
{
    // Flow: real imported test prefabs -> injected roster -> production stage, including the off-screen relay pool.
    public sealed class ActorTemplatePresentationTests
    {
        // The window starts empty. Re-enter it to observe the same held actor recover and resume its idle state.
        sealed class OutsideWindow : ICourse, ICourseBounds
        {
            internal int VisibleIndex = -1;
            public int FirstNear(float x) => Math.Max(0, VisibleIndex);
            public int EndNear(float x) => VisibleIndex + 1;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
            public ActorSpec ActorAt(int index, float t) => new ActorSpec {
                Index = index, Kind = AnimalKind.Elephant, X = 6, Y = 1, Radius = .5f
            };
        }

        string folder;
        GameObject host;
        AnimationClip clip;

        // All curves, the controller and the nested prefabs live outside Resources. The game catalog is never edited.
        [UnityTest]
        public IEnumerator RenamedRigAndStaticBatterCanReplaceArtWithoutChangingTheRun()
        {
            string guid = AssetDatabase.CreateFolder("Assets", "QiefeiSkin_" + Guid.NewGuid().ToString("N"));
            folder = AssetDatabase.GUIDToAssetPath(guid);
            Assert.That(folder, Does.StartWith("Assets/QiefeiSkin_"));
            clip = new AnimationClip { name = "Flutter" };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Ribbon", typeof(Transform), "m_LocalPosition.y"),
                AnimationCurve.Linear(0, .125f, 1, 1.125f));
            AssetDatabase.CreateAsset(clip, folder + "/Flutter.anim");
            var roster = ScriptableObject.CreateInstance<ActorPrefabCatalog>();
            roster.actors = new[] {
                CreateEntry("HeroPenguin", ActorMotionMode.Clips),
                CreateEntry("SnowBatter", ActorMotionMode.Static),
                CreateEntry("Elephant", ActorMotionMode.Controller)
            };
            AssetDatabase.CreateAsset(roster, folder + "/Cast.asset");

            host = new GameObject("Swap test");
            var stage = host.AddComponent<ArcticStage>();
            var course = new OutsideWindow();
            var settings = new FlightSettings();
            stage.Initialize(course, settings, actors: roster);
            CompareWithUnrenderedRun(stage, course, settings);

            // Clip time must come from the snapshot, even for a mesh with no bones or blend shapes.
            float duration = new RoundTuning().Animal(AnimalKind.Elephant).HoldSeconds;
            var frame = new RunFrame { Phase = RunPhase.Held, Time = 3, PhaseTime = .6f * duration,
                HolderKind = AnimalKind.Elephant, HolderIndex = 18, X = 6.3f, Y = 1.3f };
            stage.Present(frame);
            var cast = host.GetComponentsInChildren<ActorArtTemplate>();
            Assert.That(cast, Has.Length.EqualTo(3));
            var batter = Array.Find(cast, a => a.mode == ActorMotionMode.Static);
            Assert.That(batter.GetComponentInChildren<Animator>(), Is.Null);
            Assert.That(batter.GetComponentInChildren<MeshRenderer>().enabled, Is.True);
            var hero = Array.Find(cast, a => a.mode == ActorMotionMode.Clips);
            var relay = Array.Find(cast, a => a.mode == ActorMotionMode.Controller);
            var accessories = relay.GetComponentsInChildren<Animator>(true);
            Assert.That(accessories, Has.Length.EqualTo(2));
            Assert.That(Array.Find(accessories, a => a != relay.animator).enabled, Is.False);
            Assert.That(relay.GetComponentInChildren<Animation>(true).enabled, Is.False);
            Assert.That(relay.animator.parameterCount, Is.Zero);
            Assert.That(relay.animator.GetCurrentAnimatorStateInfo(1).IsName("Show.Arch"), Is.True);
            var ribbon = relay.animator.transform.Find("Ribbon");
            float pose = ribbon.localPosition.y;
            Assert.That(pose, Is.EqualTo(.625f).Within(.002f));
            yield return null;
            stage.Present(frame);
            Assert.That(ribbon.localPosition.y, Is.EqualTo(pose).Within(.001f));

            // Reuse the same instance at a different index after the Animator has been deactivated.
            CheckAnimatedOrigin(stage, hero, settings);
            Assert.That(relay.gameObject.activeInHierarchy, Is.False);
            frame.Time = 4;
            frame.HolderIndex++;
            stage.Present(frame);
            Assert.That(relay.gameObject.activeInHierarchy, Is.True);
            Assert.That(ribbon.localPosition.y, Is.EqualTo(pose).Within(.001f));
            frame.PhaseTime = .8f * duration;
            stage.Present(frame);
            Assert.That(ribbon.localPosition.y, Is.EqualTo(.875f).Within(.002f));

            // Hold and release animate the same transform on an override layer. Idle must regain full control.
            course.VisibleIndex = frame.HolderIndex;
            frame = new RunFrame { Phase = RunPhase.Flight, HolderIndex = -1, Time = 4.1f, X = 6, Y = 2 };
            stage.Present(frame);
            frame.Time = 4.65f;
            stage.Present(frame);
            Assert.That(relay.animator.GetLayerWeight(1), Is.Zero.Within(.001f));
            Assert.That(relay.animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Rest"), Is.True);
            float idlePhase = Mathf.Repeat(frame.Time + course.VisibleIndex * .13f, 1);
            Assert.That(ribbon.localPosition.y, Is.EqualTo(.125f + idlePhase).Within(.002f));
        }

        // The imported rest offset is subtracted once. Subtracting the animated origin would cancel the keyed motion.
        static void CheckAnimatedOrigin(ArcticStage stage, ActorArtTemplate hero, FlightSettings settings)
        {
            for (int step = 1; step <= 2; step++)
            {
                float progress = step * .25f;
                var frame = new RunFrame { Phase = RunPhase.Flight, X = 7, Y = 3, Vx = 16, Angle = .6f,
                    Time = 3f + progress, Impact = 1f - progress, HolderIndex = -1 };
                stage.Present(frame);
                Assert.That(hero.bodyOrigin.localPosition.y, Is.EqualTo(.125f + progress).Within(.002f));
                var local = hero.offset - new Vector3(settings.PivotForward, settings.PivotUp, 0)
                    + Vector3.up * (progress * 1.5f);
                Vector2 expected = new Vector3(frame.X, frame.Y, 0)
                    + Quaternion.Euler(0, 0, frame.Angle * Mathf.Rad2Deg) * local;
                Assert.That(Vector2.Distance(hero.bodyOrigin.position, expected), Is.LessThan(.002f));
            }
            // The alternate trail socket is independent of the flight pivot and the animated body center.
            var line = stage.transform.Find("Expedition diorama/Flight wake/Trail core").GetComponent<LineRenderer>();
            Assert.That(line.enabled, Is.True);
            Assert.That(Vector2.Distance(line.GetPosition(0), hero.trail.position), Is.LessThan(.002f));
        }

        // Identical inputs drive two independent simulations. Only one shares its settings and snapshots with the stage.
        static void CompareWithUnrenderedRun(ArcticStage stage, OutsideWindow course, FlightSettings settings)
        {
            var baseline = new PenguinRun(new OutsideWindow(), new FlightSettings());
            var visible = new PenguinRun(course, settings);
            bool flew = false;
            // Include the full post-release drop plus more than one control-lock interval.
            for (int tick = 0; tick < 160; tick++)
            {
                var input = new RunInput { Pressed = tick == 0, Released = tick == 50, Tilt = tick > 80 ? -1 : 0 };
                baseline.Step(.02f, input);
                visible.Step(.02f, input);
                stage.Present(visible.Frame);
                Assert.That(visible.Frame, Is.EqualTo(baseline.Frame), "Skin changed rules at step " + tick);
                flew |= visible.Frame.Phase == RunPhase.Flight;
            }
            Assert.That(flew, Is.True);
        }

        // The imported root and Animator are separate transforms. No source node uses a bundled actor's name.
        ActorPrefabCatalog.Entry CreateEntry(string role, ActorMotionMode mode)
        {
            var root = new GameObject("Specimen");
            try
            {
                var art = root.AddComponent<ActorArtTemplate>();
                art.role = role;
                art.mode = mode;
                art.modelRoot = new GameObject("Container").transform;
                art.modelRoot.SetParent(root.transform, false);
                var rig = new GameObject("Imported rig");
                rig.transform.SetParent(art.modelRoot, false);
                var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mesh.name = "Ribbon";
                mesh.transform.SetParent(rig.transform, false);
                Object.DestroyImmediate(mesh.GetComponent<Collider>());
                if (role == "HeroPenguin")
                {
                    art.offset = new Vector3(.14f, -.08f, 0);
                    art.modelRoot.localPosition = new Vector3(.7f, -.29f, 0);
                    art.modelRoot.localScale = new Vector3(1, 1.5f, 1);
                    art.bodyOrigin = mesh.transform;
                    art.bodyOrigin.localPosition = Vector3.up * .125f;
                    art.trail = new GameObject("Streamer").transform;
                    art.trail.SetParent(mesh.transform, false);
                    art.trail.localPosition = Vector3.left * .4f;
                }
                if (mode != ActorMotionMode.Static)
                {
                    art.animator = rig.AddComponent<Animator>();
                    art.animator.applyRootMotion = false;
                    art.actions = Array.ConvertAll(ActorArtTemplate.RequiredActions(role),
                        action => new ActorActionBinding { action = action, clip = clip });
                    if (mode == ActorMotionMode.Controller) BindController(art);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, folder + "/" + mode + ".prefab");
                Assert.That(prefab, Is.Not.Null);
                return new ActorPrefabCatalog.Entry { id = role, prefab = prefab };
            }
            finally { Object.DestroyImmediate(root); }
        }

        // Use a nonzero layer and a non-default state. Playing the controller's entry state cannot satisfy the test.
        void BindController(ActorArtTemplate art)
        {
            var graph = AnimatorController.CreateAnimatorControllerAtPath(folder + "/Show.controller");
            graph.layers[0].stateMachine.AddState("Rest").motion = clip;
            graph.AddLayer("Show");
            var layers = graph.layers;
            layers[1].defaultWeight = 1;
            graph.layers = layers;
            var machine = graph.layers[1].stateMachine;
            foreach (var slot in art.actions)
            {
                slot.clip = null;
                if (slot.action == ActorAction.Idle)
                {
                    slot.statePath = "Base Layer.Rest";
                    continue;
                }
                string name = slot.action == ActorAction.Hold ? "Arch" : "Movement" + (int)slot.action;
                var state = machine.AddState(name);
                state.motion = clip;
                slot.layer = 1;
                slot.statePath = "Show." + name;
            }
            AssetDatabase.SaveAssetIfDirty(graph);
            art.animator.runtimeAnimatorController = graph;

            // Imported accessory controllers must not run on their own wall clock during a paused snapshot.
            new GameObject("Accessory", typeof(Animator)).transform.SetParent(art.modelRoot, false);
            new GameObject("Legacy prop", typeof(Animation)).transform.SetParent(art.modelRoot, false);
        }

        // Destroy all live instances before deleting their isolated source assets, including on assertion failures.
        [UnityTearDown]
        public IEnumerator RemoveTestArt()
        {
            if (host) Object.Destroy(host);
            yield return null;
            if (folder != null && folder.StartsWith("Assets/QiefeiSkin_", StringComparison.Ordinal))
                AssetDatabase.DeleteAsset(folder);
        }
    }
}
#endif
