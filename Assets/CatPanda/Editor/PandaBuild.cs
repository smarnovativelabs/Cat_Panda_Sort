using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace CatPanda.Editor
{
    public static class PandaBuild
    {
        const string AssetsDir="Assets/CatPanda/Art/Opening";
        const string PrefabDir="Assets/CatPanda/Resources/CatPanda/Opening";

        [MenuItem("Cat Panda/Configure playable floor")]
        public static void Configure()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!AssetDatabase.LoadAssetAtPath<PandaArt>("Assets/CatPanda/Resources/CatPanda/Art.asset"))PandaArtBuilder.Build();
            Folder(AssetsDir);Folder(PrefabDir);Folder("Assets/CatPanda/Scenes");
            var last=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var boot=AssetDatabase.LoadAssetAtPath<SceneAsset>(PandaBoot.StartScene)?
                    EditorSceneManager.OpenScene(PandaBoot.StartScene,OpenSceneMode.Single):
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(!Object.FindFirstObjectByType<PandaBoot>())
                {
                    var go=new GameObject("Cat Panda bootstrap",typeof(PandaBoot));
                    var view=new GameObject("Intro Camera",typeof(Camera),typeof(AudioListener));view.tag="MainCamera";view.transform.SetParent(go.transform,false);
                    view.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor;view.GetComponent<Camera>().backgroundColor=Color.black;
                }
                BuildPreview();
                if(!EditorSceneManager.SaveScene(boot,PandaBoot.StartScene))throw new IOException("Could not save bootstrap.");
                var shop=EditorSceneManager.OpenScene(PandaBoot.ShopScene,OpenSceneMode.Single);
                PandaEnvironmentBuilder.Prepare(shop);
                if(!Object.FindFirstObjectByType<PandaFloorEntry>())new GameObject("Floor 1 gameplay",typeof(PandaFloorEntry));
                EditorSceneManager.MarkSceneDirty(shop);
                if(!EditorSceneManager.SaveScene(shop))throw new IOException("Could not save Floor 1.");
                // Preserve additional developer scenes while replacing the initial blockout entry.
                var scenes=new List<EditorBuildSettingsScene>{new EditorBuildSettingsScene(PandaBoot.StartScene,true),new EditorBuildSettingsScene(PandaBoot.ShopScene,true)};
                scenes.AddRange(EditorBuildSettings.scenes.Where(s=>s.path!=PandaBoot.StartScene && s.path!=PandaBoot.ShopScene && s.path!="Assets/_Project/Scenes/Environment.unity"));
                EditorBuildSettings.scenes=scenes.ToArray();
                AssetDatabase.SaveAssets();
                Debug.Log("Cat Panda playable scenes ready: "+PandaBoot.StartScene+" -> "+PandaBoot.ShopScene);
            }
            finally
            {
                if(!Application.isBatchMode && last.All(x=>!string.IsNullOrEmpty(x.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(last);
            }
        }
        static void Folder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            var parent=path.Substring(0,path.LastIndexOf('/'));Folder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
        [MenuItem("Tools/Cat Panda/Rebuild opening shelves")]
        public static void BuildPreview()
        {
            var art=AssetDatabase.LoadAssetAtPath<PandaArt>("Assets/CatPanda/Resources/CatPanda/Art.asset");
            if(!art||!art.paw)throw new InvalidDataException("Build the Cat Panda portrait and mesh catalogue first.");
            var stage=new GameObject("Toy shop opening");
            try
            {
                BakeShowroom(stage.transform);
                using(var floor=new PandaFloor(Resources.Load<TextAsset>("CatPanda/Floor1").bytes))
                {
                    // Eight wall bays and two island bays leave the camera a clear path down the aisle.
                    int[] assortment={10,0,16,15,16,10,0,15,0,10};
                    var displays=new Dictionary<int,Transform>();
                    for(int i=0;i<assortment.Length;i++)
                    {
                        float x=i<8?(i-3.5f)*1.85f:4.65f+(i-8)*1.85f;
                        float z=i<8?0:-4.10f;
                        int variant=assortment[i];
                        Transform bay;
                        if(displays.TryGetValue(variant,out var template))
                        {
                            bay=Object.Instantiate(template,stage.transform,false);bay.name=template.name;
                        }
                        else
                        {
                            bay=BuildFixture(stage.transform,art,floor,i,variant);displays.Add(variant,bay);
                        }
                        bay.localPosition=new Vector3(x,0,z);
                        bay.GetComponentInChildren<PandaOpeningStock>().waveDelay=Mathf.Abs(x+1)*.055f+Mathf.Abs(z)*.04f;
                    }
                }
                var prefab=PrefabUtility.SaveAsPrefabAsset(stage,PrefabDir+"/Showcase.prefab");
                if(!prefab)throw new IOException("Could not bake opening aisle.");
                AssetDatabase.SaveAssets();
            }
            finally{Object.DestroyImmediate(stage);}
        }
        static void BakeShowroom(Transform stage)
        {
            // Copy visible architecture from the playable shop, including its authored baked lighting.
            // The intro does not instantiate the gameplay scene, its controllers or its loose stock.
            var scene=SceneManager.GetSceneByPath(PandaBoot.ShopScene);
            bool opened=!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(PandaBoot.ShopScene,OpenSceneMode.Additive);
            try
            {
                var anchor=new Vector3(-3.72f,0,37.35f);
                var inShot=new Bounds(anchor+new Vector3(0,3,-5),new Vector3(38,11,23));
                var batches=new Dictionary<(Material,Texture2D),List<CombineInstance>>();
                foreach(var root in scene.GetRootGameObjects())
                foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    var filter=renderer.GetComponent<MeshFilter>();
                    if(!renderer.enabled || !filter || !filter.sharedMesh || !inShot.Intersects(renderer.bounds) ||
                        AssetDatabase.GetAssetPath(filter.sharedMesh)!="Assets/Art/FBX/Panda_Sort_Env.fbx")continue;
                    var maps=LightmapSettings.lightmaps;int index=renderer.lightmapIndex;
                    var light=index>=0 && index<maps.Length?maps[index].lightmapColor:null;
                    var materials=renderer.sharedMaterials;
                    for(int sub=0;sub<Mathf.Min(materials.Length,filter.sharedMesh.subMeshCount);sub++)
                    {
                        var material=materials[sub];
                        if(!material)continue;
                        var key=(material,light);
                        if(!batches.TryGetValue(key,out var parts))batches.Add(key,parts=new List<CombineInstance>());
                        parts.Add(new CombineInstance{mesh=filter.sharedMesh,subMeshIndex=sub,
                            transform=Matrix4x4.Translate(-anchor)*filter.transform.localToWorldMatrix,
                            lightmapScaleOffset=renderer.lightmapScaleOffset});
                    }
                }
                if(batches.Count==0)throw new InvalidDataException("Opening aisle has no showroom geometry.");
                var textures=new Dictionary<Texture,Texture2D>();
                foreach(var batch in batches)
                {
                    var original=batch.Key.Item1;var light=batch.Key.Item2;
                    string key="Room "+original.name+(light?" lit":"");
                    var texture=original.mainTexture;
                    Texture2D small=null;
                    if(texture && !textures.TryGetValue(texture,out small))
                    {
                        small=Sample("Room "+texture.name,texture,null,1024,1024,false);
                        textures.Add(texture,small);
                    }
                    var mat=Material(key,Color.white);
                    mat.shader=Shader.Find("CatPanda/Opening showroom");mat.mainTexture=small;
                    mat.SetTexture("_BakedLight",light);mat.SetFloat("_HasBake",light?1:0);
                    mat.SetColor("_Color",original.HasProperty("_Color")?original.color:Color.white);
                    EditorUtility.SetDirty(mat);
                    var path=AssetsDir+"/"+key+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
                    mesh.name=key;mesh.indexFormat=IndexFormat.UInt32;
                    mesh.CombineMeshes(batch.Value.ToArray(),true,true,light!=null);EditorUtility.SetDirty(mesh);
                    var part=new GameObject(key,typeof(MeshFilter),typeof(MeshRenderer));
                    part.transform.SetParent(stage,false);part.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var r=part.GetComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;
                    r.receiveShadows=false;
                    r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                }
            }
            finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
        }

        static Material Material(string key,Color color,Texture2D texture=null,bool cutout=false)
        {
            string path=AssetsDir+"/"+key+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m)
            {
                m=new Material(Shader.Find(cutout?"Unlit/Transparent Cutout":texture?"Unlit/Texture":"Unlit/Color"));
                AssetDatabase.CreateAsset(m,path);
            }
            if(m.HasProperty("_Color"))m.color=color;if(texture)m.mainTexture=texture;
            if(m.HasProperty("_Cutoff"))m.SetFloat("_Cutoff",.15f);
            EditorUtility.SetDirty(m);return m;
        }
        static void Solid(string name,Transform parent,Vector3 pos,Vector3 scale,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;go.transform.localScale=scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());var r=go.GetComponent<MeshRenderer>();
            r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        static Texture2D Sample(string name,Texture original,Rect? sourceRect,int width,int height,bool asSprite)
        {
            string path=AssetsDir+"/"+name+".png";
            var src=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var dest=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                if(!ImageConversion.LoadImage(src,File.ReadAllBytes(AssetDatabase.GetAssetPath(original))))throw new InvalidDataException("Cannot decode "+original.name);
                var rect=sourceRect??new Rect(0,0,src.width,src.height);
                var pixels=new Color32[width*height];
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                    pixels[x+y*width]=src.GetPixelBilinear((rect.x+(x+.5f)*rect.width/width)/src.width,(rect.y+(y+.5f)*rect.height/height)/src.height);
                dest.SetPixels32(pixels);dest.Apply();
                File.WriteAllBytes(path,dest.EncodeToPNG());
            }
            finally{Object.DestroyImmediate(src);Object.DestroyImmediate(dest);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=asSprite?TextureImporterType.Sprite:TextureImporterType.Default;
            if(asSprite)importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=asSprite;importer.mipmapEnabled=!asSprite;
            importer.wrapMode=TextureWrapMode.Clamp;importer.maxTextureSize=Mathf.Max(width,height);importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Transform BuildFixture(Transform stage,PandaArt art,PandaFloor floor,int rack,int index)
        {
            const string key="Shelf";var model=art.shelf;
            string name=floor.DisplayName(index);
            var baseFrame=new GameObject(name+" bay").transform;
            baseFrame.SetParent(stage,false);
            var fixture=new GameObject("Rocking rack").transform;
            fixture.SetParent(baseFrame,false);
            var form=model.InstantiateVisual(key,fixture,false);
            form.transform.localRotation=Quaternion.Euler(0,180,0);
            var filter=form.GetComponentInChildren<MeshFilter>();
            var meshPath=AssetsDir+"/"+key+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if(!mesh){mesh=Object.Instantiate(filter.sharedMesh);AssetDatabase.CreateAsset(mesh,meshPath);}
            filter.sharedMesh=mesh;
            var renderer=filter.GetComponent<MeshRenderer>();var materials=new Material[model.materials.Length];
            for(int n=0;n<materials.Length;n++)
            {
                var original=model.materials[n].mainTexture;string skey="Rack-"+original.name;
                var tex=Sample(skey,original,null,512,512,false);
                materials[n]=Material(skey,Color.white,tex);
                materials[n].shader=Shader.Find("CatPanda/Plush");materials[n].mainTexture=tex;
                materials[n].enableInstancing=true;
                EditorUtility.SetDirty(materials[n]);
            }
            renderer.sharedMaterials=materials;
            var portrait=art.portraits[index];
            var icon=Sample(name,portrait.texture,portrait.rect,128,128,true);
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(icon));
            var plush=Material(name,Color.white,icon,true);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            var centers=new List<Vector3>();
            var toy=art.toys[index];
            float w=toy.size.x,h=toy.size.y;
            for(int id=0;id<floor.ToyCount;id++)
            {
                if(floor.ToyType(id)!=index)continue;
                if(!floor.Pick(id)||!floor.Place(id,rack,out bool full))
                    throw new InvalidOperationException("Cannot fill opening shelf for "+name);
                var local=Quaternion.Inverse(floor.RackRotation(rack))*(floor.DisplayCenter(id)-floor.RackBase(rack));
                centers.Add(form.transform.localRotation*local);
                if(full)break;
            }
            int count=floor.RackSlots(rack);
            for(int i=0;i<centers.Count;i++)
            {
                var center=centers[i];
                int k=vertices.Count;
                vertices.Add(center+new Vector3(-w/2,-h/2,0));vertices.Add(center+new Vector3(-w/2,h/2,0));
                vertices.Add(center+new Vector3(w/2,h/2,0));vertices.Add(center+new Vector3(w/2,-h/2,0));
                uv.AddRange(new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});tri.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            var batchPath=AssetsDir+"/"+name+" stock.asset";var batch=AssetDatabase.LoadAssetAtPath<Mesh>(batchPath);
            if(!batch){batch=new Mesh();AssetDatabase.CreateAsset(batch,batchPath);}else batch.Clear();
            batch.name=name+" stock";
            batch.SetVertices(vertices);batch.SetUVs(0,uv);batch.SetTriangles(tri,0);batch.RecalculateBounds();EditorUtility.SetDirty(batch);
            var stock=new GameObject(name+" stocked",typeof(MeshFilter),typeof(MeshRenderer));stock.transform.SetParent(baseFrame,false);
            stock.GetComponent<MeshFilter>().sharedMesh=batch;var stockR=stock.GetComponent<MeshRenderer>();
            stockR.sharedMaterial=plush;stockR.shadowCastingMode=ShadowCastingMode.Off;stockR.receiveShadows=false;
            stockR.lightProbeUsage=LightProbeUsage.Off;stockR.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(centers.Count!=count)throw new InvalidOperationException("Preview slot count does not match "+name);
            var metal=Material("Sign rail",new Color32(111,83,66,255));
            metal.shader=Shader.Find("CatPanda/Instanced Color");
            metal.enableInstancing=true;
            const float signY=2.17f;
            Solid("Price rail",fixture,new Vector3(0,signY-.13f,.23f),new Vector3(.84f,.065f,.16f),metal);
            foreach(float offset in new[]{-.30f,.30f})
                Solid("Sign support",fixture,new Vector3(offset,signY-.30f,.24f),new Vector3(.04f,.52f,.05f),metal);
            var label=MakeSign(fixture,0,signY,name,count,sprite);
            var physical=stock.AddComponent<PandaOpeningStock>();
            var toyPath=AssetsDir+"/"+name+" model.asset";
            physical.toy=AssetDatabase.LoadAssetAtPath<Mesh>(toyPath);
            if(!physical.toy){physical.toy=Object.Instantiate(toy.mesh);AssetDatabase.CreateAsset(physical.toy,toyPath);}
            var atlas=Sample(name+" cloth",toy.materials[0].mainTexture,null,512,512,false);
            physical.surface=Material(name+" cloth",Color.white,atlas);
            physical.surface.shader=Shader.Find("CatPanda/Plush");physical.surface.mainTexture=atlas;physical.surface.enableInstancing=true;
            EditorUtility.SetDirty(physical.surface);
            physical.centers=centers.ToArray();physical.meshOffset=toy.meshOffset;physical.meshRotation=toy.meshRotation;
            physical.meshScale=toy.meshScale;physical.toySize=toy.size;physical.quantity=label;
            physical.fixture=fixture;
            physical.shadowMaterial=Material("Contact shadow",Color.white);
            physical.shadowMaterial.shader=Shader.Find("Sprites/Default");
            EditorUtility.SetDirty(physical.shadowMaterial);
            return baseFrame;
        }
        static Text MakeSign(Transform stage,float x,float y,string name,int count,Sprite sprite)
        {
            var sign=new GameObject(name+" sign",typeof(RectTransform),typeof(Canvas));var rect=(RectTransform)sign.transform;
            rect.SetParent(stage,false);rect.sizeDelta=new Vector2(316,72);rect.localPosition=new Vector3(x,y,.105f);
            rect.localScale=Vector3.one*.0049f;sign.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var back=sign.AddComponent<Image>();back.color=new Color32(25,67,63,255);back.raycastTarget=false;
            back.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");back.type=Image.Type.Sliced;
            var pic=Visual<Image>("Front portrait",rect,0,.04f,.24f,.96f);pic.sprite=sprite;pic.preserveAspect=true;
            var title=Visual<Text>("Toy name",rect,.24f,.39f,.99f,.97f);
            var qty=Visual<Text>("Stock count",rect,.24f,.02f,.99f,.42f);
            foreach(var t in new[]{title,qty})
            {
                t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontStyle=FontStyle.Bold;t.color=new Color32(255,247,207,255);
                t.alignment=TextAnchor.MiddleLeft;t.resizeTextForBestFit=true;t.resizeTextMinSize=14;t.resizeTextMaxSize=32;t.fontSize=32;
            }
            qty.color=new Color32(255,216,139,255);title.text=name;qty.text=count+" / "+count;return qty;
        }
        static T Visual<T>(string name,RectTransform parent,float x0,float y0,float x1,float y1) where T:Graphic
        {
            var go=new GameObject(name,typeof(RectTransform));var rt=(RectTransform)go.transform;rt.SetParent(parent,false);
            rt.anchorMin=new Vector2(x0,y0);rt.anchorMax=new Vector2(x1,y1);rt.offsetMin=rt.offsetMax=Vector2.zero;
            var g=go.AddComponent<T>();g.raycastTarget=false;return g;
        }
    }
}
