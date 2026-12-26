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
        // Keep enough overlapping tiles for the widest supported view and the receding depth layers.
        const int TerrainSlots=23, RidgeSlots=9, ShelfPatterns=5;
        readonly Dictionary<string,Mesh> meshes = new Dictionary<string,Mesh>();
        readonly Transform[] terrain=new Transform[TerrainSlots], markers=new Transform[TerrainSlots];
        readonly Transform[] backRidges=new Transform[RidgeSlots], nearRidges=new Transform[RidgeSlots];
        readonly Mesh[,] groundMeshes=new Mesh[3,ShelfPatterns];
        RelayActorPool relayActors;
        HeroPenguinVisual hero;
        SnowBatterVisual batter;
        readonly Transform[] clouds=new Transform[RidgeSlots];
        Transform decor, sun, sky;
        Material skyMaterial;
        Texture2D skyGradient;
        ArcticPalette palette;
        Camera film;
        ICourse course;
        FlightSettings settings;
        ContentCatalog presentation;
        FlightCameraMotion cameraMotion;
        // Jump: the goal is a world-space impression, sampled on the same frame as the live penguin.
        SnowTrack snow;
        public SnowReading Snow => snow.Reading;
        public Vector2 ScoreOffsetPixels { get; private set; }
        public FlightCameraPose CameraPose { get; private set; }
        public RelayForecast Forecast { get; } = new RelayForecast();
        public Vector2 BatterScreenPoint { get; private set; }
        public float PenguinScreenX { get; private set; }
        // Flow: 模板采样完成后的屏幕坐标，冲刺特效由 HUD 在其他控件下面绘制。
        public ChaseProjection ChaseProjection { get; private set; }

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
            for (int i=0;i<RidgeSlots;i++)
            {
                clouds[i]=Part(decor,"Ribbon clouds",ArcticLandscape.Clouds);
                int pattern=i%2;
                backRidges[i]=Part(decor,"Distant peaks "+pattern,m=>ArcticLandscape.Mountains(m,true,pattern));
                nearRidges[i]=Part(decor,"Glacier spurs "+pattern,m=>ArcticLandscape.Mountains(m,false,pattern));
            }
            for(int k=0;k<3;k++)
            for(int p=0;p<ShelfPatterns;p++)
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
            snow = new SnowTrack(this, decor);
        }

        public void OnRunFact(RunFrame frame, RunEvent fact) => cameraMotion.OnFact(frame, fact);
        public void BeginCameraRound(CameraZoomTuning profile) => cameraMotion.BeginRound(profile);
        // 新一局只替换模型外层摆动的只读参数，资源按舞台生命周期复用。
        public void BeginGlide(ChaseTuning profile) => hero.Glide = profile;
        public void BeginSnowRound(SnowTuning profile, float previousStop, float launchX) =>
            snow.Begin(profile, previousStop, launchX);
        public void ObserveCamera(RunFrame committed) =>
            cameraMotion.Observe(committed);

        // Camera framing, landscape coverage and projected HUD displacement use the same pose.
        public void Present(RunFrame f)
        {
            if (palette==null) return;
            var wakeSettings = presentation.FlightWake;
            var pose = cameraMotion.Sample(f, film.aspect, presentation.FlightCamera);
            CameraPose = pose;
            // The whole scene changes size. Only the horizon and the pivot's screen X stay anchored.
            pose.Lens.Apply(film);
            // Jump: FlightHud anchors the meter above the batter regardless of zoom or screen aspect.
            Vector3 anchor = film.WorldToScreenPoint(batter.MeterAnchor);
            BatterScreenPoint = new Vector2(anchor.x, Screen.height - anchor.y);
            PenguinScreenX = film.WorldToScreenPoint(V(f.X, f.Y, DollyLens.FlightPlaneZ)).x;
            PositionLandscape(pose.Lens);
            snow.Present(f, pose.Lens);
            hero.Present(f, pose.ImpactOffset, wakeSettings);
            ChaseProjection = new ChaseProjection(film.WorldToViewportPoint(hero.Body),
                film.WorldToViewportPoint(hero.Tail), hero.Silhouette * .5f / pose.HalfHeight);
            float pixelsPerMetre = film.pixelHeight / (2f * pose.HalfHeight);
            ScoreOffsetPixels = new Vector2(pose.ImpactOffset.x, -pose.ImpactOffset.y) * pixelsPerMetre;
            batter.Present(f);
            relayActors.Present(f, pose.CenterX, pose.Lens.HalfWidth * pose.Lens.ScaleAt(1.5f), hero.ReceiverTarget(f));
            // The preview consumes this same interpolated clock, including moving animal anchors.
            Forecast.Sample(course, f, presentation.FlightCamera.ShowForecast);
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
            // The side view uses an off-axis perspective frustum even when the scene asset was orthographic.
            film.orthographic=false;
            film.usePhysicalProperties=false;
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
            const int w=384, h=192;
            skyGradient=new Texture2D(w,h,TextureFormat.RGBA32,false) {
                name="Polar dawn",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            // 蓝色顶光给白色尾流留出对比度，地表仍是明亮的雪面。
            Color low=new Color32(208,220,209,255), middle=new Color32(133,196,207,255), high=new Color32(65,150,187,255);
            Color dawn = new Color32(224,212,164,255);
            var pixels = new Color32[w*h];
            for(int j=0; j<h; j++)
            {
                float y = j/(h-1f);
                Color gradient = y<.54f ? Color.Lerp(low,middle,y/.54f) : Color.Lerp(middle,high,(y-.54f)/.46f);
                for(int i=0; i<w; i++)
                {
                    float u=(i/(w-1f)-.637f)*1.85f, v=y-.674f;
                    float glow = Mathf.Exp(-29f*(u*u+v*v));
                    pixels[j*w+i] = Color.Lerp(gradient, dawn, glow*.55f);
                }
            }
            skyGradient.SetPixels32(pixels);
            skyGradient.Apply(false,true);
            skyMaterial=new Material(palette.Material){name="Sky gradient"};
            skyMaterial.SetTexture("_BaseMap",skyGradient);
            var skyMesh=new Mesh {name="Painted horizon"};
            skyMesh.vertices=new[]{V(-.5f,-.5f),V(-.5f,.5f),V(.5f,.5f),V(.5f,-.5f)};
            skyMesh.normals=new[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back};
            skyMesh.uv=new[]{new Vector2(0,0),new Vector2(0,1),new Vector2(1,1),new Vector2(1,0)};
            skyMesh.triangles=new[]{0,1,2,0,2,3};
            meshes.Add(skyMesh.name,skyMesh);
            sky=FromMesh(decor,skyMesh.name,skyMesh);
            sky.GetComponent<MeshRenderer>().sharedMaterial=skyMaterial;
        }

        // Only the gradient covers the current frustum. Scenery is laid out once at the resting
        // focal length, so its real depth drives the stretch on acceleration and compression on braking.
        void PositionLandscape(DollyLens lens)
        {
            float skyScale = lens.ScaleAt(48f);
            sky.localPosition=V(lens.FocusX+lens.ShiftX*skyScale,lens.ShiftY*skyScale,48);
            sky.localScale=V(lens.HalfWidth*2.1f*skyScale,lens.HalfHeight*2.02f*skyScale,1);
            float solar = lens.RestScaleAt(40f);
            // 太阳避让右上角小地图，前后景仍采用各自深度的视差。
            float sunScale = solar * lens.RestHalfHeight / 8.3f;
            float sunDistance = solar * lens.RestHalfHeight / lens.HalfHeight;
            sun.localPosition=V(lens.FocusX + (lens.ShiftX + lens.HalfWidth * .30f) * sunDistance,
                (lens.ShiftY+.38f*lens.HalfHeight)*sunDistance,40);
            sun.localScale=V(sunScale,sunScale,1);
            // Wrap cloud and ridge tiles in layer space. A run can now cross many kilometres.
            PositionStrip(clouds, lens, 34f, .035f, 51.6f, 0);
            PositionStrip(backRidges, lens, 21f, .12f, ArcticLandscape.RidgeWidth, -.15f);
            PositionStrip(nearRidges, lens, 11f, .34f, ArcticLandscape.RidgeWidth, -.11f);

            // Include the rear edge of the ice shelf so a wide lens never reveals a missing tile.
            float rear = lens.ScaleAt(3.8f);
            float center = lens.FocusX + lens.ShiftX * rear;
            float halfWidth = lens.HalfWidth * rear;
            float width=ArcticLandscape.GroundWidth;
            int middle=Mathf.FloorToInt(center/width);
            for(int i=0;i<TerrainSlots;i++)
            {
                int index=middle+i-TerrainSlots/2;
                float x=index*width;
                bool active=x+width>=center-halfWidth-2 && x<=center+halfWidth+2;
                Toggle(terrain[i],active);
                // At kilometre speeds a flag every 24 m flickers. Reserve survey flags for 120 m intervals.
                Toggle(markers[i],active && index>0 && index%10==0);
                if (!active) continue;
                terrain[i].localPosition=V(x,0);
                var filter=terrain[i].GetComponent<MeshFilter>();
                Mesh mesh=groundMeshes[(int)course.SurfaceAt(x+width*.5f),(index%ShelfPatterns+ShelfPatterns)%ShelfPatterns];
                if (filter.sharedMesh!=mesh) filter.sharedMesh=mesh;
                markers[i].localPosition=V(x,0,1.15f);
            }
        }

        // Convert repeat distances from illustrated metres to resting world depth. The origin
        // follows the player at each layer's parallax rate, independent of the zoom response.
        static void PositionStrip(Transform[] strip, DollyLens lens, float depth, float parallax,
            float repeat, float bottom)
        {
            float resting = lens.RestScaleAt(depth);
            float scale = resting * lens.RestHalfHeight / 7f;
            float travel = lens.FocusX * parallax * resting;
            float step = repeat * scale;
            int first = Mathf.FloorToInt(travel / step) - strip.Length / 2;
            for (int i = 0; i < strip.Length; i++)
            {
                int index = first + i;
                int slot = (index % strip.Length + strip.Length) % strip.Length;
                var layer = strip[slot];
                layer.localPosition = V(lens.FocusX + (index * step - travel), bottom * scale, depth + slot % 2 * .15f);
                layer.localScale = V(scale, scale, 1);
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
            // Projection matrices outlive the script when the authored camera is reused by a scene.
            if (film) film.ResetProjectionMatrix();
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
