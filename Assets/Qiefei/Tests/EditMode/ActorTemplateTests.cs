using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Qiefei.Tests
{
    // Flow: external prefab -> editor wrapper -> isolated catalog -> the same validation used by builds.
    public sealed class ActorTemplateTests
    {
        const string Role = "Elephant";
        const string Sample = "Assets/Qiefei/Actors/Elephant/Elephant.prefab";

        // The first editor repaint happens before Unity has drawn the dynamically baked surface.
        [Test]
        public void FirstPreviewFrameHasRealSkinBoundsAndRestoresSourceVisibility()
        {
            var root = PrefabUtility.LoadPrefabContents("Assets/Qiefei/Actors/HeroPenguin/Standard/StandardPenguin.prefab");
            try
            {
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
                using (var preview = new ActorPreviewSkin(root))
                {
                    var bounds = preview.Refresh();
                    Assert.That(skin.forceRenderingOff, Is.True);
                    Assert.That(bounds.size.x, Is.GreaterThan(1.1f));
                    Assert.That(bounds.size.y, Is.GreaterThan(.4f));
                    Assert.That(preview.Refresh().size, Is.EqualTo(bounds.size));
                }
                Assert.That(skin.forceRenderingOff, Is.False);
                Assert.That(root.GetComponentInChildren<MeshRenderer>(), Is.Null);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void OptionalSocketMatchingPreservesArtistChoicesAndSkipsDuplicates()
        {
            var saved = PrefabUtility.LoadPrefabContents("Assets/Qiefei/Actors/HeroPenguin/Standard/StandardPenguin.prefab");
            try
            {
                var template = saved.GetComponent<ActorArtTemplate>();
                var expected = template.beak;
                template.back = template.foot;
                template.beak = null;
                template.trail = null;
                var duplicate = new GameObject("SO_Trail");
                SceneManager.MoveGameObjectToScene(duplicate, saved.scene);
                duplicate.transform.SetParent(saved.transform, false);
                Assert.That(ActorTemplateEditor.FillStandardSockets(template), Is.EqualTo(1));
                Assert.That(template.beak, Is.SameAs(expected));
                Assert.That(template.trail, Is.Null);
                Assert.That(template.back, Is.SameAs(template.foot));
                Assert.That(ActorTemplateEditor.FillStandardSockets(template), Is.Zero);
            }
            finally { PrefabUtility.UnloadPrefabContents(saved); }
        }

        [Test]
        public void PinFollowsNestedOffsetSocketUnderRotatedScaledParents()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("External rig");
                SceneManager.MoveGameObjectToScene(root, scene);
                var pin = root.AddComponent<ActorReachDriver>();
                pin.constraint = ActorReachDriver.Constraint.Pin;
                root.transform.rotation = Quaternion.Euler(0, 22, 15);
                pin.tip = new GameObject("Effector").transform;
                SceneManager.MoveGameObjectToScene(pin.tip.gameObject, scene);
                pin.tip.SetParent(root.transform, false);
                pin.tip.localScale = new Vector3(.8f, 1.8f, 1);
                pin.tip.localRotation = Quaternion.Euler(0, 0, 31);
                pin.pinSocket = new GameObject("Mouth").transform;
                SceneManager.MoveGameObjectToScene(pin.pinSocket.gameObject, scene);
                pin.pinSocket.SetParent(pin.tip, false);
                pin.pinSocket.localPosition = new Vector3(.5f, .2f, 0);
                pin.ValidateRig();
                var target = new ActorContact(new Vector3(3, 4, .1f), Vector3.zero, .5f, true);
                pin.Apply(target);
                pin.Apply(target);
                Assert.That(Vector3.Distance(pin.pinSocket.position, root.transform.TransformPoint(target.Target)), Is.LessThan(.0001f));
                pin.pinSocket = root.transform;
                Assert.Throws<InvalidOperationException>(() => pin.ValidateRig());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        // Only the temporary folder and preview scene belong to this test. Never overwrite the source or live roster.
        [Test]
        public void WrapsPlainMeshWithoutEditingSourceOrReplacingOtherRoles()
        {
            string guid = AssetDatabase.CreateFolder("Assets", "QiefeiWrapper_" + Guid.NewGuid().ToString("N"));
            string folder = AssetDatabase.GUIDToAssetPath(guid);
            Assert.That(folder, Does.StartWith("Assets/QiefeiWrapper_"));
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                SceneManager.MoveGameObjectToScene(model, scene);
                Object.DestroyImmediate(model.GetComponent<Collider>());
                var source = PrefabUtility.SaveAsPrefabAsset(model, folder + "/External.prefab");
                var sourceBytes = System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(source));
                Assert.Throws<InvalidOperationException>(() => ActorAssetBuilder.ValidateTemplate(Role, source));

                var live = GameAssets.Actors;
                var catalog = Object.Instantiate(live);
                AssetDatabase.CreateAsset(catalog, folder + "/Roster.asset");
                string output = folder + "/Wrapped.prefab";
                var wrapped = ActorTemplateEditor.CreateTemplate(source, Role, output, catalog);
                Assert.That(wrapped, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(output)));
                Assert.That(catalog.Find(Role), Is.SameAs(wrapped));
                Assert.That(live.Find(Role), Is.Not.SameAs(wrapped));
                foreach (var entry in live.actors)
                    if (entry.id != Role) Assert.That(catalog.Find(entry.id), Is.SameAs(entry.prefab));

                var art = wrapped.GetComponent<ActorArtTemplate>();
                Assert.That(art.mode, Is.EqualTo(ActorMotionMode.Static));
                Assert.That(art.role, Is.EqualTo(Role));
                Assert.That(art.modelRoot.IsChildOf(wrapped.transform), Is.True);
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(art.modelRoot.gameObject), Is.SameAs(source));
                ActorAssetBuilder.ValidateTemplate(Role, wrapped);
                Assert.Throws<InvalidOperationException>(() => ActorTemplateEditor.CreateTemplate(source, Role, output, catalog));
                Assert.That(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(source)), Is.EqualTo(sourceBytes));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                AssetDatabase.DeleteAsset(folder);
            }
        }

        // Mutate only the isolated prefab contents so a failing case cannot leave a broken binding in the project.
        [TestCase("missing action")]
        [TestCase("duplicate action")]
        [TestCase("role mismatch")]
        [TestCase("missing animator")]
        [TestCase("inactive animator parent")]
        [TestCase("empty material slot")]
        [TestCase("no visible renderer")]
        [TestCase("unknown state")]
        [TestCase("unknown layer")]
        [TestCase("unknown parameter")]
        [TestCase("missing clip")]
        [TestCase("external anchor")]
        [TestCase("external animator")]
        public void RejectsInvalidTemplateBeforeEnteringPlay(string defect)
        {
            var root = PrefabUtility.LoadPrefabContents(Sample);
            try
            {
                ActorAssetBuilder.ValidateTemplate(Role, root);
                var art = root.GetComponent<ActorArtTemplate>();
                var hold = art.Binding(ActorAction.Hold);
                var external = AssetDatabase.LoadAssetAtPath<GameObject>(Sample);
                switch (defect)
                {
                    case "missing action": art.actions = Array.Empty<ActorActionBinding>(); break;
                    case "duplicate action":
                        Array.Resize(ref art.actions, art.actions.Length + 1);
                        art.actions[art.actions.Length - 1] = hold;
                        break;
                    case "role mismatch": art.role = "Runner"; break;
                    case "missing animator": art.animator = null; break;
                    case "inactive animator parent":
                        var group = new GameObject("Dormant");
                        var rig = new GameObject("Rig");
                        SceneManager.MoveGameObjectToScene(group, root.scene);
                        SceneManager.MoveGameObjectToScene(rig, root.scene);
                        group.transform.SetParent(root.transform, false);
                        rig.transform.SetParent(group.transform, false);
                        var nested = rig.AddComponent<Animator>();
                        nested.applyRootMotion = false;
                        nested.runtimeAnimatorController = art.animator.runtimeAnimatorController;
                        art.animator = nested;
                        group.SetActive(false);
                        break;
                    case "empty material slot":
                        var surface = root.GetComponentInChildren<Renderer>();
                        surface.sharedMaterials = new[] { surface.sharedMaterial, null };
                        break;
                    case "no visible renderer":
                        foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.forceRenderingOff = true;
                        break;
                    case "unknown state": hold.statePath = "Base Layer.Gone"; break;
                    case "unknown layer": hold.layer = 99; break;
                    case "unknown parameter": art.actionParameter = "Gone"; break;
                    case "missing clip":
                        // Prove a controller-free clip setup is valid, then break only the Hold binding.
                        art.mode = ActorMotionMode.Clips;
                        art.animator.runtimeAnimatorController = null;
                        art.actionParameter = "";
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Qiefei/Actors/Elephant/Animation/Coil.anim");
                        foreach (var slot in art.actions) slot.clip = clip;
                        ActorAssetBuilder.ValidateTemplate(Role, root);
                        hold.clip = null;
                        break;
                    case "external anchor": art.grip = external.transform; break;
                    case "external animator": art.animator = external.GetComponentInChildren<Animator>(); break;
                    default: Assert.Fail(defect); break;
                }
                Assert.Throws<InvalidOperationException>(() => ActorAssetBuilder.ValidateTemplate(Role, root), defect);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Synchronized layers reuse another layer's graph and cannot be addressed like independent actions.
        [Test]
        public void RejectsDirectMappingToSynchronizedLayer()
        {
            var root = PrefabUtility.LoadPrefabContents(Sample);
            var temporary = new AnimatorController();
            try
            {
                var art = root.GetComponent<ActorArtTemplate>();
                var controller = (AnimatorController)art.animator.runtimeAnimatorController;
                temporary.parameters = controller.parameters;
                temporary.layers = new[] { controller.layers[0], new AnimatorControllerLayer { name = "Copy", syncedLayerIndex = 0 } };
                art.actionParameter = "";
                art.animator.runtimeAnimatorController = temporary;
                art.Binding(ActorAction.Hold).layer = 1;
                var error = Assert.Throws<InvalidOperationException>(() => ActorAssetBuilder.ValidateTemplate(Role, root));
                Assert.That(error.Message, Does.Contain("同步层"));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                Object.DestroyImmediate(temporary);
            }
        }

        // Reusing one foreign clip in several slots should issue one actionable warning without blocking binding.
        [Test]
        public void UnmatchedGenericPathsAreAdvisory()
        {
            var root = PrefabUtility.LoadPrefabContents(Sample);
            var clip = new AnimationClip { name = "ForeignRig" };
            try
            {
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("Unrelated/Tip", typeof(Transform),
                    "m_LocalPosition.y"), AnimationCurve.Linear(0, 0, 1, 1));
                var art = root.GetComponent<ActorArtTemplate>();
                art.mode = ActorMotionMode.Clips;
                foreach (var slot in art.actions) slot.clip = clip;
                LogAssert.Expect(LogType.Warning, new Regex("ForeignRig.*曲线路径"));
                ActorAssetBuilder.ValidateTemplate(Role, root);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                Object.DestroyImmediate(clip);
            }
        }
    }
}
