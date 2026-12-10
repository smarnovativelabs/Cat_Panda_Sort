using UnityEditor;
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

        // Apply only to the author's imported showroom assets. Other scene props,
        // lights and existing baked-lighting configuration remain under artist control.
        public static void Prepare(Scene scene)
        {
            foreach(var root in scene.GetRootGameObjects())
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter=renderer.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh)continue;
                string source=AssetDatabase.GetAssetPath(filter.sharedMesh);
                if(source==SampleToys||source==SampleRacks)
                {
                    if(renderer.enabled)renderer.enabled=false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                    continue;
                }
                if(source!=Room)continue;
                GameObject obj=renderer.gameObject;
                var flags=GameObjectUtility.GetStaticEditorFlags(obj);
                GameObjectUtility.SetStaticEditorFlags(obj,flags|StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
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

