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
            Invalid<GripCurvePose>("Giraffe", rig => rig.headJoint = rig.joints[0]);
            Invalid<ClubPose>("SnowBatter", rig => rig.tip = rig.handle);
            Invalid<SnowcapWings>("HeroPenguin", rig => rig.farFoot = rig.nearFoot);
        }
    }
}
