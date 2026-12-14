using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CatPanda.Editor
{
    public static class PandaArtBuilder
    {
        const string ToyPath = "Assets/Art/FBX/toys/Panda_Toys.fbx";
        const string RackPath = "Assets/Art/FBX/Panda_Racks.fbx";
        const string AtlasPath = "Assets/CatPanda/Art/ToyPortraits.png";
        const string MaterialFolder = "Assets/CatPanda/Art/Materials";
        const string ArtPath = "Assets/CatPanda/Resources/CatPanda/Art.asset";
        static readonly string[] DisplayNames = {
            "Berry Bun","Blueberry Dino","Bubbles Fish","Cleo Kitten","Unicorn Kitten",
            "Maple Tabby","Miso Tabby","Mochi Panda","Peaches","Lime Pip","Pippin Penguin",
            "Rosie Bunny","Scarlet Ruby","Teal Ruby","Violet Ruby","Saffron Cub",
            "Blue Starberry","Green Starberry","Sunny Star","Sprinkle Taffy","Tom Cat",
            "Lilac Truffle","Caramel Truffle","Sky Truffle","Ube Octopus"
        };
        static readonly string[] ModelKeys = {
            "Berry","Blueberry_Dino","Bubbles","Cleo","Lumi","Maple","Miso","Mochi","Peaches","Pip",
            "Pippin","Rosie","Ruby","Ruby.001","Ruby.003","Saffron","Starberry","Starberry.001",
            "Sunny","Taffy","Tom","Truffle","Truffle.001","Truffle.002","Ube"
        };

        [MenuItem("Cat Panda/Build toy and rack artwork")]
        public static void Build()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder("Assets/CatPanda/Resources/CatPanda");
            var portraits = AssetDatabase.LoadAllAssetsAtPath(AtlasPath).OfType<Sprite>()
                .ToDictionary(sprite => sprite.name, StringComparer.Ordinal);
            var toyModel = RequireAsset<GameObject>(ToyPath);
            var rackModel = RequireAsset<GameObject>(RackPath);
            var filters = toyModel.GetComponentsInChildren<MeshFilter>(true)
                .ToDictionary(filter => ModelKey(filter.name), StringComparer.Ordinal);
            var racks = rackModel.GetComponentsInChildren<MeshFilter>(true)
                .ToDictionary(filter => filter.name, StringComparer.Ordinal);
            var models = new PandaModel[ModelKeys.Length];
            var icons = new Sprite[ModelKeys.Length];
            var materials = new Dictionary<Material,Material>();
            for (int i = 0; i < models.Length; i++)
            {
                models[i] = ReadModel(toyModel, filters[ModelKeys[i]], materials);
                icons[i] = portraits[DisplayNames[i]];
            }
            var bin = ReadModel(rackModel, racks["Panda_Rack_1"], materials);
            var shelf = ReadModel(rackModel, racks["Panda_Rack_2"], materials);
            var outline = GetOrCreateMaterial("ToyRim", "CatPanda/Outline");
            var far = GetOrCreateMaterial("DistantToys", "CatPanda/FarToys");
            far.mainTexture = RequireAsset<Texture2D>(AtlasPath);
            EditorUtility.SetDirty(far);
            var art = AssetDatabase.LoadAssetAtPath<PandaArt>(ArtPath);
            if (!art)
            {
                art = ScriptableObject.CreateInstance<PandaArt>();
                AssetDatabase.CreateAsset(art, ArtPath);
            }
            art.toys = models;
            art.portraits = icons;
            art.bin = bin;
            art.shelf = shelf;
            art.paw = portraits["Paw"];
            art.welcomeLogo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CatPanda/DesignSource/Main Menu/CatPanda Sort Logo.png");
            art.silhouette = outline;
            art.impostor = far;
            EditorUtility.SetDirty(art);
            PreserveInstanceVariants(models[0].materials[0].shader,outline.shader);
            AssetDatabase.SaveAssets();
            Debug.Log($"Panda art ready: {models.Length} meshes, {portraits.Count} atlas sprites, {materials.Count} shared art materials.");
        }

        static PandaModel ReadModel(GameObject root, MeshFilter child, Dictionary<Material, Material> materialCache)
        {
            var mesh = child.sharedMesh;
            if (!mesh) throw new InvalidDataException($"Missing mesh: {child.name}");
            Matrix4x4 relative = root.transform.worldToLocalMatrix * child.transform.localToWorldMatrix;
            var rotation = relative.rotation;
            var scale = relative.lossyScale;
            var matrix = Matrix4x4.TRS(Vector3.zero, rotation, scale);
            var local = mesh.bounds;
            var bounds = new Bounds(matrix.MultiplyPoint3x4(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var signs = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                bounds.Encapsulate(matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, signs)));
            }
            var originalMaterials = child.GetComponent<MeshRenderer>().sharedMaterials;
            if (originalMaterials.Length < mesh.subMeshCount) throw new InvalidDataException($"Material slots missing on {child.name}");
            var shared = new Material[mesh.subMeshCount];
            for (int i = 0; i < shared.Length; i++)
            {
                var original = originalMaterials[i];
                if (!original || !original.mainTexture) throw new InvalidDataException($"Texture missing from {child.name} slot {i}");
                if (!materialCache.TryGetValue(original, out var material))
                {
                    material = GetOrCreateMaterial(original.name, "CatPanda/Plush");
                    material.mainTexture = original.mainTexture;
                    material.mainTextureScale = original.mainTextureScale;
                    material.mainTextureOffset = original.mainTextureOffset;
                    material.color = original.HasProperty("_Color") ? original.GetColor("_Color") : Color.white;
                    EditorUtility.SetDirty(material);
                    materialCache.Add(original,material);
                }
                shared[i] = material;
            }
            return new PandaModel {mesh=mesh, materials=shared, meshRotation=rotation, meshScale=scale,
                meshOffset=-bounds.center, size=bounds.size};
        }

        static string ModelKey(string name)
        {
            int split = name.IndexOfAny(new[] {' ', '|', '•'});
            string key = split < 0 ? name : name.Substring(0, split);
            int suffix = name.LastIndexOf('.');
            if (suffix > split && suffix >= 0 && name.Length - suffix == 4 &&
                int.TryParse(name.Substring(suffix + 1), out _) && !key.EndsWith(name.Substring(suffix),StringComparison.Ordinal))
                key += name.Substring(suffix);
            return key;
        }

        static void PreserveInstanceVariants(Shader plush, Shader rim)
        {
            const string path = "Assets/CatPanda/Resources/CatPanda/ToyInstanceVariants.shadervariants";
            var variants = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(path);
            if (!variants)
            {
                variants = new ShaderVariantCollection();
                AssetDatabase.CreateAsset(variants,path);
            }
            var pass = UnityEngine.Rendering.PassType.Normal;
            variants.Add(new ShaderVariantCollection.ShaderVariant(rim,pass,"INSTANCING_ON"));
            variants.Add(new ShaderVariantCollection.ShaderVariant(plush,pass,"INSTANCING_ON"));
            foreach (string fog in new[] { "FOG_LINEAR", "FOG_EXP", "FOG_EXP2" })
                variants.Add(new ShaderVariantCollection.ShaderVariant(plush,pass,"INSTANCING_ON",fog));
            EditorUtility.SetDirty(variants);
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\','/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(folder));
        }
        static T RequireAsset<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new FileNotFoundException(typeof(T).Name,path);
            return asset;
        }
        static Material GetOrCreateMaterial(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (!shader) throw new InvalidDataException($"Missing shader {shaderName}");
            var path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader) {name=name};
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.shader = shader;
            // Distant toys are already combined into a single mesh per visible cell.
            mat.enableInstancing = shaderName != "CatPanda/FarToys";
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
