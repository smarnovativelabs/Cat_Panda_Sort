using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatPanda
{
    [Serializable]
    public sealed class PandaModel
    {
        public Mesh mesh;
        public Material[] materials;
        public Quaternion meshRotation = Quaternion.identity;
        public Vector3 meshScale = Vector3.one;
        public Vector3 meshOffset;
        public Vector3 size;
        public Matrix4x4 MeshMatrix => Matrix4x4.TRS(meshOffset, meshRotation, meshScale);

        public GameObject InstantiateVisual(string name, Transform parent, bool centrePivot)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            var part = new GameObject("Model", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(holder.transform, false);
            part.transform.localRotation = meshRotation;
            part.transform.localScale = meshScale;
            part.transform.localPosition = meshOffset + (centrePivot ? Vector3.zero : Vector3.up * (size.y * .5f));
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return holder;
        }
    }

    public sealed class PandaArt : ScriptableObject
    {
        public PandaModel[] toys;
        public PandaModel bin, shelf;
        public Sprite[] portraits;
        public Sprite paw;
        public Texture2D welcomeLogo;
        public Material silhouette, impostor;
        public static PandaArt Load() => Resources.Load<PandaArt>("CatPanda/Art");
        public GameObject MakeVisual(int type, Transform parent) => toys[type].InstantiateVisual(portraits[type].name, parent, true);
        public GameObject MakeRack(bool tall, Transform parent) => (tall ? shelf : bin).InstantiateVisual(tall ? "Shelf" : "Bin",parent,false);
    }
}

