using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Third-person representation of the other player. It uses the same NPC
    // human models as the prologue (a standing/walk mesh and the seated mesh)
    // and drives the bones procedurally: the FBX files carry no animation
    // clips, so walking, crouching, sitting, breathing and head/body look are
    // built from the rest pose of the imported skeleton.
    public sealed class RemotePlayerAvatar : MonoBehaviour
    {
        private const string WalkResource = "Ermo/Human/humano@Walk";
        private const string SeatedResource = "Ermo/Human/humano@Idle_Sentado";
        private static readonly string[] Textures =
        {
            "textura_personagem_09_polo_loiro_oculos",
            "textura_personagem_02_negro_jaqueta_verde",
            "textura_personagem_03_ruivo_sardas_vinho",
            "textura_personagem_06_bronzeado_azul_marinho"
        };

        private struct RestBone
        {
            public Transform bone;
            public Quaternion localRotation;
            public Vector3 localPosition;
        }

        private readonly List<RestBone> walkRest = new List<RestBone>();
        private readonly List<RestBone> sitRest = new List<RestBone>();
        private Transform walkRoot, sitRoot;
        private Transform walkHips, sitHips, sitNeck, sitHead;
        private Transform sitLUpperArm, sitRUpperArm, sitLLowerArm, sitRLowerArm;
        private Transform walkNeck, walkHead, walkChest, walkSpine;
        private Transform lUpperLeg, rUpperLeg, lLowerLeg, rLowerLeg, lFoot, rFoot;
        private Transform lUpperArm, rUpperArm, lLowerArm, rLowerArm;
        private Vector3 walkHipsRestPos, sitHipsRestPos;
        private bool initialized;
        private bool seatedModel;
        private float walkPhase;
        private Vector3 currentPosition, lastTargetPosition;
        private float currentYaw, currentPitch, currentRoll;
        private bool hasPose;
        private float smoothedSpeed;

        public void Initialize(int textureIndex = 0)
        {
            if (initialized && (walkRoot != null || sitRoot != null)) return;
            initialized = true;
            var material = CreateMaterial(textureIndex);
            walkRoot = BuildModel(WalkResource, material, walkRest, transform);
            if (walkRoot != null)
            {
                walkHips = Find(walkRoot, "Hips");
                walkChest = Find(walkRoot, "Chest");
                walkSpine = Find(walkRoot, "Spine");
                walkNeck = Find(walkRoot, "Neck");
                walkHead = Find(walkRoot, "Head");
                lUpperLeg = Find(walkRoot, "LeftUpperLeg");
                rUpperLeg = Find(walkRoot, "RightUpperLeg");
                lLowerLeg = Find(walkRoot, "LeftLowerLeg");
                rLowerLeg = Find(walkRoot, "RightLowerLeg");
                lFoot = Find(walkRoot, "LeftFoot");
                rFoot = Find(walkRoot, "RightFoot");
                lUpperArm = Find(walkRoot, "LeftUpperArm");
                rUpperArm = Find(walkRoot, "RightUpperArm");
                lLowerArm = Find(walkRoot, "LeftLowerArm");
                rLowerArm = Find(walkRoot, "RightLowerArm");
                if (walkHips != null) walkHipsRestPos = walkHips.localPosition;
            }
            sitRoot = BuildModel(SeatedResource, material, sitRest, transform);
            if (sitRoot != null)
            {
                sitHips = Find(sitRoot, "Hips");
                sitNeck = Find(sitRoot, "Neck");
                sitHead = Find(sitRoot, "Head");
                sitLUpperArm = Find(sitRoot, "LeftUpperArm");
                sitRUpperArm = Find(sitRoot, "RightUpperArm");
                sitLLowerArm = Find(sitRoot, "LeftLowerArm");
                sitRLowerArm = Find(sitRoot, "RightLowerArm");
                if (sitHips != null) sitHipsRestPos = sitHips.localPosition;
            }
            if (sitRoot != null) sitRoot.gameObject.SetActive(false);
            if (walkRoot != null) walkRoot.gameObject.SetActive(true);
        }

        private static Material CreateMaterial(int index)
        {
            string textureName = Textures[Mathf.Abs(index) % Textures.Length];
            Texture2D texture = Resources.Load<Texture2D>("Ermo/Human/texturas/" + textureName);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { name = "Remote player — " + textureName };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            else material.mainTexture = texture;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            else material.color = Color.white;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .08f);
            return material;
        }

        private static Transform BuildModel(string resource, Material material, List<RestBone> rest, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null) return null;
            var instance = Instantiate(prefab, parent);
            instance.name = "Model " + resource.Substring(resource.LastIndexOf('@') + 1);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            var animator = instance.GetComponentInChildren<Animator>(true);
            if (animator != null) animator.enabled = false;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                int slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                var materials = new Material[slots];
                for (int i = 0; i < slots; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                if (collider != null) Destroy(collider);
            rest.Clear();
            foreach (var bone in instance.GetComponentsInChildren<Transform>(true))
                rest.Add(new RestBone
                {
                    bone = bone,
                    localRotation = bone.localRotation,
                    localPosition = bone.localPosition
                });
            return instance.transform;
        }

        private static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                if (bone.name == name) return bone;
            return null;
        }

        public void SetVisible(bool visible)
        {
            if (!initialized || (walkRoot == null && sitRoot == null)) Initialize();
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        // Prologue bus: the other passenger sits on the seat beside seat 14
        // and goes through the same departure / crash motion as the host.
        public void SetPrologueSeated(Vector3 worldFeet, Quaternion worldRotation, float headPitch, float headYaw)
        {
            if (!initialized || (walkRoot == null && sitRoot == null)) Initialize();
            EnsureModel(true);
            hasPose = true;
            currentPosition = worldFeet;
            transform.position = worldFeet;
            transform.rotation = worldRotation;
            currentYaw = transform.eulerAngles.y;
            AnimateSeated(Time.deltaTime, headPitch, headYaw);
        }

        // Gameplay: interpolated avatar with body yaw + head pitch following
        // the remote player's camera and procedural walk/crouch/bike animation.
        public void SetGameplayPose(Vector3 worldFeet, float yaw, float pitch, float roll,
            float headYaw, bool crouch, bool seated, bool moving, bool running, bool waking,
            bool onBike = false)
        {
            if (!initialized || (walkRoot == null && sitRoot == null)) Initialize();
            bool useSeated = seated || onBike;
            EnsureModel(useSeated);
            float dt = Mathf.Max(Time.deltaTime, .0001f);
            if (!hasPose || (worldFeet - lastTargetPosition).sqrMagnitude > 16f)
            {
                currentPosition = worldFeet;
                currentYaw = yaw;
                hasPose = true;
                smoothedSpeed = 0f;
            }
            else
            {
                float travelled = Vector3.Distance(
                    new Vector3(worldFeet.x, 0f, worldFeet.z),
                    new Vector3(lastTargetPosition.x, 0f, lastTargetPosition.z));
                float instant = travelled / dt;
                if (travelled < 4f)
                    smoothedSpeed = Mathf.Lerp(smoothedSpeed, instant, 1f - Mathf.Exp(-10f * dt));
                else smoothedSpeed = 0f;
                float smoothRate = onBike ? 28f : 18f;
                currentPosition = Vector3.Lerp(currentPosition, worldFeet, 1f - Mathf.Exp(-smoothRate * dt));
                currentYaw = Mathf.LerpAngle(currentYaw, yaw, 1f - Mathf.Exp(-smoothRate * dt));
            }
            lastTargetPosition = worldFeet;
            bool isMoving = moving || smoothedSpeed > .25f;
            Quaternion rot = Quaternion.Euler(0f, currentYaw, 0f);
            if (onBike) rot *= Quaternion.Euler(0f, 0f, roll);
            else if (waking && !useSeated) rot *= Quaternion.Euler(0f, 0f, 82f);
            transform.rotation = rot;
            Vector3 offset = Vector3.zero;
            if (onBike) offset = rot * new Vector3(0f, .24f, 0f);
            else if (waking && !useSeated) offset = Vector3.up * .12f;
            transform.position = currentPosition + offset;
            currentPitch = pitch;
            currentRoll = roll;

            if (useSeated)
            {
                AnimateSeated(dt, onBike ? pitch : -3f, headYaw, onBike);
                return;
            }
            AnimateStanding(dt, crouch, isMoving, running, pitch, headYaw, roll);
        }

        private void EnsureModel(bool useSeated)
        {
            if (seatedModel == useSeated) return;
            seatedModel = useSeated;
            if (walkRoot != null) walkRoot.gameObject.SetActive(!useSeated);
            if (sitRoot != null) sitRoot.gameObject.SetActive(useSeated);
            walkPhase = 0f;
        }

        private void ResetRest(List<RestBone> rest)
        {
            for (int i = 0; i < rest.Count; i++)
            {
                var entry = rest[i];
                if (entry.bone == null) continue;
                entry.bone.localRotation = entry.localRotation;
                entry.bone.localPosition = entry.localPosition;
            }
        }

        private static void RotateModelSpace(Transform model, Transform bone, Vector3 axis, float degrees)
        {
            if (model == null || bone == null || Mathf.Abs(degrees) < .0001f) return;
            Quaternion worldDelta = model.rotation * Quaternion.AngleAxis(degrees, axis) * Quaternion.Inverse(model.rotation);
            bone.rotation = worldDelta * bone.rotation;
        }

        private void AnimateSeated(float dt, float headPitch, float headYaw, bool onBike = false)
        {
            ResetRest(sitRest);
            if (sitRoot == null) return;
            float time = Time.time;
            if (sitHips != null && sitHips != sitRoot)
            {
                float breathe = Mathf.Sin(time * 1.7f) * .006f;
                sitHips.position += sitRoot.up * breathe;
            }
            if (onBike)
            {
                // Both rider and pillion sit with arms extended forward and
                // downward at 45 degrees (gripping the handlebars / holding on).
                RotateModelSpace(sitRoot, sitLUpperArm, Vector3.right, -45f);
                RotateModelSpace(sitRoot, sitRUpperArm, Vector3.right, -45f);
                RotateModelSpace(sitRoot, sitLUpperArm, Vector3.forward, -6f);
                RotateModelSpace(sitRoot, sitRUpperArm, Vector3.forward, 6f);
                RotateModelSpace(sitRoot, sitLLowerArm, Vector3.right, -12f);
                RotateModelSpace(sitRoot, sitRLowerArm, Vector3.right, -12f);
            }
            if (sitHead != null)
            {
                float sway = Mathf.Sin(time * 1.1f) * 1.2f;
                RotateModelSpace(sitRoot, sitNeck, Vector3.right, Mathf.Clamp(headPitch, -40f, 40f) * .4f);
                RotateModelSpace(sitRoot, sitNeck, Vector3.up, Mathf.Clamp(headYaw, -60f, 60f) * .4f);
                RotateModelSpace(sitRoot, sitHead, Vector3.right, Mathf.Clamp(headPitch, -40f, 40f) * .6f + sway * .3f);
                RotateModelSpace(sitRoot, sitHead, Vector3.up, Mathf.Clamp(headYaw, -60f, 60f) * .6f + sway);
            }
        }

        private void AnimateStanding(float dt, bool crouch, bool moving, bool running,
            float headPitch, float headYaw, float roll)
        {
            ResetRest(walkRest);
            if (walkRoot == null) return;
            float time = Time.time;
            float strideSpeed = running ? 13f : 8f;
            if (moving) walkPhase += dt * strideSpeed;
            else walkPhase = Mathf.LerpAngle(walkPhase, 0f, 1f - Mathf.Exp(-6f * dt));

            float stride = moving ? (running ? 42f : 29f) : 0f;
            float swing = Mathf.Sin(walkPhase) * stride;
            float crouchAmount = crouch ? 1f : 0f;

            if (walkHips != null)
            {
                float drop = crouch ? .42f : 0f;
                float bob = moving ? Mathf.Abs(Mathf.Sin(walkPhase)) * (running ? .045f : .025f) : 0f;
                float breathe = Mathf.Sin(time * 1.6f) * .006f;
                walkHips.position += walkRoot.up * (-drop + bob + breathe);
                if (crouch) walkHips.position += walkRoot.forward * .06f;
            }

            if (!crouch)
            {
                RotateModelSpace(walkRoot, lUpperLeg, Vector3.right, -swing);
                RotateModelSpace(walkRoot, rUpperLeg, Vector3.right, swing);
                float leftBend = Mathf.Max(0f, Mathf.Sin(walkPhase + .4f)) * (running ? 55f : 32f);
                float rightBend = Mathf.Max(0f, Mathf.Sin(walkPhase + Mathf.PI + .4f)) * (running ? 55f : 32f);
                RotateModelSpace(walkRoot, lLowerLeg, Vector3.right, leftBend);
                RotateModelSpace(walkRoot, rLowerLeg, Vector3.right, rightBend);
                RotateModelSpace(walkRoot, lFoot, Vector3.right, -leftBend * .35f);
                RotateModelSpace(walkRoot, rFoot, Vector3.right, -rightBend * .35f);

                RotateModelSpace(walkRoot, lUpperArm, Vector3.right, swing * .65f);
                RotateModelSpace(walkRoot, rUpperArm, Vector3.right, -swing * .65f);
                RotateModelSpace(walkRoot, lLowerArm, Vector3.right, -Mathf.Abs(swing) * .35f - 6f);
                RotateModelSpace(walkRoot, rLowerArm, Vector3.right, -Mathf.Abs(swing) * .35f - 6f);
                // Slight outward arm clearance so the model's hands do not
                // intersect the torso while swinging.
                RotateModelSpace(walkRoot, lUpperArm, Vector3.forward, -4f);
                RotateModelSpace(walkRoot, rUpperArm, Vector3.forward, 4f);
            }
            else
            {
                // Knees bent, torso lowered and leaning forward.
                RotateModelSpace(walkRoot, lUpperLeg, Vector3.right, -52f);
                RotateModelSpace(walkRoot, rUpperLeg, Vector3.right, -52f);
                RotateModelSpace(walkRoot, lLowerLeg, Vector3.right, 78f);
                RotateModelSpace(walkRoot, rLowerLeg, Vector3.right, 78f);
                RotateModelSpace(walkRoot, lFoot, Vector3.right, -26f);
                RotateModelSpace(walkRoot, rFoot, Vector3.right, -26f);
                RotateModelSpace(walkRoot, lUpperArm, Vector3.right, -18f);
                RotateModelSpace(walkRoot, rUpperArm, Vector3.right, -18f);
                RotateModelSpace(walkRoot, lLowerArm, Vector3.right, -28f);
                RotateModelSpace(walkRoot, rLowerArm, Vector3.right, -28f);
                if (moving)
                {
                    float step = Mathf.Sin(walkPhase * 1.1f) * 12f;
                    RotateModelSpace(walkRoot, lUpperLeg, Vector3.right, step);
                    RotateModelSpace(walkRoot, rUpperLeg, Vector3.right, -step);
                }
            }

            if (walkChest != null)
            {
                float breathing = Mathf.Sin(time * 1.45f) * 1.4f;
                float lean = crouch ? 14f : (running ? 6f : 1.5f);
                RotateModelSpace(walkRoot, walkChest, Vector3.right, lean + breathing);
                RotateModelSpace(walkRoot, walkChest, Vector3.forward, roll * .15f);
            }
            if (walkNeck != null)
            {
                float pitch = Mathf.Clamp(headPitch, -55f, 55f);
                float yaw = Mathf.Clamp(headYaw, -65f, 65f);
                RotateModelSpace(walkRoot, walkNeck, Vector3.right, pitch * .4f);
                RotateModelSpace(walkRoot, walkNeck, Vector3.up, yaw * .4f);
                float idle = Mathf.Sin(time * .9f) * 1.1f;
                if (walkHead != null)
                {
                    RotateModelSpace(walkRoot, walkHead, Vector3.right, pitch * .6f + idle * .5f);
                    RotateModelSpace(walkRoot, walkHead, Vector3.up, yaw * .6f);
                }
            }
            _ = crouchAmount;
        }
    }
}
