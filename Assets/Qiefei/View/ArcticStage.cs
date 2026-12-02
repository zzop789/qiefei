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
        const int TerrainSlots=15, RidgeSlots=7, ActorSlots=16;
        readonly Dictionary<string,Mesh> meshes = new Dictionary<string,Mesh>();
        readonly Transform[] terrain=new Transform[TerrainSlots], markers=new Transform[TerrainSlots];
        readonly Transform[] backRidges=new Transform[RidgeSlots], nearRidges=new Transform[RidgeSlots];
        readonly Mesh[,] groundMeshes=new Mesh[3,2];
        readonly Skater[] cast=new Skater[ActorSlots];
        readonly bool[] visible=new bool[ActorSlots];
        Transform decor, hero, coat, shadow, batter, bat, clouds, sun, streaks, impact, sky;
        Material skyMaterial;
        Texture2D skyGradient;
        ArcticPalette palette;
        Camera film;
        ICourse course;
        FlightSettings settings;

        // Calls: the composition root supplies the same World query and fixed camera height as Rules.
        public void Initialize(ICourse course,FlightSettings settings)
        {
            this.course=course;
            this.settings=settings;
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
            batter=Part(decor,"Snow batter",ArcticCast.Batter);
            bat=Part(decor,"Striped bat",ArcticCast.Bat);
            hero=Group(decor,"Flight pivot");
            coat=Part(hero,"Scarfed penguin",m=>ArcticCast.Penguin(m,true));
            shadow=Part(decor,"Penguin shadow",m=>m.Stone(V(0,0),V(1.02f,.062f,.32f),0x698d9a,0,10,4));
            streaks=Part(decor,"Air streaks",MakeStreaks);
            impact=Part(decor,"Impact sparks",MakeImpact);
        }

        // Flow: course reads only -> geometry. Camera never moves in Y, preserving the 70% ceiling.
        public void Present(RunFrame f)
        {
            if (palette==null) return;
            float halfWidth=film.orthographicSize*film.aspect;
            float lead=Mathf.Clamp(halfWidth*(.43f+.07f*Mathf.Clamp01(f.Vx/23f)),.25f,11f);
            float centerX=f.X+lead;
            film.transform.SetPositionAndRotation(V(centerX,settings.ViewBottom+settings.ViewHeight*.5f,-25),Quaternion.identity);
            PositionLandscape(centerX,halfWidth);
            PositionHero(f);
            PositionCast(f,centerX,halfWidth);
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

        void PositionLandscape(float center,float halfWidth)
        {
            sky.localPosition=V(center,settings.ViewBottom+settings.ViewHeight*.5f,48);
            sky.localScale=V(halfWidth*2.1f,settings.ViewHeight*1.01f,1);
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

        void PositionHero(RunFrame f)
        {
            bool strike=f.Phase==RunPhase.Drop || f.Phase==RunPhase.Ready;
            hero.localPosition=V(f.X,f.Y,-.38f);
            hero.localRotation=Quaternion.Euler(0,0,f.Angle*Mathf.Rad2Deg);
            coat.localPosition=V(-settings.PivotForward,-settings.PivotUp);
            float amount=f.Impact;
            coat.localScale=V(1f+.23f*amount,1f-.27f*amount,1f+.08f*amount);
            shadow.localPosition=V(f.X,0,-.83f);
            shadow.localScale=Vector3.one*Mathf.Lerp(.43f,1.03f,1f-Mathf.Clamp01(f.Y/6f));
            var pivot=V(PenguinRun.BatPivotX,PenguinRun.BatPivotY,-.53f);
            batter.localPosition=V(pivot.x-.49f,0,.01f);
            batter.localScale=V(1f+(strike?.045f*f.Charge:0),1f-(strike?.025f*f.Charge:0),1);
            PenguinRun.BatTip(f.Swing,out float tipX,out float tipY);
            bat.localPosition=pivot;
            bat.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(tipY-pivot.y,tipX-pivot.x)*Mathf.Rad2Deg);
            float speed=new Vector2(f.Vx,f.Vy).magnitude;
            Toggle(streaks,f.Phase==RunPhase.Flight && speed>11.5f);
            streaks.localPosition=V(f.X,f.Y,.00f);
            streaks.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(f.Vy,f.Vx)*Mathf.Rad2Deg);
            streaks.localScale=V(Mathf.Clamp(speed/19f,.58f,1.25f),1,1);
            Toggle(impact,f.Impact>.35f);
            impact.localPosition=V(f.X,f.Y,-.6f);
            impact.localScale=Vector3.one*Mathf.Lerp(.86f,1.22f,1f-f.Impact);
        }

        void PositionCast(RunFrame f,float center,float halfWidth)
        {
            Array.Clear(visible,0,visible.Length);
            int first=course.FirstNear(center-halfWidth-5);
            for(int i=0;i<ActorSlots;i++)
            {
                var animal=course.ActorAt(first+i,f.Time);
                if(animal.X>center+halfWidth+10 && animal.Index!=f.HolderIndex) break;
                if(animal.X<center-halfWidth-16 && animal.Index!=f.HolderIndex) continue;
                int slot=animal.Index%ActorSlots;
                var rig=cast[slot];
                if(rig==null || rig.Kind!=animal.Kind)
                {
                    if(rig!=null) Destroy(rig.Root.gameObject);
                    cast[slot]=rig=new Skater(this,animal.Kind);
                }
                visible[slot]=true;
                Toggle(rig.Root,true);
                rig.Pose(animal,f);
            }
            for(int i=0;i<ActorSlots;i++)
                if(!visible[i] && cast[i]!=null) Toggle(cast[i].Root,false);
        }

        // Recycled rigs keep a released lower penguin at its slide endpoint until the run resets.
        sealed class Skater
        {
            internal readonly AnimalKind Kind;
            internal readonly Transform Root;
            readonly Transform body,upper,lower,head,legA,legB;
            int lastIndex=-1;
            float lastTime,stackEnd;
            bool moved;

            internal Skater(ArcticStage stage,AnimalKind kind)
            {
                Kind=kind; Root=Group(stage.decor,kind.ToString());
                switch(kind)
                {
                    case AnimalKind.Elephant:
                        body=stage.Part(Root,"Blanketed elephant",ArcticCast.ElephantBody);
                        upper=stage.Bone(Root,"Upper trunk"); lower=stage.Bone(Root,"Lower trunk");
                        break;
                    case AnimalKind.Giraffe:
                        body=stage.Part(Root,"Spotted giraffe",ArcticCast.GiraffeBody);
                        upper=stage.Bone(Root,"Neck"); head=stage.Part(Root,"Giraffe muzzle",ArcticCast.GiraffeHead);
                        break;
                    case AnimalKind.Runner:
                        body=stage.Part(Root,"Tundra runner",ArcticCast.RunnerBody);
                        upper=stage.Bone(Root,"Sleeve"); lower=stage.Bone(Root,"Palm");
                        legA=stage.Part(Root,"Runner leg",ArcticCast.RunnerLeg);
                        legB=stage.Part(Root,"Runner leg",ArcticCast.RunnerLeg);
                        break;
                    default:
                        body=stage.Part(Root,"Relay penguin",m=>ArcticCast.Penguin(m,false));
                        break;
                }
            }

            internal void Pose(ActorSpec animal,RunFrame f)
            {
                if(lastIndex!=animal.Index || f.Time<lastTime || f.Phase==RunPhase.Ready) moved=false;
                lastIndex=animal.Index; lastTime=f.Time;
                bool held=f.HolderIndex==animal.Index && (f.Phase==RunPhase.Held || f.Phase==RunPhase.Stacked);
                Vector3 target=V(held?f.X:animal.X,held?f.Y:animal.Y,held?-.25f:-.10f);
                float idle=Mathf.Sin(f.Time*2.4f+animal.Index);
                if(Kind==AnimalKind.Penguin)
                {
                    if(held){ stackEnd=Mathf.Lerp(animal.X,f.X-.10f,Mathf.Clamp01(f.PhaseTime/.13f)); moved=true; }
                    Root.localPosition=V(moved?stackEnd:animal.X,.27f,.10f);
                    body.localScale=V(1.08f,.87f,1);
                    return;
                }
                float offset=Kind==AnimalKind.Elephant?1.47f:Kind==AnimalKind.Giraffe?1.05f:.63f;
                Root.localPosition=V(animal.X-offset,0,.1f);
                target-=Root.localPosition;
                if(Kind==AnimalKind.Giraffe)
                {
                    head.localPosition=target;
                    head.localRotation=Quaternion.Euler(0,0,held?-13* Mathf.Sin(f.PhaseTime*5):idle*2);
                    Stretch(upper,V(.38f,1.68f),target+head.localRotation*V(-.48f,.19f));
                }
                else if(Kind==AnimalKind.Elephant)
                {
                    var basePoint=V(1.04f,1.65f,-.13f);
                    var elbow=Vector3.Lerp(basePoint,target,.50f)+V(.02f,held?-.32f:-.48f);
                    Stretch(upper,basePoint,elbow); Stretch(lower,elbow,target);
                }
                else
                {
                    float stride=Mathf.Sin(f.Time*10f+animal.Index);
                    body.localPosition=V(0,.042f*Mathf.Abs(stride));
                    legA.localPosition=V(-.18f,.60f,.16f); legB.localPosition=V(.12f,.61f,-.16f);
                    legA.localRotation=Quaternion.Euler(0,0,29f*stride);
                    legB.localRotation=Quaternion.Euler(0,0,-29f*stride);
                    Vector3 shoulder=V(.14f,1.34f,-.24f)+body.localPosition;
                    Vector3 elbow=Vector3.Lerp(shoulder,target,.50f)+V(.035f,-.16f);
                    Stretch(upper,shoulder,elbow); Stretch(lower,elbow,target);
                }
            }
        }

        // Mesh links start at +X origin. Only their length changes when a hand follows a captured pivot.
        static void Stretch(Transform link,Vector3 a,Vector3 b)
        {
            Vector3 d=b-a;
            link.localPosition=a;
            link.localRotation=Quaternion.FromToRotation(Vector3.right,d.normalized);
            link.localScale=V(d.magnitude,1,1);
        }

        static void MakeStreaks(ArcticMesh m)
        {
            m.Rod(V(-.77f,.13f),V(-1.64f,.16f),.024f,.005f,0xe6f7ec,5);
            m.Rod(V(-1.10f,-.07f),V(-2.01f,-.095f),.026f,.004f,0xb9e3e3,5);
            m.Rod(V(-.83f,-.22f),V(-1.34f,-.24f),.018f,.004f,0xf8f5dc,5);
        }

        static void MakeImpact(ArcticMesh m)
        {
            for(int k=0;k<7;k++)
            {
                float a=k*2*Mathf.PI/7+.16f;
                Vector3 d=V(Mathf.Cos(a),Mathf.Sin(a)),n=V(-d.y,d.x);
                m.Face(d*.69f+n*.038f,d*(.88f+.11f*(k%2)),d*.66f-n*.04f,ArcticCast.Gold,Vector3.back);
            }
        }

        Transform Bone(Transform parent,string key) => Part(parent,key,m=>ArcticCast.Link(m,key));
        Transform Part(Transform parent,string key,Action<ArcticMesh> build) => FromMesh(parent,key,Shape(key,build));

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

        static Transform Group(Transform parent,string key)
        {
            var result=new GameObject(key).transform;
            result.SetParent(parent,false);
            return result;
        }
        static void Toggle(Transform target,bool state)
        {
            if (target.gameObject.activeSelf!=state) target.gameObject.SetActive(state);
        }

        // Stage owns each generated mesh, texture and material exactly once across pooled renderers.
        void OnDestroy()
        {
            foreach(var mesh in meshes.Values) Destroy(mesh);
            if(skyMaterial) Destroy(skyMaterial);
            if(skyGradient) Destroy(skyGradient);
            palette?.Dispose();
            if(decor) Destroy(decor.gameObject);
        }
    }
}
