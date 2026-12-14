#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Qiefei.Tests
{
    // The sample has its own specification. User-authored templates are never required to share these bones.
    public sealed class StandardPenguinTests
    {
        const string Folder = "Assets/Qiefei/Actors/HeroPenguin/Standard/";
        sealed class Empty : ICourse
        {
            public int FirstNear(float x) => 0;
            public ActorSpec ActorAt(int index, float time) => default;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
        }

        sealed class ContactCourse : ICourse, ICourseBounds
        {
            public int FirstNear(float x) => 0;
            public int EndNear(float x) => 0;
            public ActorSpec ActorAt(int index, float time) => new ActorSpec {
                Index = index, Kind = (AnimalKind)index, X = 6, Y = 1.2f
            };
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
        }

        [UnityTest]
        public IEnumerator ThreeReceivingRigsFollowTheAnimatedGripWithoutMovingThePivot()
        {
            var roster = ScriptableObject.CreateInstance<ActorPrefabCatalog>();
            var host = new GameObject("Contact test");
            try
            {
                roster.actors = Array.ConvertAll(new[] { "HeroPenguin", "Elephant", "Giraffe", "Runner", "SnowBatter" },
                    id => new ActorPrefabCatalog.Entry {
                        id = id, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(id == "HeroPenguin"
                            ? Folder + "StandardPenguin.prefab" : $"Assets/Qiefei/Actors/{id}/{id}.prefab")
                    });
                var stage = host.AddComponent<ArcticStage>();
                stage.Initialize(new ContactCourse(), new FlightSettings(), actors: roster);
                var f = new RunFrame { Phase = RunPhase.Held, Time = 1, X = 6.3f, Y = 1.9f };
                foreach (var kind in new[] {AnimalKind.Elephant, AnimalKind.Giraffe, AnimalKind.Runner})
                {
                    f.HolderKind = kind;
                    f.HolderIndex = (int)kind;
                    for (int i = 0; i < 5; i++)
                    {
                        f.Time += .08f;
                        f.PhaseTime = i * .08f;
                        f.Angle = i * .48f - .9f;
                        stage.Present(f);
                        var models = host.GetComponentsInChildren<ActorArtTemplate>();
                        var hero = Array.Find(models, m => m.role == "HeroPenguin");
                        var receiver = Array.Find(models, m => m.role == kind.ToString());
                        Assert.That(Vector3.Distance(hero.grip.position, receiver.grip.position), Is.LessThan(.002f));
                        var pivot = host.transform.Find("Expedition diorama/Flight pivot");
                        Assert.That(Vector2.Distance(hero.grip.position, pivot.position), Is.GreaterThan(.05f));
                        Assert.That(Vector2.Distance(pivot.position, new Vector2(f.X, f.Y)), Is.LessThan(.0001f));
                    }
                    yield return null;
                }
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(roster);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ImportedSkinPlaysSixPosesWithoutAModelSpecificDriver()
        {
            var roster = Object.Instantiate(GameAssets.Actors);
            var host = new GameObject("Standard sample test");
            var baked = new Mesh();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "StandardPenguin.prefab");
                Assert.That(prefab, Is.Not.Null);
                int index = Array.FindIndex(roster.actors, e => e.id == "HeroPenguin");
                roster.actors[index].prefab = prefab;
                var stage = host.AddComponent<ArcticStage>();
                var settings = new FlightSettings();
                stage.Initialize(new Empty(), settings, actors: roster);
                var art = Array.Find(host.GetComponentsInChildren<ActorArtTemplate>(), a => a.role == "HeroPenguin");
                Assert.That(art.mode, Is.EqualTo(ActorMotionMode.Clips));
                Assert.That(art.GetComponentsInChildren<ActorPoseDriver>(), Is.Empty);
                Assert.That(art.animator.runtimeAnimatorController, Is.Null);
                Assert.That(art.animator.applyRootMotion, Is.False);
                var saved = prefab.GetComponent<ActorArtTemplate>();
                Assert.That(AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(saved.modelRoot.gameObject)),
                    Is.EqualTo(Folder + "Penguin.fbx"));
                var skin = art.GetComponentInChildren<SkinnedMeshRenderer>();
                Assert.That(skin.sharedMesh.blendShapeCount, Is.Zero);
                Assert.That(skin.bones.Length, Is.GreaterThanOrEqualTo(14));
                Assert.That(skin.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null);
                var points = new HashSet<Transform> {art.bodyOrigin,art.beak,art.back,art.grip,art.foot,art.trail};
                Assert.That(points.Contains(null), Is.False);
                Assert.That(points.Count, Is.EqualTo(6));
                var clips = new HashSet<AnimationClip>();
                foreach (var action in ActorArtTemplate.RequiredActions(art.role))
                {
                    var clip = art.Binding(action).clip;
                    Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(Folder + "Penguin.fbx"));
                    Assert.That(clips.Add(clip), Is.True);
                }

                // Observe actual skinned geometry across six rule snapshots, rather than checking just clip names.
                var frames = new[] {
                    new RunFrame { Phase = RunPhase.Drop },
                    new RunFrame { Phase = RunPhase.Flight, Impact = 1f },
                    new RunFrame { Phase = RunPhase.Flight, LockRemaining = .3f },
                    new RunFrame { Phase = RunPhase.Flight },
                    new RunFrame { Phase = RunPhase.Held },
                    new RunFrame { Phase = RunPhase.Slide }
                };
                var poses = new List<Vector3>();
                var lengths = new List<float>();
                for (int i=0; i<frames.Length; i++)
                {
                    var f = frames[i];
                    f.X = 7; f.Y = 3; f.Time = .16f; f.PhaseTime = .04f; f.HolderIndex = -1;
                    stage.Present(f);
                    var point = art.beak.position - art.bodyOrigin.position;
                    Assert.That(point.x, Is.GreaterThan(.42f), "Beak must point local +X at pose " + i);
                    Assert.That(art.trail.position.x, Is.LessThan(art.bodyOrigin.position.x - .44f));
                    Assert.That(art.back.position.y, Is.GreaterThan(art.foot.position.y));
                    foreach (var previous in poses)
                        Assert.That(Vector3.Distance(point, previous), Is.GreaterThan(.001f), "Repeated pose " + i);
                    poses.Add(point);
                    skin.BakeMesh(baked, true);
                    baked.RecalculateBounds();
                    lengths.Add(baked.bounds.size.x);
                    var before = art.beak.position;
                    yield return null;
                    stage.Present(f);
                    Assert.That(Vector3.Distance(art.beak.position, before), Is.LessThan(.0001f), "Pause drift " + i);
                }
                Debug.Log("STANDARD_PENGUIN baked lengths in metres: " + string.Join(", ", lengths));
                Assert.That(lengths[1], Is.LessThan(lengths[3] * .90f), "Impact must compress the mesh");
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(roster);
                Object.Destroy(baked);
            }
            yield return null;
        }
    }
}
#endif
