using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CatPanda.Editor
{
    public static class PandaEnvironmentBuilder
    {
        const string Room="Assets/Art/FBX/Panda_Sort_Env.fbx";
        const string SampleToys="Assets/Art/FBX/toys/Panda_Toys.fbx";
        const string SampleRacks="Assets/Art/FBX/Panda_Racks.fbx";

        [MenuItem("Tools/Cat Panda/Bake shop occlusion")]
        public static void BakeShopOcclusion()
        {
            if(!CanBakeShop())throw new System.InvalidOperationException("Open the shop scene by itself in Edit Mode before baking.");
            var shop=SceneManager.GetActiveScene();
            Prepare(shop);
            EditorSceneManager.MarkSceneDirty(shop);
            if(!EditorSceneManager.SaveScene(shop))throw new System.IO.IOException("Could not save shop before baking.");
            if(!StaticOcclusionCulling.Compute())
                throw new System.InvalidOperationException("Unity could not bake shop occlusion.");
            EditorSceneManager.MarkSceneDirty(shop);
            if(!EditorSceneManager.SaveScene(shop))throw new System.IO.IOException("Could not save shop occlusion data.");
            AssetDatabase.SaveAssets();
            Debug.Log("Shop occlusion bake saved.");
        }

        [MenuItem("Tools/Cat Panda/Bake shop occlusion",true)]
        static bool CanBakeShop()=>SceneManager.sceneCount==1 && SceneManager.GetActiveScene().path==PandaBoot.ShopScene &&
            !EditorApplication.isPlayingOrWillChangePlaymode && !StaticOcclusionCulling.isRunning;

        public static void Prepare(Scene scene)
        {
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))
                    if(camera.CompareTag("MainCamera"))
                    {
                        camera.farClipPlane=PandaFloorEntry.ShopFarClip;
                        camera.useOcclusionCulling=true;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                    }
                foreach(var box in root.GetComponentsInChildren<BoxCollider>(true))
                    if(box.transform.parent && box.transform.parent.name=="Colliders" && !box.attachedRigidbody)
                    {
                        var obj=box.gameObject;
                        // Fixed boundary cubes can be batched and occluded. Preserve lighting settings.
                        var flags=GameObjectUtility.GetStaticEditorFlags(obj);
                        GameObjectUtility.SetStaticEditorFlags(obj,flags|StaticEditorFlags.BatchingStatic|
                            StaticEditorFlags.OccludeeStatic|StaticEditorFlags.OccluderStatic);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(box.gameObject);
                    }
            }
            foreach(var root in scene.GetRootGameObjects())
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter=renderer.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh)continue;
                string source=AssetDatabase.GetAssetPath(filter.sharedMesh);
                if(source==SampleToys||source==SampleRacks)
                {
                    if(renderer.enabled)renderer.enabled=false;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    continue;
                }
                // Newly authored, immobile props can opt in by living under this scene root.
                bool showroom=source==Room;
                if(!showroom && root.name!="Fixed environment")continue;
                if(!showroom && (renderer.GetComponentInParent<Animator>(true) || renderer.GetComponentInParent<Animation>(true) ||
                    renderer.GetComponentInParent<Rigidbody>(true)))continue;
                GameObject obj=renderer.gameObject;
                var flags=GameObjectUtility.GetStaticEditorFlags(obj);
                flags|=StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic;
                // The cutouts between hanging signs and pipes must stay visible through the bake.
                if(showroom)
                {
                    if(obj.name=="Walls" || obj.name.StartsWith("Pillar",System.StringComparison.Ordinal))
                        flags|=StaticEditorFlags.OccluderStatic;
                    else
                        flags &= ~StaticEditorFlags.OccluderStatic;
                }
                GameObjectUtility.SetStaticEditorFlags(obj,flags);
                if(obj.name.StartsWith("Hanging")||obj.name.StartsWith("Piping"))
                {
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }
    }
}

