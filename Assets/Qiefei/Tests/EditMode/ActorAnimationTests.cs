using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Qiefei.Tests
{
    // Production validation follows the selected catalog. Mesh deformation belongs to the bundled examples.
    public sealed class ActorAnimationTests
    {
        [Test]
        public void SelectedCatalogResolvesSixUsableTemplates() => ActorAssetBuilder.Validate();

        [Test]
        public void OptionalWingStrokeDeformsTheBundledSkinAndNeverAccumulates()
        {
            const string dir = "Assets/Qiefei/Actors/HeroPenguin/";
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(dir + "HeroPenguin.prefab"));
            var mesh = new Mesh();
            try
            {
                var driver = go.GetComponent<HeroWingPose>();
                Assert.IsNotNull(driver);
                driver.ValidateRig();
                var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + "Animation/Glide.anim");
                clip.SampleAnimation(go, .1f);
                skin.BakeMesh(mesh);
                var before = mesh.vertices;
                var placement = go.transform.localToWorldMatrix;
                var neutral = driver.wing.localRotation;
                driver.Apply(new ActorContact(default, default, .1f, false));
                Assert.AreEqual(neutral, driver.wing.localRotation);
                var stroke = new ActorContact(default, default, .1f, false, .72f);
                driver.Apply(stroke);
                var rotated = driver.wing.localRotation;
                driver.Apply(stroke);
                Assert.AreEqual(rotated, driver.wing.localRotation);
                skin.BakeMesh(mesh);
                var after = mesh.vertices;
                float delta = 0;
                for (int i = 0; i < before.Length; i++) delta = Mathf.Max(delta, (before[i]-after[i]).magnitude);
                Assert.Greater(delta, .025f);
                Assert.AreEqual(placement, go.transform.localToWorldMatrix);
                clip.SampleAnimation(go, .1f);
                Assert.Less(Quaternion.Angle(neutral, driver.wing.localRotation), .1f);
                driver.wing = go.transform;
                Assert.Throws<System.InvalidOperationException>(() => driver.ValidateRig());
                Object.DestroyImmediate(driver);
                ActorAssetBuilder.ValidateTemplate("HeroPenguin", go);
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(go); }
        }

        // Keep this regression independent of any replacement selected in the live catalog.
        [TestCase("HeroPenguin","Impact", 0f,.45f,1f)]
        [TestCase("SnowBatter","Swing", 0f,.5f,1f)]
        [TestCase("Elephant","Coil", 0f,.5f,1f)]
        [TestCase("Giraffe","Sweep", 0f,.5f,1f)]
        [TestCase("Runner","Carry", 0f,.5f,1f)]
        [TestCase("RelayPenguin","Stack", 0f,.5f,1f)]
        public void BundledActionDeformsNativeSkinAndLeavesPivotFixed(string role,string state,float a,float b,float c)
        {
            string dir = "Assets/Qiefei/Actors/" + role + "/";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(dir + role + ".prefab");
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(dir + "Animation/" + state + ".anim");
            var go = Object.Instantiate(prefab);
            var mesh = new Mesh();
            try
            {
                var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                float[] weights = new float[3];
                Vector3[] initial = null;
                float maxDelta = 0;
                int i=0;
                foreach (float phase in new[]{a,b,c})
                {
                    clip.SampleAnimation(go, phase * clip.length);
                    weights[i++] = skin.GetBlendShapeWeight(0);
                    skin.BakeMesh(mesh);
                    var vertices = mesh.vertices;
                    if (initial == null) initial = vertices;
                    for (int j=0;j<vertices.Length;j++)
                        maxDelta = Mathf.Max(maxDelta,Vector3.Distance(vertices[j],initial[j]));
                    Assert.That(go.transform.position.sqrMagnitude, Is.LessThan(1e-7f));
                }
                Assert.That(Mathf.Max(weights)-Mathf.Min(weights), Is.GreaterThan(5f));
                Assert.That(maxDelta, Is.GreaterThan(.012f));
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(go); }
        }
    }
}
