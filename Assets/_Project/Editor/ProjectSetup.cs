using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatPandaSort.Editor
{
    // Run once with -executeMethod CatPandaSort.Editor.ProjectSetup.Create.
    public static class ProjectSetup
    {
        public static void Create()
        {
            const string root = "Assets/_Project";
            const string scenePath = root + "/Scenes/Environment.unity";
            if (File.Exists(scenePath))
                throw new InvalidOperationException("Starter scene already exists; refusing to overwrite designer work.");

            foreach (var folder in new[] { "Art/Models", "Art/Textures", "Art/Materials",
                "Art/Animations", "Audio", "Prefabs/Environment", "Prefabs/Gameplay",
                "Scenes/Sandbox", "Scripts", "Settings" })
                Directory.CreateDirectory(root + "/" + folder);
            AssetDatabase.Refresh();

            EditorSettings.serializationMode = SerializationMode.ForceText;
            UnityEditor.VersionControlSettings.mode = "Visible Meta Files";
            PlayerSettings.companyName = "Cat Panda Sort";
            PlayerSettings.productName = "Cat Panda Sort";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var environment = new GameObject("Environment");
            new GameObject("Gameplay");
            var lighting = new GameObject("Lighting");

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground (Blockout)";
            ground.transform.SetParent(environment.transform);
            ground.transform.localScale = new Vector3(2, 1, 2);
            var material = new Material(Shader.Find("Standard"));
            material.color = new Color(0.48f, 0.65f, 0.52f);
            material.SetFloat("_Glossiness", 0.1f);
            AssetDatabase.CreateAsset(material, root + "/Art/Materials/BlockoutGround.mat");
            ground.GetComponent<Renderer>().sharedMaterial = material;

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = new Vector3(0, 12, -12);
            cameraObject.transform.LookAt(Vector3.zero);
            camera.orthographic = true;
            camera.orthographicSize = 8;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.74f, 0.84f, 0.91f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100;

            var sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(lighting.transform);
            sunObject.transform.rotation = Quaternion.Euler(50, -30, 0);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.68f, 0.72f);

            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Cat Panda Sort starter project created successfully.");
        }

        public static void Validate()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Environment.unity");
            if (!scene.IsValid() || Camera.main == null || RenderSettings.sun == null ||
                GameObject.Find("Environment/Ground (Blockout)") == null)
                throw new InvalidOperationException("Starter scene validation failed.");
            if (EditorSettings.serializationMode != SerializationMode.ForceText ||
                EditorBuildSettings.scenes.Length != 1 || !EditorBuildSettings.scenes[0].enabled)
                throw new InvalidOperationException("Project collaboration/build settings validation failed.");
            Debug.Log("Cat Panda Sort starter project validation passed.");
        }
    }
}
