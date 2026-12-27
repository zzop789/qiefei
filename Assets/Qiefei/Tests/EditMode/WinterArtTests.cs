using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Qiefei.Tests
{
    // 这些参数只约束随项目提供的六份可编辑样例，发布校验仍允许换用不同的骨架和动作系统。
    public sealed class WinterArtTests
    {
        [TestCase("HeroPenguin")]
        [TestCase("SnowBatter")]
        [TestCase("Elephant")]
        [TestCase("Giraffe")]
        [TestCase("Runner")]
        [TestCase("RelayPenguin")]
        public void PreviewClockPlaysLoopsAndPausesEveryRegisteredMotion(string id)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder(id) + id + ".prefab");
                var model = preview.InstantiatePrefabInScene(prefab).GetComponent<ActorArtTemplate>();
                ActorAnimator.Prepare(model);
                var clips = new System.Collections.Generic.List<AnimatorClipInfo>();
                foreach (var action in ActorArtTemplate.RequiredActions(id))
                {
                    var clock = new ActorPreviewClock();
                    ActorAnimator.SampleTemplate(model, action, clock.Phase, null);
                    int layer = model.Binding(action).layer;
                    var animator = model.animator;
                    float seconds = ActorPreviewClock.ControllerSeconds(animator, layer, clips, out var clip);
                    Assert.That(clip, Is.Not.Null, action.ToString());
                    Assert.That(seconds, Is.EqualTo(clip.length).Within(.001f));
                    clock.Toggle(8);
                    clock.Tick(8.25, seconds);
                    Assert.That(clock.Phase, Is.EqualTo(.25f).Within(.001f));
                    ActorAnimator.SampleTemplate(model, action, clock.Phase, null);
                    Assert.That(animator.GetCurrentAnimatorStateInfo(layer).normalizedTime, Is.EqualTo(.25f).Within(.001f));
                    clock.Tick(9.125, seconds);
                    Assert.That(clock.Phase, Is.EqualTo(.125f).Within(.001f));
                    clock.Toggle(9.125);
                    clock.Tick(20, seconds);
                    Assert.That(clock.Phase, Is.EqualTo(.125f).Within(.001f));
                    clock.Phase = .5f;
                    clock.Toggle(21);
                    clock.Tick(21.25, seconds);
                    Assert.That(clock.Phase, Is.EqualTo(.75f).Within(.001f));
                    Assert.That(animator.speed, Is.Zero);
                }
            }
            finally { preview.Cleanup(); }
        }

        [Test]
        public void PreviewClockPrefersFiniteStatesAndFallsBackToActualClipLength()
        {
            var clip = new AnimationClip();
            try
            {
                clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0, 0, .75f, 1));
                Assert.That(ActorPreviewClock.Seconds(2, clip), Is.EqualTo(2));
                foreach (float invalid in new[] { 0, -1, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    Assert.That(ActorPreviewClock.Seconds(invalid, clip), Is.EqualTo(.75f).Within(.001f));
                    Assert.That(ActorPreviewClock.Seconds(invalid, null), Is.EqualTo(1));
                }
            }
            finally { Object.DestroyImmediate(clip); }
        }

        static string Folder(string id) =>
            "Assets/Qiefei/Actors/" + id + (id == "HeroPenguin" ? "/Snowcap/" : "/Aurora/");

        [TestCase("HeroPenguin")]
        [TestCase("SnowBatter")]
        [TestCase("Elephant")]
        [TestCase("Giraffe")]
        [TestCase("Runner")]
        [TestCase("RelayPenguin")]
        public void WrapperHoldsItsOwnImportedGeometryMaterialAndActions(string id)
        {
            string path = Folder(id) + id;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            ActorAssetBuilder.ValidateTemplate(id, prefab);
            var art = prefab.GetComponent<ActorArtTemplate>();
            var skin = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
            Assert.That(AssetDatabase.GetAssetPath(skin.sharedMesh), Is.EqualTo(path + ".fbx"));
            Assert.That(skin.bones, Has.Length.GreaterThanOrEqualTo(7));
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(1));
            Assert.That(skin.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null);
            Assert.That(art.mode, Is.EqualTo(ActorMotionMode.Controller));
            var brief = ArtBriefCatalog.Inspect(path + ".prefab", prefab, id);
            foreach (var driver in prefab.GetComponents<ActorPoseDriver>())
                Assert.That(brief.driver, Does.Contain(driver.GetType().Name));
            var actions = art.animator.runtimeAnimatorController.animationClips;
            Assert.That(actions.Distinct().Count(), Is.EqualTo(ActorArtTemplate.RequiredActions(id).Length));
            var copy = Object.Instantiate(prefab);
            var mesh = new Mesh();
            try
            {
                var model = copy.GetComponent<ActorArtTemplate>();
                var renderer = copy.GetComponentInChildren<SkinnedMeshRenderer>();
                foreach (var clip in actions)
                {
                    Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(path + ".fbx"));
                    Assert.That(clip.events.Length, Is.Zero);
                    Assert.That(clip.length, Is.EqualTo(1).Within(.001f));
                    Vector3[] start = null;
                    float maxDelta = 0;
                    foreach (float time in new[] { 0f, .23f, .51f, .77f, 1f })
                    {
                        clip.SampleAnimation(model.modelRoot.gameObject, time);
                        // 滑行允许收脚和调整头尾，不得用躯干压扁表达减速。
                        if (id == "HeroPenguin" && clip.name.EndsWith("|Slide", StringComparison.Ordinal))
                            Assert.That((model.grip.parent.localScale - Vector3.one).sqrMagnitude, Is.LessThan(1e-6f));
                        renderer.BakeMesh(mesh, true);
                        mesh.RecalculateBounds();
                        Assert.That(mesh.bounds.size.magnitude, Is.InRange(.4f, 9f), clip.name);
                        var vertices = mesh.vertices;
                        start ??= vertices;
                        for (int i = 0; i < vertices.Length; i++)
                            maxDelta = Mathf.Max(maxDelta, (vertices[i] - start[i]).sqrMagnitude);
                        Assert.That(copy.transform.position, Is.EqualTo(Vector3.zero));
                    }
                    Assert.That(maxDelta, Is.GreaterThan(1e-7f), clip.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void ClearingTheSixSnowcapSocketsCanBeRepairedWithOneEditorAction()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder("HeroPenguin") + "HeroPenguin.prefab");
            var clone = Object.Instantiate(prefab);
            try
            {
                var art = clone.GetComponent<ActorArtTemplate>();
                Transform[] Sockets() => new[] { art.bodyOrigin, art.beak, art.grip, art.foot, art.back, art.trail };
                var initial = Sockets();
                Assert.That(initial.All(node => node), Is.True);
                art.bodyOrigin = art.beak = art.grip = art.foot = art.back = art.trail = null;
                Assert.That(ActorTemplateEditor.FillStandardSockets(art), Is.EqualTo(6));
                CollectionAssert.AreEqual(initial, Sockets());
                Assert.That(ActorTemplateEditor.FillStandardSockets(art), Is.Zero);
            }
            finally { Object.DestroyImmediate(clone); }
        }

        [Test]
        public void AuroraPartnersUseTheSameSnowMaterialAndImportedAtlas()
        {
            const string root = "Assets/Qiefei/Runtime/Content/Aurora/";
            var material = AssetDatabase.LoadAssetAtPath<Material>(root + "Aurora.mat");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(root + "AuroraSnowLight.shader");
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "Aurora.png");
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(material.shader, Is.EqualTo(shader));
            Assert.That(material.GetTexture("_BaseMap"), Is.EqualTo(atlas));
            Assert.That(atlas.width, Is.EqualTo(4096));
            Assert.That(atlas.height, Is.EqualTo(2048));
            foreach (string name in new[] { "_SnowColor", "_KeyWeight", "_EdgeTint", "_EdgeStrength", "_EdgeFalloff" })
                Assert.That(material.HasProperty(name), Is.True, name);

            foreach (string id in new[] { "SnowBatter", "Runner", "Elephant", "Giraffe", "RelayPenguin" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder(id) + id + ".prefab");
                Assert.That(prefab.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMaterial,
                    Is.EqualTo(material), id);
            }
        }

        [TestCase("Elephant")]
        [TestCase("Giraffe")]
        [TestCase("RelayPenguin")]
        [TestCase("Runner")]
        public void AuroraFeetOrBellyMeetTheSnowInEveryClip(string id)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder(id) + id + ".prefab"));
            var mesh = new Mesh();
            try
            {
                var art = instance.GetComponent<ActorArtTemplate>();
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
                var points = new System.Collections.Generic.List<Vector3>();
                foreach (var clip in art.animator.runtimeAnimatorController.animationClips)
                {
                    float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;
                    for (int frame = 0; frame <= 30; frame++)
                    {
                        clip.SampleAnimation(art.modelRoot.gameObject, frame / 30f);
                        skin.BakeMesh(mesh, false);
                        mesh.GetVertices(points);
                        float bottom = float.PositiveInfinity;
                        var toRig = instance.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                        foreach (var p in points) bottom = Mathf.Min(bottom, toRig.MultiplyPoint3x4(p).y);
                        lowest = Mathf.Min(lowest, bottom);
                        highest = Mathf.Max(highest, bottom);
                    }

                    // 野人每步允许有腾空期，落脚时要踩到雪面。这里只看本地片段，不含高位接力的跃起。
                    Assert.That(lowest, Is.InRange(-.012f, .012f), clip.name);
                    Assert.That(highest, id == "Runner" ? Is.InRange(.025f, .10f) : Is.InRange(-.012f, .012f), clip.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void InvalidSocketsAreRefusedBeforeBinding()
        {
            void Invalid<T>(string id, Action<T> breakRig) where T : ActorPoseDriver
            {
                var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder(id) + id + ".prefab"));
                try
                {
                    breakRig(copy.GetComponent<T>());
                    Assert.Throws<InvalidOperationException>(() => ActorAssetBuilder.ValidateTemplate(id, copy));
                }
                finally { Object.DestroyImmediate(copy); }
            }
            Invalid<GripCurvePose>("Elephant", rig => rig.joints[1] = rig.joints[0]);
            Invalid<GripCurvePose>("Runner", rig => rig.grip = rig.transform);
            Invalid<RunnerCarryPose>("Runner", rig => rig.support[2] = rig.GetComponent<GripCurvePose>().joints[2]);
            Invalid<RunnerCarryPose>("Runner", rig => rig.support = Array.Empty<Transform>());
            Invalid<GripCurvePose>("Runner", rig => rig.bindSkin.sharedMesh = null);
            Invalid<RunnerCarryPose>("Runner", rig => rig.body = rig.transform);
            Invalid<ElephantLiftPose>("Elephant", rig => rig.nearFoot = rig.farFoot);
            Invalid<ElephantLiftPose>("Elephant", rig => rig.lift = new AnimationCurve());
            Invalid<GripCurvePose>("Giraffe", rig => rig.headJoint = rig.joints[0]);
            Invalid<ClubPose>("SnowBatter", rig => rig.tip = rig.handle);
            Invalid<SnowcapWings>("HeroPenguin", rig => rig.farFoot = rig.nearFoot);
        }
    }
}
