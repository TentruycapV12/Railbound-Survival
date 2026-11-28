using UnityEngine;

namespace TrainSimulator.AI
{
    public class ZombieProceduralAnimator : MonoBehaviour
    {
        private struct BoneRef
        {
            public Transform tr;
            public Quaternion initLocalRot;
            public Vector3 localRightAxis;
            public Vector3 localForwardAxis;
            public Vector3 localUpAxis;
            public bool valid;
        }

        private BoneRef hips, spine, head;
        private BoneRef armL, armR, forearmL, forearmR;
        private BoneRef thighL, thighR, calfL, calfR;

        private float phase;
        private float attackAnimTimer = 0f;
        private float deathBlend = 0f;
        private Vector3 hipsInitLocalPos;

        public float MoveSpeed { get; set; }
        public bool IsDead { get; set; }

        private void Awake()
        {
            Animator anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.runtimeAnimatorController != null)
            {
                // Yield control to the active AnimatorController (e.g., AC_ZombieMale)
                enabled = false;
                return;
            }

            if (anim != null && anim.isHuman)
            {
                hips = CacheBone(anim.GetBoneTransform(HumanBodyBones.Hips));
                spine = CacheBone(anim.GetBoneTransform(HumanBodyBones.Spine));
                head = CacheBone(anim.GetBoneTransform(HumanBodyBones.Head));
                armL = CacheBone(anim.GetBoneTransform(HumanBodyBones.LeftUpperArm));
                armR = CacheBone(anim.GetBoneTransform(HumanBodyBones.RightUpperArm));
                forearmL = CacheBone(anim.GetBoneTransform(HumanBodyBones.LeftLowerArm));
                forearmR = CacheBone(anim.GetBoneTransform(HumanBodyBones.RightLowerArm));
                thighL = CacheBone(anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg));
                thighR = CacheBone(anim.GetBoneTransform(HumanBodyBones.RightUpperLeg));
                calfL = CacheBone(anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg));
                calfR = CacheBone(anim.GetBoneTransform(HumanBodyBones.RightLowerLeg));

                if (hips.valid) hipsInitLocalPos = hips.tr.localPosition;
                anim.enabled = false;
            }
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private BoneRef CacheBone(Transform bone)
        {
            BoneRef br = new BoneRef();
            if (bone == null) return br;
            br.tr = bone;
            br.initLocalRot = bone.localRotation;
            Quaternion inv = Quaternion.Inverse(bone.rotation);
            br.localRightAxis = (inv * transform.right).normalized;
            br.localForwardAxis = (inv * transform.forward).normalized;
            br.localUpAxis = (inv * transform.up).normalized;
            br.valid = true;
            return br;
        }

        public void TriggerAttack()
        {
            attackAnimTimer = 0.48f;
        }

        private void LateUpdate()
        {
            if (!hips.valid) return;

            float dt = Time.deltaTime;
            if (IsDead)
            {
                deathBlend = Mathf.Min(1f, deathBlend + dt * 3.5f);
                ApplyRot(hips, -85f * deathBlend, 0f, 0f);
                hips.tr.localPosition = Vector3.Lerp(hipsInitLocalPos, hipsInitLocalPos + new Vector3(0f, -0.75f, 0f), deathBlend);
                ApplyRot(armL, -25f * deathBlend, 0f, -30f * deathBlend);
                ApplyRot(armR, -20f * deathBlend, 0f, 35f * deathBlend);
                return;
            }

            float speedNorm = Mathf.Clamp01(MoveSpeed / 3.5f);
            phase += dt * (2.2f + speedNorm * 6.5f);

            float stride = Mathf.Sin(phase) * 34f * speedNorm;
            float sway = Mathf.Cos(phase * 0.5f) * (3f + 5f * speedNorm);
            float hunch = 14f + 10f * speedNorm;

            // Attack swing
            float atkWave = 0f;
            if (attackAnimTimer > 0f)
            {
                attackAnimTimer -= dt;
                atkWave = Mathf.Sin((attackAnimTimer / 0.48f) * Mathf.PI);
            }

            // Hips & Spine hunch
            hips.tr.localPosition = hipsInitLocalPos + new Vector3(0f, Mathf.Abs(Mathf.Sin(phase)) * 0.05f * speedNorm, 0f);
            ApplyRot(hips, 0f, 0f, sway * 0.5f);
            ApplyRot(spine, hunch + atkWave * 18f, 0f, sway);
            ApplyRot(head, -hunch * 0.6f + Mathf.Sin(phase * 1.3f) * 6f, Mathf.Cos(phase * 0.7f) * 10f, 0f);

            // Zombie outstretched arms + swipe
            float armRaise = -72f - atkWave * 42f + Mathf.Sin(phase) * 8f * speedNorm;
            ApplyRot(armL, armRaise, 10f, 65f);
            ApplyRot(armR, armRaise - 6f, -10f, -65f);
            ApplyRot(forearmL, -25f - atkWave * 20f, 0f, 0f);
            ApplyRot(forearmR, -28f - atkWave * 20f, 0f, 0f);

            // Legs stride
            ApplyRot(thighL, stride, 0f, 0f);
            ApplyRot(thighR, -stride, 0f, 0f);
            ApplyRot(calfL, Mathf.Max(0f, -stride) * 0.9f, 0f, 0f);
            ApplyRot(calfR, Mathf.Max(0f, stride) * 0.9f, 0f, 0f);
        }

        private void ApplyRot(BoneRef b, float pitchRight, float yawUp, float rollFwd)
        {
            if (!b.valid) return;
            Quaternion q = Quaternion.AngleAxis(pitchRight, b.localRightAxis)
                         * Quaternion.AngleAxis(yawUp, b.localUpAxis)
                         * Quaternion.AngleAxis(rollFwd, b.localForwardAxis);
            b.tr.localRotation = b.initLocalRot * q;
        }
    }
}
