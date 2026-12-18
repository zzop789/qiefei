using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Flow: DemoGame -> interpolated RunFrame -> painted 3D stage. No transform feeds the simulation.
    public sealed class ArcticStage : MonoBehaviour
    {
        const int TerrainSlots=15, RidgeSlots=7;
        readonly Dictionary<string,Mesh> meshes = new Dictionary<string,Mesh>();
        readonly Transform[] terrain=new Transform[TerrainSlots], markers=new Transform[TerrainSlots];
        readonly Transform[] backRidges=new Transform[RidgeSlots], nearRidges=new Transform[RidgeSlots];
        readonly Mesh[,] groundMeshes=new Mesh[3,2];
        RelayActorPool relayActors;
        HeroPenguinVisual hero;
        SnowBatterVisual batter;
        Transform decor, clouds, sun, sky;
        Material skyMaterial;
        Texture2D skyGradient;
        ArcticPalette palette;
        Camera film;
        ICourse course;
        FlightSettings settings;
        ContentCatalog presentation;
        FlightCameraMotion cameraMotion;
        public Vector2 ScoreOffsetPixels { get; private set; }
        public FlightCameraPose CameraPose { get; private set; }
        public Vector2 BatterScreenPoint { get; private set; }
        public float PenguinScreenX { get; private set; }

        // The composition root supplies the course and the rule ceiling used for framing.
        public void Initialize(ICourse course, FlightSettings settings, ContentCatalog presentation = null,
            ActorPrefabCatalog actors = null)
        {
            if (!presentation) presentation = GameAssets.Catalog;
            if (!actors) actors = GameAssets.Actors;
            this.course=course;
            this.settings=settings;
            this.presentation = presentation;
            cameraMotion=new FlightCameraMotion(settings);
            palette=new ArcticPalette();
            decor=Group(transform,"Expedition diorama");
            SetLightingAndCamera();
            MakeSky();
            sun=Part(decor,"Midnight sun",ArcticLandscape.Sun);
            clouds=Part(decor,"Ribbon clouds",ArcticLandscape.Clouds);
            for (int i=0;i<RidgeSlots;i++)
            {
                int pattern=i%2;
                backRidges[i]=Part(decor,"Distant peaks "+pattern,m=>ArcticLandscape.Mountains(m,true,pattern));
                nearRidges[i]=Part(decor,"Glacier spurs "+pattern,m=>ArcticLandscape.Mountains(m,false,pattern));
            }
            for(int k=0;k<3;k++)
            for(int p=0;p<2;p++)
            {
                var kind=(SurfaceKind)k;
                int pattern=p;
                groundMeshes[k,p]=Shape("Shelf "+kind+" "+pattern,m=>ArcticLandscape.Ground(m,kind,pattern));
            }
            for(int i=0;i<TerrainSlots;i++)
            {
                terrain[i]=FromMesh(decor,"Floe",groundMeshes[0,0]);
                markers[i]=Part(decor,"Survey peg",ArcticLandscape.Marker);
            }
            var flag=Part(decor,"Start pennant",ArcticLandscape.StartFlag);
            flag.localPosition=V(-3.55f,0,.72f);
            batter = new SnowBatterVisual(decor, actors);
            hero = new HeroPenguinVisual(this, decor, settings, actors);
            relayActors = new RelayActorPool(decor, course, actors);
        }

        public void OnRunFact(RunFrame frame, RunEvent fact) => cameraMotion.OnFact(frame, fact);
        public void BeginCameraRound(CameraZoomTuning profile) => cameraMotion.BeginRound(profile);
        public void ObserveCamera(RunFrame committed) =>
            cameraMotion.Observe(committed, presentation.FlightCamera, presentation.FlightWake.EffectiveFullSpeed);

        // Camera framing, landscape coverage and projected HUD displacement use the same pose.
        public void Present(RunFrame f)
        {
            if (palette==null) return;
            var wakeSettings = presentation.FlightWake;
            var pose = cameraMotion.Sample(f, film.aspect, presentation.FlightCamera, wakeSettings.EffectiveFullSpeed);
            CameraPose = pose;
            film.orthographicSize = pose.HalfHeight;
            float halfWidth = pose.HalfHeight * film.aspect;
            film.transform.SetPositionAndRotation(V(pose.CenterX,pose.CenterY,-25),Quaternion.identity);
            // Jump: FlightHud anchors the meter above the batter regardless of zoom or screen aspect.
            Vector3 anchor = film.WorldToScreenPoint(batter.MeterAnchor);
            BatterScreenPoint = new Vector2(anchor.x, Screen.height - anchor.y);
            PenguinScreenX = film.WorldToScreenPoint(V(f.X, f.Y)).x;
            PositionLandscape(pose.CenterX,halfWidth,pose.CenterY,pose.HalfHeight);
            hero.Present(f, pose.ImpactOffset, wakeSettings);
            float pixelsPerMetre = film.pixelHeight / (2f * pose.HalfHeight);
            ScoreOffsetPixels = new Vector2(pose.ImpactOffset.x, -pose.ImpactOffset.y) * pixelsPerMetre;
            batter.Present(f);
            relayActors.Present(f, pose.CenterX, halfWidth, hero.ReceiverTarget(f));
            palette.Upload();
        }

        void SetLightingAndCamera()
        {
            film=Camera.main;
            if (!film)
            {
                film=new GameObject("Side camera").AddComponent<Camera>();
                film.tag="MainCamera";
                film.transform.SetParent(decor,false);
                film.gameObject.AddComponent<AudioListener>();
            }
            film.orthographic=true; film.orthographicSize=settings.ViewHeight*.5f;
            film.clearFlags=CameraClearFlags.SolidColor;
            film.backgroundColor=new Color32(153,206,213,255);
            film.nearClipPlane=.1f; film.farClipPlane=120f;
            RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.78f,.84f,.91f);
            var lights=FindObjectsByType<Light>();
            Light daylight=null;
            foreach(var lightSource in lights)
                if(lightSource.type==LightType.Directional && lightSource.enabled) { daylight=lightSource; break; }
            if (!daylight)
            {
                daylight=new GameObject("Midnight sun key").AddComponent<Light>();
                daylight.transform.SetParent(decor,false);
                daylight.type=LightType.Directional;
            }
            daylight.transform.rotation=Quaternion.Euler(38,-26,0);
            daylight.color=new Color(1f,.95f,.88f);
            daylight.intensity=1.23f;
            daylight.shadows=LightShadows.None;
        }

        // A small generated sky texture paints a continuous sunrise without requiring a separate shader.
        void MakeSky()
        {
            skyGradient=new Texture2D(1,64,TextureFormat.RGBA32,false) {
                name="Polar dawn",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            Color low=new Color32(248,224,200,255), middle=new Color32(200,226,222,255), high=new Color32(103,182,202,255);
            for(int i=0;i<64;i++)
            {
                float y=i/63f;
                skyGradient.SetPixel(0,i,y<.44f?Color.Lerp(low,middle,y/.44f):Color.Lerp(middle,high,(y-.44f)/.56f));
            }
            skyGradient.Apply(false,false);
            skyMaterial=new Material(palette.Material){name="Sky gradient"};
            skyMaterial.SetTexture("_BaseMap",skyGradient);
            var skyMesh=new Mesh {name="Painted horizon"};
            skyMesh.vertices=new[]{V(-.5f,-.5f),V(-.5f,.5f),V(.5f,.5f),V(.5f,-.5f)};
            skyMesh.normals=new[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back};
            skyMesh.uv=new[]{new Vector2(.5f,0),new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(.5f,0)};
            skyMesh.triangles=new[]{0,1,2,0,2,3};
            meshes.Add(skyMesh.name,skyMesh);
            sky=FromMesh(decor,skyMesh.name,skyMesh);
            sky.GetComponent<MeshRenderer>().sharedMaterial=skyMaterial;
        }

        void PositionLandscape(float center,float halfWidth,float centerY,float halfHeight)
        {
            sky.localPosition=V(center,centerY,48);
            sky.localScale=V(halfWidth*2.1f,halfHeight*2.02f,1);
            sun.localPosition=V(center+halfWidth*.55f,settings.ViewBottom+settings.ViewHeight*.65f,40);
            clouds.localPosition=V(center*.96f,0,34);
            for(int i=0;i<RidgeSlots;i++)
            {
                float step=ArcticLandscape.RidgeWidth;
                float back=center*.12f, near=center*.34f;
                int backIndex=Mathf.FloorToInt(back/step)+i-RidgeSlots/2;
                int nearIndex=Mathf.FloorToInt(near/step)+i-RidgeSlots/2;
                int backSlot=(backIndex%RidgeSlots+RidgeSlots)%RidgeSlots;
                int nearSlot=(nearIndex%RidgeSlots+RidgeSlots)%RidgeSlots;
                backRidges[backSlot].localPosition=V(center-back+backIndex*step,-.15f,21+backSlot%2*.22f);
                nearRidges[nearSlot].localPosition=V(center-near+nearIndex*step,-.11f,11+nearSlot%2*.22f);
            }
            float width=ArcticLandscape.GroundWidth;
            int middle=Mathf.FloorToInt(center/width);
            for(int i=0;i<TerrainSlots;i++)
            {
                int index=middle+i-TerrainSlots/2;
                float x=index*width;
                bool active=x+width>=center-halfWidth-2 && x<=center+halfWidth+2;
                Toggle(terrain[i],active);
                Toggle(markers[i],active && index>0 && index%2==0);
                if (!active) continue;
                terrain[i].localPosition=V(x,0);
                var filter=terrain[i].GetComponent<MeshFilter>();
                Mesh mesh=groundMeshes[(int)course.SurfaceAt(x+width*.5f),index&1];
                if (filter.sharedMesh!=mesh) filter.sharedMesh=mesh;
                markers[i].localPosition=V(x,0,1.15f);
            }
        }

        // Calls: actor visuals use stable mesh keys; display names remain readable in the Hierarchy.
        internal Transform Part(Transform parent, string displayName, Action<ArcticMesh> build, string meshKey = null)
        {
            return FromMesh(parent, displayName, Shape(meshKey ?? displayName, build));
        }

        Mesh Shape(string key,Action<ArcticMesh> build)
        {
            if(meshes.TryGetValue(key,out var mesh)) return mesh;
            var geometry=new ArcticMesh(palette);
            build(geometry); mesh=geometry.Finish(key); meshes.Add(key,mesh); return mesh;
        }

        Transform FromMesh(Transform parent,string key,Mesh mesh)
        {
            var node=Group(parent,key);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=node.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=palette.Material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return node;
        }

        internal static Transform Group(Transform parent,string key)
        {
            var result=new GameObject(key).transform;
            result.SetParent(parent,false);
            return result;
        }
        internal static void Toggle(Transform target,bool state)
        {
            if (target.gameObject.activeSelf!=state) target.gameObject.SetActive(state);
        }

        // Stage owns each generated mesh, texture and material exactly once across pooled renderers.
        void OnDestroy()
        {
            hero?.Dispose();
            batter?.Dispose();
            relayActors?.Dispose();
            foreach(var mesh in meshes.Values) Destroy(mesh);
            if(skyMaterial) Destroy(skyMaterial);
            if(skyGradient) Destroy(skyGradient);
            palette?.Dispose();
            if(decor) Destroy(decor.gameObject);
        }
    }
}
