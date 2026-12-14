using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Light procedural idle layered over the posed human FBX models: subtle
    // breathing and weight shifts, with gentle head/arm motion for people
    // looking at a phone. Keeps every passenger alive without extra clips.
    public sealed class PrologoHumanIdle : MonoBehaviour
    {
        private struct Bone
        {
            public Transform transform;
            public Quaternion rotation;
            public Vector3 euler;
            public float speed;
            public float scale;
        }

        private readonly List<Bone> bones = new List<Bone>();
        private float phase;

        public void Initialize(float seed, bool seated, bool phone)
        {
            phase = seed;
            float body = seated ? .75f : 1f;
            float arm = phone ? 1.1f : (seated ? .55f : 1.6f);
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                switch (bone.name)
                {
                    case "Hips":
                        Add(bone, new Vector3(.5f, 1.1f, .5f) * body, .65f, 1f);
                        break;
                    case "Spine":
                        Add(bone, new Vector3(1.2f, .7f, .8f) * body, 1.0f, 1.2f);
                        break;
                    case "Chest":
                        Add(bone, new Vector3(1.4f, .8f, .6f) * body, 1.15f, 1.4f);
                        break;
                    case "Head":
                        Add(bone, new Vector3(phone ? 2.2f : 1.4f, phone ? 1.2f : 2.8f, .8f) * body, .75f, 1.8f);
                        break;
                    case "LeftUpperArm":
                    case "RightUpperArm":
                        Add(bone, new Vector3(1.0f, .8f, 1.0f) * arm, .8f, 2.2f);
                        break;
                    case "LeftLowerArm":
                    case "RightLowerArm":
                        Add(bone, new Vector3(.7f, .5f, .6f) * arm, 1.05f, 2.2f);
                        break;
                }
            }
        }

        private void Add(Transform bone, Vector3 euler, float speed, float scale)
        {
            bones.Add(new Bone { transform = bone, rotation = bone.localRotation, euler = euler, speed = speed, scale = scale });
        }

        private void Update()
        {
            float time = Time.time;
            for (int i = 0; i < bones.Count; i++)
            {
                var bone = bones[i];
                if (bone.transform == null) continue;
                float a = Mathf.Sin(time * bone.speed + phase + i * 1.37f);
                float b = Mathf.Sin(time * bone.speed * .63f + phase * 1.9f + i);
                bone.transform.localRotation = bone.rotation * Quaternion.Euler(
                    bone.euler.x * a, bone.euler.y * b, bone.euler.z * a * .6f);
            }
        }
    }
}
