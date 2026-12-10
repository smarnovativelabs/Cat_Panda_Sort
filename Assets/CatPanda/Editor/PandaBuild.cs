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
        static void BuildPreview()
        {
            var art=AssetDatabase.LoadAssetAtPath<PandaArt>("Assets/CatPanda/Resources/CatPanda/Art.asset");
            if(!art||!art.paw)throw new InvalidDataException("Build the Cat Panda portrait and mesh catalogue first.");
            var stage=new GameObject("Two rack preview");
            try
            {
                var moving=new GameObject("Falling toys").transform;moving.SetParent(stage.transform,false);
                var walls=Material("Wall",new Color32(250,222,171,255));
                var trim=Material("Trim",new Color32(169,109,81,255));
                var deck=Material("Floor",new Color32(232,200,158,255));
                Solid("Shop wall",stage.transform,new Vector3(0,1,1.2f),new Vector3(11,5,.15f),walls);
                Solid("Skirting",stage.transform,new Vector3(0,.075f,1.08f),new Vector3(11,.15f,.1f),trim);
                var lower=Material("Wall panelling",new Color32(229,184,137,255));
                Solid("Lower wall",stage.transform,new Vector3(0,.59f,1.11f),new Vector3(11,1.02f,.07f),lower);
                Solid("Chair rail",stage.transform,new Vector3(0,1.12f,1.06f),new Vector3(11,.052f,.075f),trim);
                Solid("Floor",stage.transform,new Vector3(0,-.10f,0),new Vector3(11,.2f,12),deck);
                BuildFixture(stage.transform,moving,art,false,7,"Mochi Panda",90,-1.05f);
                BuildFixture(stage.transform,moving,art,true,16,"Blue Starberry",40,1.36f);
                var prefab=PrefabUtility.SaveAsPrefabAsset(stage,PrefabDir+"/Showcase.prefab");
                if(!prefab)throw new IOException("Could not bake two-rack preview.");
            }
            finally{Object.DestroyImmediate(stage);}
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
        static void BuildFixture(Transform stage,Transform moving,PandaArt art,bool tall,int index,string name,int count,float x)
        {
            string key=tall?"Shelf":"Bin";var model=tall?art.shelf:art.bin;
            var form=model.InstantiateVisual(key,stage,false);
            form.transform.localPosition=new Vector3(x,0,0);form.transform.localRotation=Quaternion.Euler(0,180,0);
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
            }
            renderer.sharedMaterials=materials;
            var portrait=art.portraits[index];
            var icon=Sample(name,portrait.texture,portrait.rect,128,128,true);
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GetAssetPath(icon));
            var plush=Material(name,Color.white,icon,true);
            int nx=tall?5:10,nz=tall?2:5,ny=tall?4:2;
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            var centers=new List<Vector3>(count);
            var toy=art.toys[index];
            float w=toy.size.x,h=toy.size.y;
            var shelfHeight=new[]{.241f,.588f,.949f,1.291f};
            for(int layer=0;layer<ny;layer++)for(int depth=0;depth<nz;depth++)for(int col=0;col<nx;col++)
            {
                if(!tall && layer==1 && (col==0 || col==nx-1))continue;
                float y=tall?shelfHeight[layer]+h/2:.67f+h*(.5f+.82f*layer);
                float dx=(col-(nx-1)*.5f)*(tall?.267f:.246f);
                if(!tall && layer==1)dx+=.035f*(depth%2==0?1:-1);
                var center=new Vector3(x+dx,y,(depth-(nz-1)*.5f)*(tall?.22f:.192f));
                centers.Add(center);
                if(layer==ny-1&&depth==0&&(col==1||col==nx-2))
                {
                    var go=new GameObject("Falling "+name,typeof(SpriteRenderer));go.transform.SetParent(moving,false);
                    go.transform.localPosition=center;go.transform.localScale=new Vector3(w/sprite.bounds.size.x,h/sprite.bounds.size.y,1);
                    go.GetComponent<SpriteRenderer>().sprite=sprite;continue;
                }
                int k=vertices.Count;
                vertices.Add(center+new Vector3(-w/2,-h/2,0));vertices.Add(center+new Vector3(-w/2,h/2,0));
                vertices.Add(center+new Vector3(w/2,h/2,0));vertices.Add(center+new Vector3(w/2,-h/2,0));
                uv.AddRange(new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});tri.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }
            var batchPath=AssetsDir+"/"+key+" stock.asset";var batch=AssetDatabase.LoadAssetAtPath<Mesh>(batchPath);
            if(!batch){batch=new Mesh();AssetDatabase.CreateAsset(batch,batchPath);}else batch.Clear();
            batch.SetVertices(vertices);batch.SetUVs(0,uv);batch.SetTriangles(tri,0);batch.RecalculateBounds();EditorUtility.SetDirty(batch);
            var stock=new GameObject(name+" stocked",typeof(MeshFilter),typeof(MeshRenderer));stock.transform.SetParent(stage,false);
            stock.GetComponent<MeshFilter>().sharedMesh=batch;var stockR=stock.GetComponent<MeshRenderer>();
            stockR.sharedMaterial=plush;stockR.shadowCastingMode=ShadowCastingMode.Off;stockR.receiveShadows=false;
            if(centers.Count!=count)throw new InvalidOperationException("Preview slot count does not match "+name);
            var metal=Material("Sign rail",new Color32(111,83,66,255));
            float signY=tall?2.11f:1.48f;
            Solid("Price rail",stage,new Vector3(x,signY-.13f,.23f),new Vector3(.84f,.065f,.16f),metal);
            foreach(float offset in new[]{-.30f,.30f})
                Solid("Sign support",stage,new Vector3(x+offset,signY-.30f,.24f),new Vector3(.04f,.52f,.05f),metal);
            var label=MakeSign(stage,x,signY,name,count,sprite);
            var physical=stock.AddComponent<PandaOpeningStock>();
            var toyPath=AssetsDir+"/"+name+" model.asset";
            physical.toy=AssetDatabase.LoadAssetAtPath<Mesh>(toyPath);
            if(!physical.toy){physical.toy=Object.Instantiate(toy.mesh);AssetDatabase.CreateAsset(physical.toy,toyPath);}
            var atlas=Sample(name+" cloth",toy.materials[0].mainTexture,null,512,512,false);
            physical.surface=Material(name+" cloth",Color.white,atlas);
            physical.surface.shader=Shader.Find("CatPanda/Plush");physical.surface.mainTexture=atlas;physical.surface.enableInstancing=true;
            EditorUtility.SetDirty(physical.surface);
            physical.centers=centers.ToArray();physical.meshOffset=toy.meshOffset;physical.meshRotation=toy.meshRotation;
            physical.meshScale=toy.meshScale;physical.halfHeight=h*.5f;physical.quantity=label;
        }
        static Text MakeSign(Transform stage,float x,float y,string name,int count,Sprite sprite)
        {
            var sign=new GameObject(name+" sign",typeof(RectTransform),typeof(Canvas));var rect=(RectTransform)sign.transform;
            rect.SetParent(stage,false);rect.sizeDelta=new Vector2(316,72);rect.localPosition=new Vector3(x,y,.105f);
            rect.localScale=Vector3.one*.0049f;sign.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            var back=sign.AddComponent<Image>();back.color=new Color32(97,30,36,255);back.raycastTarget=false;
            var pic=Visual<Image>("Front portrait",rect,0,.04f,.24f,.96f);pic.sprite=sprite;pic.preserveAspect=true;
            var title=Visual<Text>("Toy name",rect,.24f,.39f,.99f,.97f);
            var qty=Visual<Text>("Stock count",rect,.24f,.02f,.99f,.42f);
            foreach(var t in new[]{title,qty})
            {
                t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontStyle=FontStyle.Bold;t.color=new Color32(255,247,207,255);
                t.alignment=TextAnchor.MiddleLeft;t.resizeTextForBestFit=true;t.resizeTextMinSize=14;t.resizeTextMaxSize=32;t.fontSize=32;
            }
            title.text=name;qty.text=count+" / "+count;return qty;
        }
        static T Visual<T>(string name,RectTransform parent,float x0,float y0,float x1,float y1) where T:Graphic
        {
            var go=new GameObject(name,typeof(RectTransform));var rt=(RectTransform)go.transform;rt.SetParent(parent,false);
            rt.anchorMin=new Vector2(x0,y0);rt.anchorMax=new Vector2(x1,y1);rt.offsetMin=rt.offsetMax=Vector2.zero;
            var g=go.AddComponent<T>();g.raycastTarget=false;return g;
        }
    }
}
