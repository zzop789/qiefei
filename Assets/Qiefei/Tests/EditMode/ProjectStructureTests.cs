using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace Qiefei.Tests
{
    public sealed class ProjectStructureTests
    {
        // The original serialized MonoScript ids must still resolve after moving folders and assemblies.
        [TestCase("59f1d2b71f7d64849b03d46becc5ae31", typeof(DemoGame))]
        [TestCase("39679e9ceb1b5b542bdcff95c101574a", typeof(WindSound))]
        [TestCase("dee4a80d39bfe814aae31993b851e642", typeof(CourseSurfaceStrip))]
        public void OriginalSceneScriptResolves(string guid, System.Type expected)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Assert.That(AssetDatabase.LoadAssetAtPath<MonoScript>(path).GetClass(), Is.EqualTo(expected));
        }

        // Validate the real authoring entry and navigation targets without moving the user's active scene.
        [Test]
        public void BuildValidationPreservesSavedSceneAndOpenScene()
        {
            const string path = "Assets/Scenes/Flight.unity";
            byte[] savedScene = File.ReadAllBytes(path);
            var activeScene = SceneManager.GetActiveScene();
            int sceneCount = SceneManager.sceneCount;
            DemoBuild.Validate();
            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(activeScene));
            Assert.That(SceneManager.sceneCount, Is.EqualTo(sceneCount));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(savedScene));
        }
    }
}
