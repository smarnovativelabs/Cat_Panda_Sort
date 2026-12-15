using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CatPanda.Editor
{
    [InitializeOnLoad]
    public static class PandaFloorScenePreview
    {
        const string ToggleMenu="Tools/Cat Panda/Show floor preview";
        const string FrameMenu="Tools/Cat Panda/Frame first pile";
        const CameraEvent PreviewPass=CameraEvent.BeforeForwardAlpha;
        const int BatchSize=1023;
        const float CellSize=4f;
        static readonly Dictionary<Camera,CommandBuffer> commands=new Dictionary<Camera,CommandBuffer>();
        static readonly Plane[] planes=new Plane[6];
        static readonly List<Cell> visible=new List<Cell>(96);
        static readonly List<Vector3> vertices=new List<Vector3>(1024);
        static readonly List<Vector2> uvs=new List<Vector2>(1024),corners=new List<Vector2>(1024);
        static readonly List<Vector3> upAxes=new List<Vector3>();
        static readonly List<int> indices=new List<int>(1536);
        static readonly Comparison<Cell> byDistance=(a,b)=>a.distance.CompareTo(b.distance);
        static PandaFloor floor;
        static PandaWorld world;
        static PandaFloorEntry entry;
        static PandaArt art;
        static Item[] items;
        static readonly Dictionary<Vector2Int,Cell> cells=new Dictionary<Vector2Int,Cell>();
        static Matrix4x4[][] batches;
        static int[] counts;
        static bool ownsFloor;
        public static int LastToyCopies {get;private set;}
        public static int LastRackCopies {get;private set;}
        public static int LastMeshCopies {get;private set;}

        sealed class Cell
        {
            public readonly List<int> ids=new List<int>();
            public Bounds bounds;
            public float distance;
            public Mesh far;
            public bool dirty=true;
        }
        struct Item
        {
            public Cell cell;
            public int index,type;
            public Vector3 center,drawCenter;
            public Matrix4x4 matrix,drawMatrix;
            public float scale;
            public bool shown,realAtDistance;
            public Vector3 up;
        }
        public static bool Enabled
        {
            get=>SessionState.GetBool("CatPanda.FloorPreview",true);
            set
            {
                SessionState.SetBool("CatPanda.FloorPreview",value);
                if(!value)Reset();
                SceneView.RepaintAll();EditorApplication.QueuePlayerLoopUpdate();
            }
        }
        static PandaFloorScenePreview()
        {
            Camera.onPreCull+=BeforeCull;
            EditorApplication.projectChanged+=Reset;
            EditorApplication.playModeStateChanged+=_=>Reset();
            EditorSceneManager.sceneClosed+=_=>Reset();
            AssemblyReloadEvents.beforeAssemblyReload+=Reset;
            EditorApplication.quitting+=Reset;
        }
        [MenuItem(ToggleMenu)] static void Toggle(){Enabled=!Enabled;}
        [MenuItem(ToggleMenu,true)] static bool CheckToggle(){Menu.SetChecked(ToggleMenu,Enabled);return true;}
        [MenuItem(FrameMenu,true)] static bool CanFrame()=>SceneManager.GetSceneByPath(PandaBoot.ShopScene).isLoaded;
        [MenuItem(FrameMenu)]
        public static void FrameFirstPile()
        {
            if(!CanFrame())return;
            Enabled=true;
            if(!EnsureFloor())return;
            var sceneView=SceneView.lastActiveSceneView;
            if(!sceneView)sceneView=EditorWindow.GetWindow<SceneView>();
            var pos=PandaFloor.Spawn+Vector3.up*PandaPlayer.EyeHeight;
            var target=floor.DisplayCenter(0);
            // Start in the aisle at player eye level, inside the roof and entrance walls.
            if(floor.ToyState(0)!=PandaDisplayState.Loose)target=pos+Quaternion.Euler(PandaFloor.SpawnLook.y,PandaFloor.SpawnLook.x,0)*Vector3.forward*3;
            var direction=target-pos;
            sceneView.in2DMode=false;
            sceneView.LookAt(target,Quaternion.LookRotation(direction),direction.magnitude*
                Mathf.Sin(sceneView.cameraSettings.fieldOfView*Mathf.Deg2Rad*.5f),false,true);
            sceneView.Repaint();
        }
        static void BeforeCull(Camera camera)
        {
            if(!camera)return;
            var shop=SceneManager.GetSceneByPath(PandaBoot.ShopScene);
            bool sceneCamera=camera.cameraType==CameraType.SceneView && PrefabStageUtility.GetCurrentPrefabStage()==null;
            bool editGameCamera=!Application.isPlaying && camera.cameraType==CameraType.Game &&
                camera.gameObject.scene==shop && camera.CompareTag("MainCamera");
            if(shop.isLoaded && (sceneCamera||editGameCamera))Submit(camera);
            else if((camera.cameraType==CameraType.SceneView||camera.CompareTag("MainCamera"))&&
                commands.TryGetValue(camera,out var buffer))buffer.Clear();
        }
        static bool EnsureFloor()
        {
            if(Application.isPlaying)
            {
                if(!entry)entry=UnityEngine.Object.FindFirstObjectByType<PandaFloorEntry>();
                if(!entry || !entry.Playable || !entry.World || !entry.World.isActiveAndEnabled)return false;
                if(floor!=null && ReferenceEquals(floor,entry.Floor))return true;
            }
            else if(floor!=null && ownsFloor)return true;
            ReleaseData();
            art=PandaArt.Load();
            if(!art || art.toys==null || art.toys.Length==0)return false;
            if(Application.isPlaying){floor=entry.Floor;world=entry.World;}
            else
            {
                var layout=Resources.Load<TextAsset>("CatPanda/Floor1");
                if(!layout)return false;
                floor=new PandaFloor(layout.bytes);ownsFloor=true;
            }
            items=new Item[floor.ToyCount];batches=new Matrix4x4[art.toys.Length+2][];counts=new int[batches.Length];
            for(int i=0;i<batches.Length;i++)batches[i]=new Matrix4x4[BatchSize];
            for(int i=0;i<items.Length;i++)RefreshItem(i);
            floor.ToyChanged+=RefreshItem;
            return true;
        }
        static void RefreshItem(int id)
        {
            ref var item=ref items[id];
            if(item.cell!=null)
            {
                var old=item.cell;int last=old.ids[old.ids.Count-1];old.ids[item.index]=last;
                items[last].index=item.index;old.ids.RemoveAt(old.ids.Count-1);old.dirty=true;item.cell=null;
            }
            var state=floor.ToyState(id);if(state==PandaDisplayState.Carried)return;
            item.type=floor.ToyType(id);item.center=floor.DisplayCenter(id);
            item.scale=state==PandaDisplayState.Loose?1.5f:floor.RackScale(id,floor.ItemRack(id));
            var rotation=floor.DisplayRotation(id);
            item.up=state==PandaDisplayState.Loose && (rotation*Vector3.up).y<.995f?rotation*Vector3.up:Vector3.zero;
            item.realAtDistance=state==PandaDisplayState.Loose && (floor.PileSupport(id)>=0||floor.SupportsPileToy(id));
            item.matrix=Matrix4x4.TRS(item.center,rotation,Vector3.one*item.scale)*art.toys[item.type].MeshMatrix;
            item.drawCenter=item.center;item.drawMatrix=item.matrix;item.shown=true;
            var key=new Vector2Int(Mathf.FloorToInt(item.center.x/CellSize),Mathf.FloorToInt(item.center.z/CellSize));
            if(!cells.TryGetValue(key,out var cell))
            {
                cell=new Cell{bounds=new Bounds(new Vector3((key.x+.5f)*CellSize,2.5f,(key.y+.5f)*CellSize),
                    new Vector3(CellSize+2,8,CellSize+2))};cells.Add(key,cell);
            }
            item.cell=cell;item.index=cell.ids.Count;cell.ids.Add(id);cell.dirty=true;
        }
        // A batch render test can submit to a temporary camera. Its command buffer never renders into another camera.
        public static void Submit(Camera camera)
        {
            LastToyCopies=LastRackCopies=LastMeshCopies=0;
            commands.TryGetValue(camera,out var cmd);
            if(cmd!=null)cmd.Clear();
            if(!Enabled || !SceneManager.GetSceneByPath(PandaBoot.ShopScene).isLoaded || !EnsureFloor())return;
            if(cmd==null)
            {
                cmd=new CommandBuffer{name="Cat Panda floor preview"};
                commands.Add(camera,cmd);camera.AddCommandBuffer(PreviewPass,cmd);
            }
            var eye=camera.transform.position;
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            visible.Clear();Array.Clear(counts,0,counts.Length);
            foreach(var cell in cells.Values)
            {
                if(cell.ids.Count==0 || !GeometryUtility.TestPlanesAABB(planes,cell.bounds))continue;
                cell.distance=cell.bounds.SqrDistance(eye);visible.Add(cell);
            }
            visible.Sort(byDistance);
            foreach(var cell in visible)
            {
                // Use real lit meshes near the editor camera and cached textured quads for distant piles.
                bool close=cell.distance<14*14 && (LastMeshCopies==0 || LastMeshCopies+cell.ids.Count<=1250);
                foreach(int id in cell.ids)
                {
                    ref var item=ref items[id];
                    if(world)
                    {
                        bool shown=world.TryEditorDisplayMatrix(id,out var pose);
                        var center=item.center+(Vector3)(pose.GetColumn(3)-item.matrix.GetColumn(3));
                        if(shown!=item.shown || (shown && (center-item.drawCenter).sqrMagnitude>.000001f))cell.dirty=true;
                        item.shown=shown;item.drawCenter=center;item.drawMatrix=pose;
                    }
                    if(!item.shown)continue;
                    LastToyCopies++;
                    if(close||item.realAtDistance){Add(cmd,item.type,item.drawMatrix);LastMeshCopies++;}
                }
                if(close)continue;
                if(cell.dirty)BuildFar(cell);
                if(cell.far && cell.far.vertexCount>0)cmd.DrawMesh(cell.far,Matrix4x4.identity,art.impostor,0,0);
            }
            if(ownsFloor)
            {
                for(int r=0;r<floor.RackCount;r++)
                {
                    bool tall=floor.IsTallShelf(r);
                    var model=tall?art.shelf:art.bin;
                    var origin=floor.RackBase(r)+Vector3.up*(model.size.y*.5f);
                    var rotation=floor.RackRotation(r);
                    var matrix=Matrix4x4.TRS(origin,rotation,Vector3.one)*model.MeshMatrix;
                    // The floor is orthogonal but the imported author mesh can use a different basis.
                    float span=Mathf.Max(model.size.x,model.size.z);
                    if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(origin,new Vector3(span,model.size.y,span))))continue;
                    Add(cmd,art.toys.Length+(tall?1:0),matrix);LastRackCopies++;
                }
            }
            for(int i=0;i<counts.Length;i++)Flush(cmd,i);
        }
        static void Add(CommandBuffer cmd,int group,Matrix4x4 matrix)
        {
            batches[group][counts[group]++]=matrix;
            if(counts[group]==BatchSize)Flush(cmd,group);
        }
        static void Flush(CommandBuffer cmd,int group)
        {
            int count=counts[group];if(count==0)return;
            var model=group<art.toys.Length?art.toys[group]:group==art.toys.Length?art.bin:art.shelf;
            for(int sub=0;sub<model.mesh.subMeshCount;sub++)
            {
                var material=model.materials[Mathf.Min(sub,model.materials.Length-1)];
                if(SystemInfo.supportsInstancing&&material.enableInstancing)
                    cmd.DrawMeshInstanced(model.mesh,sub,material,0,batches[group],count);
                else for(int i=0;i<count;i++)cmd.DrawMesh(model.mesh,batches[group][i],material,sub,0);
            }
            counts[group]=0;
        }
        static void BuildFar(Cell cell)
        {
            vertices.Clear();uvs.Clear();corners.Clear();indices.Clear();upAxes.Clear();
            foreach(int id in cell.ids)
            {
                ref var item=ref items[id];if(!item.shown||item.realAtDistance)continue;
                var sprite=art.portraits[item.type];var rect=sprite.rect;var texture=sprite.texture;
                var size=art.toys[item.type].size;
                float extent=Mathf.Max(size.x,size.y)*item.scale*.56f;
                int start=vertices.Count;
                for(int k=0;k<4;k++)
                {
                    bool right=(k&1)!=0,top=(k&2)!=0;
                    vertices.Add(item.drawCenter);upAxes.Add(item.up);corners.Add(new Vector2(right?extent:-extent,top?extent:-extent));
                    uvs.Add(new Vector2((right?rect.xMax:rect.xMin)/texture.width,(top?rect.yMax:rect.yMin)/texture.height));
                }
                indices.Add(start);indices.Add(start+2);indices.Add(start+1);
                indices.Add(start+1);indices.Add(start+2);indices.Add(start+3);
            }
            if(!cell.far)cell.far=new Mesh{name="Floor preview billboards",hideFlags=HideFlags.HideAndDontSave};
            var mesh=cell.far;mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uvs);mesh.SetUVs(1,corners);mesh.SetUVs(3,upAxes);
            mesh.SetTriangles(indices,0,false);mesh.bounds=cell.bounds;cell.dirty=false;
        }
        static void ReleaseData()
        {
            if(floor!=null)floor.ToyChanged-=RefreshItem;
            if(ownsFloor)floor?.Dispose();
            foreach(var cell in cells.Values)if(cell.far)UnityEngine.Object.DestroyImmediate(cell.far);
            floor=null;world=null;ownsFloor=false;items=null;cells.Clear();visible.Clear();
        }
        static void Reset()
        {
            foreach(var pair in commands)
            {
                if(pair.Key)pair.Key.RemoveCommandBuffer(PreviewPass,pair.Value);
                pair.Value.Release();
            }
            commands.Clear();ReleaseData();entry=null;art=null;
        }
    }
}
