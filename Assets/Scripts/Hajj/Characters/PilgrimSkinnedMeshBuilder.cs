using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hajj.Characters
{
    /// <summary>
    /// Adapte le maillage statique T-pose Pilgrim.obj (avec sa texture model.jpg)
    /// sur le squelette Humanoid de Walking.fbx afin d'abaisser naturellement les bras
    /// et d'obtenir une vraie animation de marche squelettique (jambes, hanches, bras).
    /// </summary>
    public static class PilgrimSkinnedMeshBuilder
    {
        public static Mesh BuildSkinnedPilgrimMesh(Mesh staticPilgrimMesh, SkinnedMeshRenderer templateRigRenderer)
        {
            if (staticPilgrimMesh == null || templateRigRenderer == null || templateRigRenderer.sharedMesh == null)
            {
                return null;
            }

            Transform[] bones = templateRigRenderer.bones;
            Matrix4x4[] bindPoses = templateRigRenderer.sharedMesh.bindposes;
            if (bones == null || bindPoses == null || bones.Length == 0 || bones.Length != bindPoses.Length)
            {
                return null;
            }

            Dictionary<string, int> boneMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Vector3[] bonePositions = new Vector3[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    boneMap[bones[i].name] = i;
                }

                bonePositions[i] = bindPoses[i].inverse.MultiplyPoint3x4(Vector3.zero);
            }

            int hips = FindBone(boneMap, "Hips");
            int spine = FindBone(boneMap, "Spine");
            int spine1 = FindBone(boneMap, "Spine1");
            int spine2 = FindBone(boneMap, "Spine2");
            int neck = FindBone(boneMap, "Neck");
            int head = FindBone(boneMap, "Head");

            int leftShoulder = FindBone(boneMap, "LeftShoulder");
            int leftArm = FindBone(boneMap, "LeftArm");
            int leftForeArm = FindBone(boneMap, "LeftForeArm");
            int leftHand = FindBone(boneMap, "LeftHand");

            int rightShoulder = FindBone(boneMap, "RightShoulder");
            int rightArm = FindBone(boneMap, "RightArm");
            int rightForeArm = FindBone(boneMap, "RightForeArm");
            int rightHand = FindBone(boneMap, "RightHand");

            int leftUpLeg = FindBone(boneMap, "LeftUpLeg");
            int leftLeg = FindBone(boneMap, "LeftLeg");
            int leftFoot = FindBone(boneMap, "LeftFoot");

            int rightUpLeg = FindBone(boneMap, "RightUpLeg");
            int rightLeg = FindBone(boneMap, "RightLeg");
            int rightFoot = FindBone(boneMap, "RightFoot");

            if (hips < 0 || leftArm < 0 || rightArm < 0 || leftUpLeg < 0 || rightUpLeg < 0)
            {
                return null;
            }

            Bounds srcBounds = staticPilgrimMesh.bounds;
            Bounds rigBounds = templateRigRenderer.sharedMesh.bounds;
            float scale = rigBounds.size.y / Mathf.Max(0.01f, srcBounds.size.y);

            Vector3[] srcVerts = staticPilgrimMesh.vertices;
            Vector3[] srcNormals = staticPilgrimMesh.normals;
            Vector2[] srcUvs = staticPilgrimMesh.uv;
            int[] srcTris = staticPilgrimMesh.triangles;

            Vector3[] dstVerts = new Vector3[srcVerts.Length];
            Vector3[] dstNormals = new Vector3[srcNormals != null && srcNormals.Length == srcVerts.Length ? srcNormals.Length : srcVerts.Length];
            BoneWeight[] weights = new BoneWeight[srcVerts.Length];

            // Coordonnees cles de l'ossature en T-pose (espace local du squelette Mixamo)
            float hipsY = bonePositions[hips].y;
            float spineY = spine >= 0 ? bonePositions[spine].y : hipsY + 0.1f;
            float spine2Y = spine2 >= 0 ? bonePositions[spine2].y : hipsY + 0.35f;
            float neckY = neck >= 0 ? bonePositions[neck].y : hipsY + 0.50f;
            float headY = head >= 0 ? bonePositions[head].y : hipsY + 0.60f;

            float leftArmX = bonePositions[leftArm].x;
            float leftElbowX = leftForeArm >= 0 ? bonePositions[leftForeArm].x : leftArmX - 0.27f;
            float leftHandX = leftHand >= 0 ? bonePositions[leftHand].x : leftElbowX - 0.26f;

            float rightArmX = bonePositions[rightArm].x;
            float rightElbowX = rightForeArm >= 0 ? bonePositions[rightForeArm].x : rightArmX + 0.27f;
            float rightHandX = rightHand >= 0 ? bonePositions[rightHand].x : rightElbowX + 0.26f;

            float kneeY = leftLeg >= 0 ? bonePositions[leftLeg].y : hipsY * 0.52f;
            float ankleY = leftFoot >= 0 ? bonePositions[leftFoot].y : 0.10f;

            for (int i = 0; i < srcVerts.Length; i++)
            {
                Vector3 v = srcVerts[i];
                Vector3 p = new Vector3(
                    (v.x - srcBounds.center.x) * scale,
                    (v.y - srcBounds.min.y) * scale + rigBounds.min.y,
                    (v.z - srcBounds.center.z) * scale);

                dstVerts[i] = p;
                if (srcNormals != null && i < srcNormals.Length)
                {
                    dstNormals[i] = srcNormals[i];
                }
                else
                {
                    dstNormals[i] = Vector3.up;
                }

                weights[i] = ComputeVertexWeight(
                    p,
                    hips, spine, spine1, spine2, neck, head,
                    leftShoulder, leftArm, leftForeArm, leftHand,
                    rightShoulder, rightArm, rightForeArm, rightHand,
                    leftUpLeg, leftLeg, leftFoot,
                    rightUpLeg, rightLeg, rightFoot,
                    hipsY, spineY, spine2Y, neckY, headY,
                    leftArmX, leftElbowX, leftHandX,
                    rightArmX, rightElbowX, rightHandX,
                    kneeY, ankleY);
            }

            Mesh skinned = new Mesh
            {
                name = "Pilgrim_Skinned_Mesh",
                indexFormat = srcVerts.Length > 65535
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };

            skinned.vertices = dstVerts;
            skinned.normals = dstNormals;
            if (srcUvs != null && srcUvs.Length == srcVerts.Length)
            {
                skinned.uv = srcUvs;
            }

            skinned.triangles = srcTris;
            skinned.boneWeights = weights;
            skinned.bindposes = bindPoses;
            skinned.RecalculateBounds();
            return skinned;
        }

        private static BoneWeight ComputeVertexWeight(
            Vector3 p,
            int hips, int spine, int spine1, int spine2, int neck, int head,
            int leftShoulder, int leftArm, int leftForeArm, int leftHand,
            int rightShoulder, int rightArm, int rightForeArm, int rightHand,
            int leftUpLeg, int leftLeg, int leftFoot,
            int rightUpLeg, int rightLeg, int rightFoot,
            float hipsY, float spineY, float spine2Y, float neckY, float headY,
            float leftArmX, float leftElbowX, float leftHandX,
            float rightArmX, float rightElbowX, float rightHandX,
            float kneeY, float ankleY)
        {
            // 1. Tete et cou
            if (p.y >= neckY && Mathf.Abs(p.x) < 0.16f)
            {
                float t = Mathf.InverseLerp(neckY, headY, p.y);
                int b0 = head >= 0 ? head : (neck >= 0 ? neck : spine2);
                int b1 = neck >= 0 ? neck : (spine2 >= 0 ? spine2 : hips);
                return TwoWeights(b0, t, b1, 1f - t);
            }

            // Seuil vertical strict des bras (au niveau des aisselles/epaules)
            // pour ne JAMAIS accrocher ni dechirer la robe/torse (50%-70% de la hauteur).
            float armMinY = Mathf.Lerp(spineY, spine2Y, 0.72f);

            // 2. Bras gauche (X < leftArmX, Y au-dessus des aisselles)
            if (p.x < leftArmX + 0.02f && p.y > armMinY)
            {
                float shoulderBlend = Mathf.InverseLerp(leftArmX + 0.02f, leftArmX - 0.06f, p.x);
                if (p.x > leftArmX - 0.06f)
                {
                    int torsoBone = leftShoulder >= 0 ? leftShoulder : (spine2 >= 0 ? spine2 : hips);
                    return TwoWeights(leftArm, shoulderBlend, torsoBone, 1f - shoulderBlend);
                }

                if (p.x > leftElbowX)
                {
                    float t = Mathf.InverseLerp(leftArmX, leftElbowX, p.x);
                    int elbowBone = leftForeArm >= 0 ? leftForeArm : leftArm;
                    return TwoWeights(elbowBone, t * 0.5f, leftArm, 1f - t * 0.5f);
                }

                float handT = Mathf.InverseLerp(leftElbowX, leftHandX, p.x);
                int foreBone = leftForeArm >= 0 ? leftForeArm : leftArm;
                int handBone = leftHand >= 0 ? leftHand : foreBone;
                return TwoWeights(handBone, handT * 0.65f, foreBone, 1f - handT * 0.65f);
            }

            // 3. Bras droit (X > rightArmX, Y au-dessus des aisselles)
            if (p.x > rightArmX - 0.02f && p.y > armMinY)
            {
                float shoulderBlend = Mathf.InverseLerp(rightArmX - 0.02f, rightArmX + 0.06f, p.x);
                if (p.x < rightArmX + 0.06f)
                {
                    int torsoBone = rightShoulder >= 0 ? rightShoulder : (spine2 >= 0 ? spine2 : hips);
                    return TwoWeights(rightArm, shoulderBlend, torsoBone, 1f - shoulderBlend);
                }

                if (p.x < rightElbowX)
                {
                    float t = Mathf.InverseLerp(rightArmX, rightElbowX, p.x);
                    int elbowBone = rightForeArm >= 0 ? rightForeArm : rightArm;
                    return TwoWeights(elbowBone, t * 0.5f, rightArm, 1f - t * 0.5f);
                }

                float handT = Mathf.InverseLerp(rightElbowX, rightHandX, p.x);
                int foreBone = rightForeArm >= 0 ? rightForeArm : rightArm;
                int handBone = rightHand >= 0 ? rightHand : foreBone;
                return TwoWeights(handBone, handT * 0.65f, foreBone, 1f - handT * 0.65f);
            }

            // 4. Tronc (entre hanches et cou)
            if (p.y >= hipsY)
            {
                if (p.y < spineY)
                {
                    float t = Mathf.InverseLerp(hipsY, spineY, p.y);
                    return TwoWeights(spine >= 0 ? spine : hips, t, hips, 1f - t);
                }

                if (p.y < spine2Y)
                {
                    float t = Mathf.InverseLerp(spineY, spine2Y, p.y);
                    int mid = spine1 >= 0 ? spine1 : (spine >= 0 ? spine : hips);
                    return TwoWeights(spine2 >= 0 ? spine2 : mid, t, mid, 1f - t);
                }

                float topT = Mathf.InverseLerp(spine2Y, neckY, p.y);
                return TwoWeights(neck >= 0 ? neck : spine2, topT * 0.5f, spine2 >= 0 ? spine2 : hips, 1f - topT * 0.5f);
            }

            // 5. Jambes et pieds (lissage au centre pour la robe Ihram)
            float rightFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.06f, 0.06f, p.x));
            float hipAttach = Mathf.InverseLerp(hipsY - 0.16f, hipsY, p.y);

            int upLegL = leftUpLeg >= 0 ? leftUpLeg : hips;
            int lowLegL = leftLeg >= 0 ? leftLeg : upLegL;
            int footL = leftFoot >= 0 ? leftFoot : lowLegL;

            int upLegR = rightUpLeg >= 0 ? rightUpLeg : hips;
            int lowLegR = rightLeg >= 0 ? rightLeg : upLegR;
            int footR = rightFoot >= 0 ? rightFoot : lowLegR;

            if (p.y < ankleY + 0.04f)
            {
                return TwoWeights(footR, rightFactor, footL, 1f - rightFactor);
            }

            if (p.y < kneeY)
            {
                float ankleT = Mathf.InverseLerp(kneeY, ankleY, p.y);
                int lBone = ankleT > 0.7f ? footL : lowLegL;
                int rBone = ankleT > 0.7f ? footR : lowLegR;
                return TwoWeights(rBone, rightFactor, lBone, 1f - rightFactor);
            }

            // Haut de jambe : melange doux entre cuisse gauche, cuisse droite et hanches
            float legWeight = 1f - hipAttach * 0.65f;
            return new BoneWeight
            {
                boneIndex0 = hips,
                weight0 = 1f - legWeight,
                boneIndex1 = upLegR,
                weight1 = legWeight * rightFactor,
                boneIndex2 = upLegL,
                weight2 = legWeight * (1f - rightFactor)
            };
        }

        private static BoneWeight TwoWeights(int bone0, float w0, int bone1, float w1)
        {
            w0 = Mathf.Clamp01(w0);
            w1 = Mathf.Clamp01(w1);
            float sum = w0 + w1;
            if (sum <= 0.0001f)
            {
                return new BoneWeight { boneIndex0 = bone0 >= 0 ? bone0 : 0, weight0 = 1f };
            }

            if (bone0 == bone1 || w1 <= 0.001f)
            {
                return new BoneWeight { boneIndex0 = bone0 >= 0 ? bone0 : 0, weight0 = 1f };
            }

            if (w0 <= 0.001f)
            {
                return new BoneWeight { boneIndex0 = bone1 >= 0 ? bone1 : 0, weight0 = 1f };
            }

            return new BoneWeight
            {
                boneIndex0 = bone0,
                weight0 = w0 / sum,
                boneIndex1 = bone1,
                weight1 = w1 / sum
            };
        }

        private static int FindBone(Dictionary<string, int> map, string suffix)
        {
            foreach (KeyValuePair<string, int> kv in map)
            {
                if (kv.Key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value;
                }
            }

            return -1;
        }
    }
}
