using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei.Tests
{
    // A temporary preview scene keeps the authored boxes separate from the user's open scene.
    public sealed class SceneCourseTests
    {
        [Test]
        public void ActualBoxOverridesFallbackAndRefreshFollowsSceneEdits()
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var patch = new GameObject("Authored ice");
                SceneManager.MoveGameObjectToScene(patch, scene);
                var marker = patch.AddComponent<CourseSurfaceStrip>();
                marker.Configure(SurfaceKind.Ice, 2, 8);
                var course = new SceneCourse(scene);
                Assert.That(course.SurfaceAt(1.99f), Is.EqualTo(SurfaceKind.Snow));
                Assert.That(course.SurfaceAt(2), Is.EqualTo(SurfaceKind.Ice));
                Assert.That(course.SurfaceAt(6), Is.EqualTo(SurfaceKind.Ice));
                Assert.That(course.SurfaceAt(8), Is.EqualTo(SurfaceKind.Snow));
                // Keep overlapping world-space X bounds but rotate a narrow strip away from the gameplay line.
                var box = marker.GetComponent<BoxCollider>();
                box.size = new Vector3(6, 0.5f, 0.4f);
                patch.transform.rotation = Quaternion.Euler(0, 45, 0);
                course.Refresh();
                Assert.That(course.SurfaceAt(5), Is.EqualTo(SurfaceKind.Ice));
                Assert.That(course.SurfaceAt(6), Is.EqualTo(SurfaceKind.Snow));
                Assert.That(course.SurfaceAt(20), Is.EqualTo(new ArcticCourse().SurfaceAt(20)));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
