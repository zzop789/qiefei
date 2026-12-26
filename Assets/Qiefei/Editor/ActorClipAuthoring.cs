using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Qiefei
{
    // Authoring recipes create ordinary editable clips. Preview limb poses and runtime contact IK share +X link axes.
    internal static class ActorClipAuthoring
    {
        internal static string[] States(string role)
        {
            switch (role)
            {
                case "HeroPenguin": return new[] {"Drop","Impact","Tumble","Glide","Caught","Slide"};
                case "SnowBatter": return new[] {"Idle","Charge","Swing","Miss","Recover"};
                case "Elephant": return new[] {"Idle","Catch","Coil","Release","Recover"};
                case "Giraffe": return new[] {"Idle","Catch","Sweep","Release","Recover"};
                case "Runner": return new[] {"Run","Catch","Carry","Release","Recover"};
                default: return new[] {"Idle","Catch","Stack","Release","Recover"};
            }
        }

        static float Arch(float t) => Mathf.Sin(Mathf.PI*t);
        static float Wave(float t) => Mathf.Sin(Mathf.PI*2*t);

        // Body compression, extension, spine angle and individual penguin wing rotation.
        static Vector4 BodyPose(string role, string state, float t)
        {
            float p = Arch(t), w = Wave(t);
            switch (state)
            {
                case "Impact": return new Vector4(96*(1-t)*(1-t), 68*p, -16*(1-t)+8*p, -27*p);
                case "Drop": return new Vector4(2,18+5*w, 3*w, 14+5*w);
                case "Tumble": return new Vector4(22+11*w,0, 10*w,-29+8*w);
                case "Glide": return new Vector4(0,26+4*w, 2*w,16+3*w);
                case "Caught": return new Vector4(72-36*t,0,-7+3*t,-18);
                // 接地后维持躯干厚度。只有真实击打和肚皮跳调用 Impact 的短促挤压。
                case "Slide": return new Vector4(2+w,18+2*w,1+.6f*w,11+2*w);
                case "Charge": return new Vector4(68*t,0,-14*t,0);
                case "Swing": return new Vector4(68*(1-t),38*p,-14+30*t,0);
                case "Miss": return new Vector4(28*p,16*(1-t),16*(1-t),0);
                case "Catch": return new Vector4((role=="RelayPenguin"?92:68)*p+18*t,0,-10*p,-14*p);
                case "Stack": return new Vector4(57+18*p,0,-5,-20);
                case "Coil": return new Vector4(20+42*p,22*t,-6+17*p,0);
                case "Sweep": return new Vector4(18+24*p,29*t,12*w,0);
                case "Carry": return new Vector4(20+12*p,5,7+3*w,0);
                case "Release": return new Vector4(9*(1-t),58*(1-t),13*(1-t),16*(1-t));
                case "Recover": return new Vector4(20*p,12*(1-t),6*(1-t),6*(1-t));
                case "Run": return new Vector4(8+5*w,6-4*w,4+3*w,0);
                default: return new Vector4(5+4*w,3-2*w,2*w,3*w);
            }
        }

        struct PartPose
        {
            internal string Name;
            internal Vector3 Position, Scale;
            internal Quaternion Rotation;
            internal PartPose(string name, Vector3 position, Quaternion rotation, Vector3 scale)
            { Name=name; Position=position; Rotation=rotation; Scale=scale; }
        }

        static PartPose Link(string name, Vector3 a, Vector3 b)
        {
            var d = b-a;
            return new PartPose(name,a,Quaternion.FromToRotation(Vector3.right,d.normalized),new Vector3(d.magnitude,1,1));
        }
        static Quaternion Z(float z) => Quaternion.Euler(0,0,z);
        static Vector3 V(float x,float y,float z=0) => new Vector3(x,y,z);

        // Curves include preview contact paths. In the player the exact receiving muzzle, hand and trunk track the rule pivot.
        static IEnumerable<PartPose> Limbs(string role,string state,float t)
        {
            float w = Wave(t);
            float reach = state == "Catch" ? .24f*t : state == "Release" ? 1-t :
                state == "Coil" || state == "Sweep" || state == "Carry" ? .24f+.76f*t : 0;
            if (role == "Elephant")
            {
                Vector3 a=V(1.04f,1.65f,-.13f), b=V(1.47f+reach*.85f,.53f+reach*1.35f,-.21f);
                Vector3 elbow=Vector3.Lerp(a,b,.49f)+V(-.05f-.48f*Arch(reach),-.39f);
                yield return Link("UpperTrunk",a,elbow); yield return Link("LowerTrunk",elbow,b);
            }
            else if (role == "Giraffe")
            {
                Vector3 head=V(1.05f+reach*.90f,3.15f+.22f*Arch(reach),-.1f);
                Quaternion angle=Z(reach*17);
                yield return new PartPose("Head",head,angle,Vector3.one);
                yield return Link("Neck",V(.38f,1.68f),head+angle*V(-.48f,.19f));
            }
            else if (role == "Runner")
            {
                yield return new PartPose("LegA",V(-.18f,.60f,.16f),Z(29*w),Vector3.one);
                yield return new PartPose("LegB",V(.12f,.61f,-.16f),Z(-29*w),Vector3.one);
                Vector3 a=V(.14f,1.34f,-.24f), b=V(.63f+reach*.49f,1.06f+reach*.4f,-.17f);
                Vector3 elbow=Vector3.Lerp(a,b,.5f)+V(.035f,-.16f);
                yield return Link("Sleeve",a,elbow); yield return Link("Palm",elbow,b);
            }
            else if (role == "SnowBatter")
            {
                float swing=state=="Swing" ? t : state=="Recover" || state=="Miss" ? 1-t : 0;
                PenguinRun.BatTip(swing,out float x,out float y);
                float deg=Mathf.Atan2(y-PenguinRun.BatPivotY,x-PenguinRun.BatPivotX)*Mathf.Rad2Deg;
                yield return new PartPose("Bat",V(.49f,PenguinRun.BatPivotY,-.54f),Z(deg),Vector3.one);
            }
        }

        internal static void SetRestPose(string role, Transform root)
        {
            foreach (var part in Limbs(role, States(role)[0], 0))
            {
                var bone = root.Find(part.Name);
                bone.localPosition = part.Position;
                bone.localRotation = part.Rotation;
                bone.localScale = part.Scale;
            }
        }

        internal static AnimationClip Clip(string role, string state)
        {
            var clip = new AnimationClip { name=state,frameRate=30 };
            var curves = new Dictionary<EditorCurveBinding, AnimationCurve>();
            void Key(string path,Type type,string property,float time,float value)
            {
                var binding=EditorCurveBinding.FloatCurve(path,type,property);
                if(!curves.TryGetValue(binding,out var curve)) curves[binding]=curve=new AnimationCurve();
                curve.AddKey(time,value);
            }
            void Rotation(string path,Quaternion q,float time)
            {
                Key(path,typeof(Transform),"m_LocalRotation.x",time,q.x);
                Key(path,typeof(Transform),"m_LocalRotation.y",time,q.y);
                Key(path,typeof(Transform),"m_LocalRotation.z",time,q.z);
                Key(path,typeof(Transform),"m_LocalRotation.w",time,q.w);
            }
            for(int i=0;i<=12;i++)
            {
                float t=i/12f;
                var pose=BodyPose(role,state,t);
                Key("Torso/Skin",typeof(SkinnedMeshRenderer),"blendShape.Compression",t,pose.x);
                Key("Torso/Skin",typeof(SkinnedMeshRenderer),"blendShape.Extension",t,pose.y);
                Rotation("Torso/RootBone/Spine",Z(pose.z),t);
                Rotation("Torso/RootBone/Wing",Quaternion.Euler(pose.w,0,pose.w*.23f),t);
                foreach (var part in Limbs(role,state,t))
                {
                    Key(part.Name,typeof(Transform),"m_LocalPosition.x",t,part.Position.x);
                    Key(part.Name,typeof(Transform),"m_LocalPosition.y",t,part.Position.y);
                    Key(part.Name,typeof(Transform),"m_LocalPosition.z",t,part.Position.z);
                    Rotation(part.Name,part.Rotation,t);
                    Key(part.Name,typeof(Transform),"m_LocalScale.x",t,part.Scale.x);
                    Key(part.Name,typeof(Transform),"m_LocalScale.y",t,part.Scale.y);
                    Key(part.Name,typeof(Transform),"m_LocalScale.z",t,part.Scale.z);
                }
            }
            foreach (var item in curves) AnimationUtility.SetEditorCurve(clip,item.Key,item.Value);
            clip.EnsureQuaternionContinuity();
            return clip;
        }
    }
}
