using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 先让动画控制身体和表情，接住时再将同级蒙皮控制骨沿曲线摆放。
    // 模板指定挂点、控制骨和弯曲方向。这里只读取目标，不写入主角或规则层。
    [DisallowMultipleComponent]
    public sealed class GripCurvePose : ActorPoseDriver
    {
        [Tooltip("按从根到末端的顺序指定同级控制骨，绑定姿势决定骨节长度比例。")]
        public Transform[] joints;
        [Tooltip("嘴、手掌或鼻尖的接触挂点，位于头骨或末节下。")]
        public Transform grip;
        [Tooltip("使用独立头部时指定头骨和颈部连接点，头部保留动作片段的朝向。")]
        public Transform head, headJoint;
        [Tooltip("两端的贝塞尔控制柄，分别相对根部和末节，采用模板局部坐标，单位米。")]
        public Vector3 fromRoot, fromTip;
        [Tooltip("接住期间额外弯曲，动作中段达到最大值，单位米。")]
        public Vector3 curl;
        [Tooltip("两根控制柄的最低位置，避免低位接住时把手或鼻子折进雪地。")]
        public float minimumHeight = .09f;

        const int Segments = 32;
        readonly Vector3[] arc = new Vector3[Segments + 1];
        readonly float[] length = new float[Segments + 1];
        Vector3[] rest, pose;
        Quaternion[] restRotation, heldRotation;
        float[] fractions;
        Vector3 lastHead;
        float lastFade;
        bool captured;

        public override void ValidateRig()
        {
            bool Local(Transform t) => t && t != transform && t.IsChildOf(transform);
            if (joints == null || joints.Length < 2 || !Local(grip))
                throw new InvalidOperationException(name + " 缺少曲线控制骨或接触点");
            for (int i = 0; i < joints.Length; i++)
            {
                if (!Local(joints[i]) || joints[i].parent != joints[0].parent || Array.IndexOf(joints, joints[i]) != i)
                    throw new InvalidOperationException(name + " 控制骨必须位于同一父节点下，不能重复");
                if (i > 0 && (joints[i].position - joints[i - 1].position).sqrMagnitude < 1e-10f)
                    throw new InvalidOperationException(name + " 相邻控制骨不能重合");
            }
            if (head)
            {
                if (!Local(head) || Array.IndexOf(joints, head) >= 0 || !headJoint ||
                    !headJoint.IsChildOf(head) || !grip.IsChildOf(head))
                    throw new InvalidOperationException(name + " 接触点和连接点必须位于独立头骨下");
            }
            else if (!grip.IsChildOf(joints[joints.Length - 1]))
                throw new InvalidOperationException(name + " 接触点必须位于末节下");
        }

        void Awake()
        {
            if (joints == null || joints.Length < 2) return;
            rest = Array.ConvertAll(joints, j => j.localPosition);
            restRotation = Array.ConvertAll(joints, j => j.localRotation);
            pose = new Vector3[rest.Length];
            heldRotation = new Quaternion[rest.Length];
            fractions = new float[rest.Length];
            int last = rest.Length - 1;
            for (int i = 1; i <= last; i++)
                fractions[i] = fractions[i - 1] + Vector3.Distance(rest[i], rest[i - 1]);
            for (int i = 1; i <= last; i++)
                fractions[i] /= Mathf.Max(fractions[last], 1e-6f);
        }

        static Vector3 Tangent(Vector3[] p, int i)
            => p[Math.Min(i + 1, p.Length - 1)] - p[Math.Max(0, i - 1)];

        // 在模板朝向中保持前后侧不对调。单用最短弧朝向时，反向卷起的鼻节会绕轴翻转。
        static Quaternion Align(Vector3 from, Vector3 to, Vector3 normal)
        {
            if (from.sqrMagnitude < 1e-10f || to.sqrMagnitude < 1e-10f) return Quaternion.identity;
            if (Vector3.Cross(from, normal).sqrMagnitude < 1e-10f || Vector3.Cross(to, normal).sqrMagnitude < 1e-10f)
                return Quaternion.FromToRotation(from, to);
            return Quaternion.LookRotation(to, normal) * Quaternion.Inverse(Quaternion.LookRotation(from, normal));
        }

        // Jump: 按弧长分配骨节。鼻尖的节距远小于鼻根，直接等分参数会在弯曲处折出尖角。
        void Fit(Vector3 start, Vector3 end, float progress)
        {
            Transform parent = joints[0].parent;
            Vector3 a = transform.InverseTransformPoint(parent.TransformPoint(start));
            Vector3 d = transform.InverseTransformPoint(parent.TransformPoint(end));
            var extra = curl * Mathf.Sin(Mathf.PI * Mathf.Clamp01(progress));
            Vector3 b = a + fromRoot + extra;
            Vector3 c = d + fromTip + extra;
            b.y = Mathf.Max(b.y, minimumHeight);
            c.y = Mathf.Max(c.y, minimumHeight);
            arc[0] = a;
            for (int i = 1; i <= Segments; i++)
            {
                float t = i / (float)Segments, u = 1 - t;
                arc[i] = u*u*u*a + 3*u*u*t*b + 3*u*t*t*c + t*t*t*d;
                length[i] = length[i - 1] + Vector3.Distance(arc[i - 1], arc[i]);
            }

            int tip = joints.Length - 1;
            pose[0] = start;
            pose[tip] = end;
            int next = 1;
            for (int i = 1; i < tip; i++)
            {
                float goal = length[Segments] * fractions[i];
                while (next < Segments && length[next] < goal) next++;
                float v = Mathf.InverseLerp(length[next - 1], length[next], goal);
                Vector3 point = Vector3.Lerp(arc[next - 1], arc[next], v);
                pose[i] = parent.InverseTransformPoint(transform.TransformPoint(point));
            }
        }

        public override void Apply(in ActorContact contact)
        {
            if (!contact.Holding)
            {
                Recover(contact.GripFade);
                return;
            }
            if (rest == null) Awake();
            var parent = joints[0].parent;
            Vector3 goal = transform.TransformPoint(contact.Target);
            int tip = joints.Length - 1;
            Vector3 end;
            if (head)
            {
                head.position += goal - grip.position;
                lastHead = head.localPosition;
                end = headJoint.position;
            }
            else
            {
                // 末节保持握持朝向。先算出挂点相对它的偏移，避免沿曲线摆放后再拉伸。
                joints[tip].localRotation = restRotation[tip];
                end = goal - (grip.position - joints[tip].position);
            }
            Fit(rest[0], parent.InverseTransformPoint(end), contact.Progress);
            var normal = parent.InverseTransformDirection(transform.forward);
            for (int i = 0; i <= tip; i++)
            {
                joints[i].localPosition = pose[i];
                if (i < tip || head)
                    joints[i].localRotation = Align(Tangent(rest, i), Tangent(pose, i), normal) * restRotation[i];
                heldRotation[i] = joints[i].localRotation;
            }
            captured = true;
            lastFade = -1;
        }

        // 甩出以后只从最后的接触姿势退出，不再追着已飞走的企鹅。暂停时不重复混合。
        void Recover(float weight)
        {
            if (!captured || weight <= 0) { captured = false; return; }
            if (lastFade == weight) return;
            lastFade = weight;
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i].localPosition = Vector3.Lerp(joints[i].localPosition, pose[i], weight);
                joints[i].localRotation = Quaternion.Slerp(joints[i].localRotation, heldRotation[i], weight);
            }
            if (head) head.localPosition = Vector3.Lerp(head.localPosition, lastHead, weight);
        }

        public override void ResetPose() => captured = false;
    }
}
