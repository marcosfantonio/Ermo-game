using UnityEngine;

namespace Ermo
{
    // Humano do laboratório de jogos: braços cruzados e o olhar seguindo o
    // jogador. O modelo é o humano@Idle_Pe do prólogo; a pose dos braços é
    // montada em espaço do próprio modelo para não depender dos eixos locais
    // dos ossos importados do FBX.
    public sealed class SchoolMarlonHuman : MonoBehaviour
    {
        Transform human;
        Transform neck, head;
        Quaternion baseNeck, baseHead;
        float lookYaw, lookPitch;

        public void Initialize()
        {
            human = transform;
            Transform leftUpper = Find("LeftUpperArm");
            Transform rightUpper = Find("RightUpperArm");
            Transform leftLower = Find("LeftLowerArm");
            Transform rightLower = Find("RightLowerArm");
            Transform leftHand = Find("LeftHand");
            Transform rightHand = Find("RightHand");

            if (leftUpper != null && leftLower != null)
            {
                float side = Side(leftUpper);
                Aim(leftUpper, leftLower, new Vector3(side * .10f, -.92f, .38f));
            }
            if (rightUpper != null && rightLower != null)
            {
                float side = Side(rightUpper);
                Aim(rightUpper, rightLower, new Vector3(side * .10f, -.92f, .36f));
            }
            if (leftLower != null && leftHand != null)
                Aim(leftLower, leftHand, new Vector3(-Side(leftLower) * .95f, .30f, .16f));
            if (rightLower != null && rightHand != null)
                Aim(rightLower, rightHand, new Vector3(-Side(rightLower) * .95f, .20f, .24f));

            neck = Find("Neck");
            head = Find("Head");
            if (neck != null) baseNeck = Quaternion.Inverse(human.rotation) * neck.rotation;
            if (head != null) baseHead = Quaternion.Inverse(human.rotation) * head.rotation;
        }

        // Rotaciona o osso pai para que a direção até o filho aponte para
        // targetLocal (em coordenadas do humano).
        void Aim(Transform bone, Transform child, Vector3 targetLocal)
        {
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < .00001f) return;
            Vector3 target = human.TransformDirection(targetLocal);
            bone.rotation = Quaternion.FromToRotation(current.normalized, target.normalized) * bone.rotation;
        }

        float Side(Transform bone)
        {
            float x = human.InverseTransformPoint(bone.position).x;
            return x <= 0f ? -1f : 1f;
        }

        Transform Find(string boneName)
        {
            foreach (var bone in GetComponentsInChildren<Transform>(true))
                if (bone.name == boneName) return bone;
            return null;
        }

        void LateUpdate()
        {
            if (human == null || head == null) return;
            var world = SchoolWorld.Instance;
            if (world == null || world.Player == null) return;
            Transform player = world.Player;
            Vector3 eye = player.position + Vector3.up * 1.6f;
            var walker = player.GetComponent<FirstPersonWalker>();
            if (walker != null && walker.View != null) eye = walker.View.transform.position;

            Vector3 direction = eye - head.position;
            if (direction.sqrMagnitude < .0001f) return;
            Vector3 local = human.InverseTransformDirection(direction.normalized);
            float targetYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -65f, 65f);
            float targetPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg,
                                            -30f, 30f);
            float t = 1f - Mathf.Exp(-9f * Time.deltaTime);
            lookYaw = Mathf.LerpAngle(lookYaw, targetYaw, t);
            lookPitch = Mathf.Lerp(lookPitch, targetPitch, t);

            Quaternion look = Quaternion.Euler(lookPitch, lookYaw, 0f);
            if (neck != null)
                neck.rotation = human.rotation *
                    Quaternion.Euler(lookPitch * .4f, lookYaw * .4f, 0f) * baseNeck;
            head.rotation = human.rotation * look * baseHead;
        }
    }
}
