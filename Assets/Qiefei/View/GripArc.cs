using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 角色模板给出一组同级骨骼和弯曲参数，动画采样后才对齐接触端。
    // 每条曲线独立保存最近一次抓取姿势。主手、托手和象鼻可以共用计算，不共享状态。
    internal sealed class GripArc
    {
        const int Segments = 32;
        readonly Transform root, parent;
        readonly Transform[] joints;
        readonly Vector3[] rest, held;
        readonly Quaternion[] original, rotation;
        readonly float[] fraction;
        readonly Vector3[] arc = new Vector3[Segments + 1];
        readonly float[] length = new float[Segments + 1];
        float lastFade;
        bool captured;

        internal static void Validate(Transform root, Transform[] joints, SkinnedMeshRenderer skin)
        {
            if (joints == null || joints.Length < 2)
                throw new InvalidOperationException(root.name + " 缺少曲线控制骨");
            for (int i = 0; i < joints.Length; i++)
            {
                var t = joints[i];
                if (!t || t == root || !t.IsChildOf(root) || t.parent != joints[0].parent || Array.IndexOf(joints, t) != i)
                    throw new InvalidOperationException(root.name + " 控制骨必须在模板的同一父节点下，不能重复");
                if (i > 0 && (t.position - joints[i - 1].position).sqrMagnitude < 1e-10f)
                    throw new InvalidOperationException(root.name + " 相邻控制骨不能重合");
            }
            if (!skin) return;
            if (!skin.transform.IsChildOf(root) || !skin.sharedMesh)
                throw new InvalidOperationException(root.name + " 绑定姿势必须取自当前模板的蒙皮网格");
            var bones = skin.bones;
            int count = skin.sharedMesh.bindposeCount;
            void Require(Transform t)
            {
                int index = Array.IndexOf(bones, t);
                if (index < 0 || index >= count)
                    throw new InvalidOperationException(root.name + " 缺少控制骨或其父节点的绑定矩阵 " + t.name);
            }
            Require(joints[0].parent);
            foreach (var t in joints) Require(t);
        }

        internal GripArc(Transform root, Transform[] joints, SkinnedMeshRenderer skin)
        {
            this.root = root;
            this.joints = joints;
            parent = joints[0].parent;
            int n = joints.Length;
            rest = new Vector3[n];
            original = new Quaternion[n];
            held = new Vector3[n];
            rotation = new Quaternion[n];
            fraction = new float[n];
            // Jump: FBX 在 Unity 中的初始朝向可能来自待机动作。蒙皮矩阵记录的是画师实际绑定的姿势。
            var bones = skin ? skin.bones : null;
            var bind = skin ? skin.sharedMesh.bindposes : null;
            var toParent = skin ? bind[Array.IndexOf(bones, parent)] : Matrix4x4.identity;
            for (int i = 0; i < n; i++)
            {
                if (skin)
                {
                    var m = toParent * bind[Array.IndexOf(bones, joints[i])].inverse;
                    rest[i] = m.MultiplyPoint3x4(Vector3.zero);
                    original[i] = m.rotation;
                }
                else
                {
                    rest[i] = joints[i].localPosition;
                    original[i] = joints[i].localRotation;
                }
                if (i > 0) fraction[i] = fraction[i - 1] + Vector3.Distance(rest[i], rest[i - 1]);
            }
            for (int i = 1; i < n; i++) fraction[i] /= Mathf.Max(fraction[n - 1], 1e-6f);
        }

        static Vector3 Tangent(Vector3[] p, int i)
            => p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(0, i - 1)];

        Quaternion Orient(int i, Vector3 normal)
        {
            var from = Tangent(rest, i);
            var to = Tangent(held, i);
            if (from.sqrMagnitude < 1e-10f || to.sqrMagnitude < 1e-10f) return original[i];
            if (Vector3.Cross(from, normal).sqrMagnitude < 1e-10f || Vector3.Cross(to, normal).sqrMagnitude < 1e-10f)
                return Quaternion.FromToRotation(from, to) * original[i];
            // 长鼻卷回时也保持近侧朝向镜头，避免突然翻面。
            return Quaternion.LookRotation(to, normal) * Quaternion.Inverse(Quaternion.LookRotation(from, normal)) * original[i];
        }

        // 按绑定姿势的节长分配弧长。很近的目标需要收短控制柄，使末端在低位自然弯曲。
        void Fit(Vector3 target, Vector3 startHandle, Vector3 endHandle, float minimumHeight, float reach)
        {
            Vector3 a = root.InverseTransformPoint(parent.TransformPoint(rest[0]));
            Vector3 d = root.InverseTransformPoint(target);
            float size = reach > 0 ? Mathf.Clamp(Vector3.Distance(a, d) / reach, .14f, 1) : 1;
            Vector3 b = a + startHandle * size;
            Vector3 c = d + endHandle * size;
            b.y = Mathf.Max(b.y, minimumHeight);
            c.y = Mathf.Max(c.y, minimumHeight);
            arc[0] = a;
            for (int i = 1; i <= Segments; i++)
            {
                float t = i / (float)Segments, u = 1 - t;
                arc[i] = u*u*u*a + 3*u*u*t*b + 3*u*t*t*c + t*t*t*d;
                length[i] = length[i - 1] + Vector3.Distance(arc[i - 1], arc[i]);
            }
            int last = joints.Length - 1;
            held[0] = rest[0];
            held[last] = parent.InverseTransformPoint(target);
            int next = 1;
            for (int i = 1; i < last; i++)
            {
                float goal = length[Segments] * fraction[i];
                while (next < Segments && length[next] < goal) next++;
                float v = Mathf.InverseLerp(length[next - 1], length[next], goal);
                var p = Vector3.Lerp(arc[next - 1], arc[next], v);
                held[i] = parent.InverseTransformPoint(root.TransformPoint(p));
            }
        }

        internal void Reach(Vector3 target, Transform socket, Vector3 startHandle, Vector3 endHandle,
                            float minimumHeight, float reach, bool followTip)
        {
            int last = joints.Length - 1;
            var tip = joints[last];
            var normal = parent.InverseTransformDirection(root.forward);
            if (socket)
            {
                tip.localRotation = original[last];
                // 先用接触点估计末端方向，再扣除挂点在此朝向下的真实偏移。避免把最后一节折回静止朝向。
                if (followTip)
                {
                    Fit(target, startHandle, endHandle, minimumHeight, reach);
                    tip.localRotation = Orient(last, normal);
                }
                target -= socket.position - tip.position;
            }
            Fit(target, startHandle, endHandle, minimumHeight, reach);
            for (int i = 0; i <= last; i++)
            {
                joints[i].localPosition = held[i];
                if (i < last || !socket)
                    joints[i].localRotation = i == last && !followTip ? original[i] : Orient(i, normal);
                rotation[i] = joints[i].localRotation;
            }
            captured = true;
            lastFade = -1;
        }

        // 原速退出接力，不再追踪飞走的企鹅。暂停下第二次呈现同一帧不能叠加插值。
        internal bool Recover(float weight)
        {
            if (!captured || weight <= 0) { captured = false; return false; }
            if (weight == lastFade) return false;
            lastFade = weight;
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i].localPosition = Vector3.Lerp(joints[i].localPosition, held[i], weight);
                joints[i].localRotation = Quaternion.Slerp(joints[i].localRotation, rotation[i], weight);
            }
            return true;
        }

        internal void Reset() => captured = false;
    }
}
