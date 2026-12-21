using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Qiefei.Tests
{
    public sealed class ArtBriefCatalogTests
    {
        const string Hero = "HeroPenguin";
        const string Sample = "Assets/Qiefei/Actors/HeroPenguin/Standard/StandardPenguin.prefab";

        [OneTimeTearDown]
        public void CleanValidationFiles()
        {
            try { ArtBriefSync.CleanValidationFiles(); }
            catch (System.Exception error) { Debug.LogWarning("美术校验临时文件清理未完成 " + error.Message); }
        }

        [Test]
        public void CaptureReadsTheActualCatalogAndRequiredActionsWithoutBindingAnything()
        {
            var original = File.ReadAllBytes(ActorAssetBuilder.Catalog);
            var catalog = AssetDatabase.LoadAssetAtPath<ActorPrefabCatalog>(ActorAssetBuilder.Catalog);
            var snapshot = ArtBriefCatalog.Capture();
            Assert.That(snapshot.roles.Count, Is.EqualTo(catalog.actors.Length));
            foreach (var role in snapshot.roles)
            {
                var root = catalog.Find(role.id);
                Assert.That(role.path, Is.EqualTo(AssetDatabase.GetAssetPath(root)));
                Assert.That(role.required, Is.EqualTo(ActorArtTemplate.RequiredActions(role.id).Select(k => k.ToString())));
                var t = snapshot.templates.Single(item => item.path == role.path);
                Assert.That(t.guid, Is.EqualTo(AssetDatabase.AssetPathToGUID(role.path)));
                Assert.That(t.error, Is.Null.Or.Empty);
                Assert.That(t.dependencies, Does.Contain(t.path));
                if (t.mode != "Static") Assert.That(t.actions.Select(a => a.key), Is.SupersetOf(role.required));
            }
            CollectionAssert.AreEqual(original, File.ReadAllBytes(ActorAssetBuilder.Catalog));
            Assert.That(EditorUtility.IsDirty(catalog), Is.False);
        }

        [Test]
        public void SampleUsesActualClipNamesAndNestedSockets()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(Sample);
            var t = ArtBriefCatalog.Inspect(Sample, root, null);
            var art = root.GetComponent<ActorArtTemplate>();
            Assert.That(t.role, Is.EqualTo(Hero));
            Assert.That(t.mode, Is.EqualTo("Clips"));
            Assert.That(t.error, Is.Null.Or.Empty);
            Assert.That(t.actions.Single(a => a.key == "Glide").clip,
                Is.EqualTo(art.Binding(ActorAction.Glide).clip.name));
            Assert.That(t.sockets.Single(s => s.key == "grip").path,
                Is.EqualTo(AnimationUtility.CalculateTransformPath(art.grip, root.transform)));
        }

        [Test]
        public void InvalidDraftIsVisibleButAnInvalidBoundTemplateStopsPublication()
        {
            var root = PrefabUtility.LoadPrefabContents(Sample);
            try
            {
                root.GetComponent<ActorArtTemplate>().Binding(ActorAction.Glide).clip = null;
                var candidate = ArtBriefCatalog.Inspect(Sample, root, null);
                StringAssert.Contains("Glide", candidate.error);
                Assert.That(candidate.actions, Is.Empty);
                Assert.Throws<InvalidOperationException>(() => ArtBriefCatalog.Inspect(Sample, root, Hero));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [Test]
        public void StaticDraftDoesNotInventControllerStates()
        {
            var root = PrefabUtility.LoadPrefabContents(Sample);
            try
            {
                var art = root.GetComponent<ActorArtTemplate>();
                art.mode = ActorMotionMode.Static;
                art.animator = null;
                var candidate = ArtBriefCatalog.Inspect(Sample, root, null);
                Assert.That(candidate.error, Is.Null.Or.Empty);
                Assert.That(candidate.mode, Is.EqualTo("Static"));
                Assert.That(candidate.actions, Is.Empty);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
