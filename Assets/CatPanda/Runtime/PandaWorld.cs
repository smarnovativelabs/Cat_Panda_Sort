using System;
using System.Collections;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatPanda
{
    // Spatial rendering, hit testing and signs all read the same authoritative ID.
    // There is no MonoBehaviour, Collider or Rigidbody on an ordinary pile copy.
    public sealed partial class PandaWorld : MonoBehaviour
    {
        const float CellSize=4f;
        const int InstanceLimit=1023;
        static readonly long StartupSliceTicks=Math.Max(1L,Stopwatch.Frequency/500); // 2 ms
        static readonly Vector3 FirstView = PandaFloor.Spawn+Vector3.up*PandaPlayer.EyeHeight;
        sealed class Cell
        {
            public readonly List<int> ids = new List<int>();
            public readonly List<int> meshOnlyIds = new List<int>();
            public Bounds bounds;
            public Mesh far;
            public bool dirty=true;
        }
        struct Entry
        {
            public int type, index,rack;
            public PandaDisplayState state;
            public Vector3 center, size;
            public Quaternion rotation;
            public Matrix4x4 meshMatrix;
            public Cell cell;
            public bool hidden, tipped, realAtDistance;
            public Vector3 restCenter, waveCenter;
            public Quaternion restRotation;
        }
        struct Fixture
        {
            public Bounds bounds;
            public Vector3 signPosition;
            public float minimumSignY;
            public GameObject body;
            public PandaRackSign sign;
            public List<int> placed;
        }
        PandaArt art;
        IPandaWorldFloor floor;
        Entry[] entries;
        Fixture[] fixtures;
        PandaRackBoards boards;
        readonly Dictionary<Vector2Int,Cell> cells = new Dictionary<Vector2Int,Cell>();
        readonly List<Cell> orderedCells = new List<Cell>();
        readonly List<int> rackQueue = new List<int>();
        readonly Plane[] planes = new Plane[6];
        Matrix4x4[][] near;
        int[] counts;
        MaterialPropertyBlock farProps, focusProps, searchProps, ghostProps;
        Material hoverMaterial, ghostMaterial, rackGuideMaterial;
        CommandBuffer rackGuideDraw;
        Camera rackGuideCamera;
        int outlinedRack=-1;
        int fadingFocus=-1,ghostToy=-1,ghostRack=-1,ghostSlot=-1;
        float focusChanged,focusStart,fadingStart,ghostSince;
        Matrix4x4 ghostMatrix;

        static readonly int Opacity=Shader.PropertyToID("_Opacity"), Shine=Shader.PropertyToID("_Shine"),
            CenterWS=Shader.PropertyToID("_CenterWS");
        readonly Matrix4x4[] searchedMatrices=new Matrix4x4[InstanceLimit];
        Camera view;
        int nextRack, focus=-1, guided=-1, search=-1;
        Vector3 priorityOrigin;
        Vector4 step, previousStep;
        float stride;
        bool touchingLooseToys;
        bool prioritizeCells=true;
        Comparison<Cell> compareDistance;

        public bool FirstViewReady {get; private set;}
        public int NearInstances {get; private set;}
        public int VisibleCells {get; private set;}
        Font labelFont;
        public Font LabelFont
        {
            get=>labelFont;
            set
            {
                if(labelFont==value)return;
                labelFont=value;
                if(fixtures==null)return;
                if(boards)boards.SetFont(value);
                RefreshSigns();
            }
        }
        public void Begin(IPandaWorldFloor data)=>Begin(data,FirstView);
        public void Begin(IPandaWorldFloor data,Vector3 firstView)
        {
            // Direct Play and editor previews can request the complete first view synchronously.
            var setup=PrepareFirstView(data,firstView);
            while(setup.MoveNext()){}
        }
        internal IEnumerator PrepareFirstView(IPandaWorldFloor data,Vector3 firstView)
        {
            if(floor!=null)throw new InvalidOperationException("PandaWorld already has a floor.");
            var slice=Stopwatch.StartNew();
            art=PandaArt.Load();
            if(!art)throw new InvalidOperationException("Missing baked CatPanda/Art. Run Build Floor Art.");
            floor=data; view=Camera.main;compareDistance=CompareDistance;
            near=new Matrix4x4[art.toys.Length][];
            counts=new int[near.Length];
            for(int i=0;i<near.Length;i++) near[i]=new Matrix4x4[InstanceLimit];
            farProps=new MaterialPropertyBlock();farProps.SetFloat("_SearchType",-1);
            focusProps=new MaterialPropertyBlock();ghostProps=new MaterialPropertyBlock();
            hoverMaterial=new Material(Resources.Load<Shader>("CatPanda/HoverOutline"));
            ghostMaterial=new Material(Resources.Load<Shader>("CatPanda/SlotGhost"));
            rackGuideMaterial=new Material(Resources.Load<Shader>("CatPanda/RackGuide"));
            PrepareToyEffects();
            searchProps=new MaterialPropertyBlock();searchProps.SetColor("_Color",new Color(1f,.79f,.085f));
            fixtures=new Fixture[floor.RackCount];
            entries=new Entry[floor.ToyCount];
            for(int start=0;start<entries.Length;start+=32)
            {
                int end=Math.Min(start+32,entries.Length);
                for(int id=start;id<end;id++)Refresh(id);
                if(slice.ElapsedTicks>=StartupSliceTicks)
                {
                    yield return null;
                    slice.Restart();
                }
            }
            boards=PandaRackBoards.Create(transform,art.paw.texture);
            if(labelFont)boards.SetFont(labelFont);
            for(int i=0;i<fixtures.Length;i++)
            {
                var model=floor.IsTallShelf(i)?art.shelf:art.bin;
                var q=floor.RackRotation(i);var b=floor.RackBase(i);
                var center=b+Vector3.up*(model.size.y*.5f);
                fixtures[i].bounds=RotatedBounds(center,q,model.size);
                bool tall=floor.IsTallShelf(i);
                float mountDepth=tall?model.size.z*.5f-.08f:floor.IsIslandBin(i)?0f:-model.size.z*.5f+.075f;
                fixtures[i].signPosition=b+Vector3.up*(model.size.y+(tall?.39f:.51f))+q*Vector3.forward*mountDepth;
                fixtures[i].minimumSignY=fixtures[i].signPosition.y;
                rackQueue.Add(i);
            }
            rackQueue.Sort((a,b)=>(fixtures[a].bounds.center-firstView).sqrMagnitude.CompareTo((fixtures[b].bounds.center-firstView).sqrMagnitude));
            while(nextRack<rackQueue.Count&&(fixtures[rackQueue[nextRack]].bounds.center-firstView).sqrMagnitude<100f)
            {
                BuildRack(rackQueue[nextRack++]);
                if(slice.ElapsedTicks>=StartupSliceTicks)
                {
                    yield return null;
                    slice.Restart();
                }
            }
            if(!SystemInfo.supportsInstancing)
            {
                priorityOrigin=firstView;orderedCells.Sort(compareDistance);
                foreach(var cell in orderedCells)
                {
                    if(cell.bounds.SqrDistance(firstView)>16f)break;
                    RebuildImpostors(cell);
                    if(slice.ElapsedTicks>=StartupSliceTicks)
                    {
                        yield return null;
                        slice.Restart();
                    }
                }
            }
            step.w=previousStep.w=-100f;floor.ToyChanged+=Refresh;floor.RackChanged+=UpdateSign;
            FirstViewReady=true;
        }
        static Bounds RotatedBounds(Vector3 center,Quaternion rotation,Vector3 size)
        {
            var a=rotation*Vector3.right*size.x;var b=rotation*Vector3.up*size.y;var c=rotation*Vector3.forward*size.z;
            return new Bounds(center,new Vector3(Mathf.Abs(a.x)+Mathf.Abs(b.x)+Mathf.Abs(c.x),Mathf.Abs(a.y)+Mathf.Abs(b.y)+Mathf.Abs(c.y),Mathf.Abs(a.z)+Mathf.Abs(b.z)+Mathf.Abs(c.z)));
        }
        static Vector2Int Key(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x/CellSize),Mathf.FloorToInt(p.z/CellSize));
        Cell CellFor(Vector3 p)
        {
            var key=Key(p);
            if(cells.TryGetValue(key,out var cell))return cell;
            cell=new Cell{bounds=new Bounds(new Vector3((key.x+.5f)*CellSize,2.5f,(key.y+.5f)*CellSize),new Vector3(CellSize+1.6f,7f,CellSize+1.6f))};
            cells.Add(key,cell);orderedCells.Add(cell);prioritizeCells=true;return cell;
        }
        int CompareDistance(Cell a,Cell b)=>a.bounds.SqrDistance(priorityOrigin).CompareTo(b.bounds.SqrDistance(priorityOrigin));
        void Refresh(int id)
        {
            ref var e=ref entries[id];
            if(e.cell!=null)
            {
                if(e.rack>=0)fixtures[e.rack].placed.Remove(id);
                if(e.realAtDistance)e.cell.meshOnlyIds.Remove(id);
                var ids=e.cell.ids;var last=ids[ids.Count-1];
                ids[e.index]=last;entries[last].index=e.index;ids.RemoveAt(ids.Count-1);e.cell.dirty=true;e.cell=null;
            }
            e.type=floor.ToyType(id); e.state=floor.ToyState(id); e.center=floor.DisplayCenter(id); e.rotation=floor.DisplayRotation(id);
            e.rack=e.state==PandaDisplayState.Placed?floor.ItemRack(id):-1;
            if(e.rack>=0)(fixtures[e.rack].placed??=new List<int>()).Add(id);
            if(e.state==PandaDisplayState.Carried)return;
            float scale=e.state==PandaDisplayState.Loose?1.5f:floor.RackScale(id,e.rack);
            e.tipped=e.state==PandaDisplayState.Loose && Vector3.Dot(e.rotation*Vector3.up,Vector3.up)<.995f;
            e.realAtDistance=e.state==PandaDisplayState.Loose && floor is PandaFloor f && (f.PileSupport(id)>=0||f.SupportsPileToy(id));
            e.restCenter=e.waveCenter=e.center;e.restRotation=e.rotation;
            if(e.tipped && floor is PandaFloor layout)
            {
                e.restCenter=layout.RestCenter(id);e.restRotation=layout.RestRotation(id);
                int support=layout.PileSupport(id);
                if(support>=0)e.waveCenter=layout.DisplayCenter(support);
            }
            var model=art.toys[e.type];e.size=model.size*scale;
            e.meshMatrix=Matrix4x4.TRS(e.center,e.rotation,Vector3.one*scale)*model.MeshMatrix;
            e.cell=CellFor(e.center);e.index=e.cell.ids.Count;e.cell.ids.Add(id);e.cell.dirty=true;
            if(e.realAtDistance)e.cell.meshOnlyIds.Add(id);
        }
        void BuildRack(int id)
        {
            ref var f=ref fixtures[id]; f.body=art.MakeRack(floor.IsTallShelf(id),transform);
            f.body.name="Rack "+(id+1);f.body.transform.SetPositionAndRotation(floor.RackBase(id),floor.RackRotation(id));
            var model=floor.IsTallShelf(id)?art.shelf:art.bin;
            var collider=f.body.AddComponent<BoxCollider>();collider.size=model.size;collider.center=Vector3.up*model.size.y*.5f;
            f.body.isStatic=true;f.body.transform.GetChild(0).gameObject.isStatic=true;
            f.sign=PandaRackSign.Create(f.signPosition,floor.RackRotation(id),floor.IsIslandBin(id),floor.IsTallShelf(id),boards);
            UpdateSign(id);
        }
        void UpdateSign(int id)
        {
            ref var fixture=ref fixtures[id];
            var sign=fixture.sign;if(!sign)return;
            int type=floor.RackType(id);
            fixture.signPosition.y=Mathf.Max(fixture.minimumSignY,floor.RackStockTop(id)+(floor.IsTallShelf(id)?.32f:.42f));
            sign.SetHeight(fixture.signPosition.y,fixture.bounds.max.y);
            sign.Set(type<0?art.paw:art.portraits[type],PandaServices.Translate(type<0?"Place a toy":floor.DisplayName(type)),type<0?"":floor.RackFilled(id)+"/"+floor.RackSlots(id));
        }
        public void RefreshSigns()
        {
            if(fixtures==null)return;
            for(int i=0;i<fixtures.Length;i++)UpdateSign(i);
        }
        public void Highlight(int toyId,int rackId,int searchVariant)
        {
            if(focus!=toyId)
            {
                float blend=FocusBlend;
                float returning=toyId==fadingFocus?fadingStart*(1f-blend):0f;
                fadingStart=Mathf.Lerp(focusStart,1f,blend);
                fadingFocus=focus;focus=toyId;focusStart=returning;focusChanged=Time.unscaledTime;
            }
            if(search!=searchVariant)
            {
                search=searchVariant;searchStarted=Time.unscaledTime;searchAmount=0;
                farProps.SetFloat("_SearchType",search);
                if(search>=0)
                {
                    var sprite=art.portraits[search];
                    searchProps.SetVector("_MeshCenter",art.toys[search].mesh.bounds.center);
                    farProps.SetVector("_SearchTile",new Vector4(sprite.rect.width/sprite.texture.width,
                        sprite.rect.height/sprite.texture.height,0,0));
                }
            }
            if(guided==rackId)return;
            guided=rackId;
            bool valid=fixtures!=null && guided>=0 && guided<fixtures.Length;
            if(boards)boards.Guide(valid?fixtures[guided].signPosition:Vector3.zero,valid);
            SetRackOutline(valid?guided:-1);
        }
        // The shelf renderer may be culled behind a wall. Submit only the selected
        // catalogue mesh after opaque depth is ready, independent of renderer visibility.
        void SetRackOutline(int rack)
        {
            if(rackGuideCamera)rackGuideCamera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha,rackGuideDraw);
            rackGuideCamera=null;
            outlinedRack=-1;
            rackGuideDraw?.Clear();
            if(rack<0 || !view || !isActiveAndEnabled)return;
            var model=floor.IsTallShelf(rack)?art.shelf:art.bin;
            var center=fixtures[rack].bounds.center;
            var matrix=Matrix4x4.TRS(center,floor.RackRotation(rack),Vector3.one)*model.MeshMatrix;
            rackGuideMaterial.SetVector(CenterWS,center);
            if(rackGuideDraw==null)rackGuideDraw=new CommandBuffer{name="Selected rack outline"};
            for(int i=0;i<model.mesh.subMeshCount;i++)
                rackGuideDraw.DrawMesh(model.mesh,matrix,rackGuideMaterial,i,-1);
            rackGuideCamera=view;
            outlinedRack=rack;
            rackGuideCamera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha,rackGuideDraw);
        }
        public void SetHidden(int id,bool hidden)
        {
            if(id<0||entries==null||id>=entries.Length)return;
            entries[id].hidden=hidden;
            if(entries[id].cell!=null)entries[id].cell.dirty=true;
        }
        public Sprite Portrait(int type)=>type<0?art.paw:art.portraits[type];
        public GameObject CreateToyVisual(int type,Transform parent)=>art.MakeVisual(type,parent);
        public Vector3 ToyCenter(int id)=>entries[id].center+Vector3.up*SearchLift(entries[id]);
        public Vector3 RackPosition(int rack)=>fixtures[rack].signPosition;
        public Vector3 RackPinTip(int rack,Vector3 viewer)
        {
            var sign=RackPosition(rack);
            var front=floor.RackRotation(rack)*Vector3.forward;
            if(floor.IsIslandBin(rack)&&Vector3.Dot(viewer-sign,front)<0f)front=-front;
            float halfHeight=(floor.RackType(rack)<0?.25625f:.35f)*(floor.IsTallShelf(rack)?.74f:1f);
            return sign+Vector3.up*(halfHeight+.06f)+front*.06f;
        }
        public void SetSlotPreview(int toy,int rack,Pose pose)
        {
            int slot=toy>=0?floor.RackFilled(rack):-1;
            if(toy==ghostToy&&rack==ghostRack&&slot==ghostSlot)return;
            ghostToy=toy;ghostRack=rack;ghostSlot=slot;
            if(toy<0)return;
            var model=art.toys[floor.ToyType(toy)];
            float scale=floor.RackScale(toy,rack);
            ghostMatrix=Matrix4x4.TRS(pose.position,pose.rotation,Vector3.one*scale)*model.MeshMatrix;
            ghostProps.SetVector(CenterWS,pose.position);
            var size=model.size*scale;
            ghostProps.SetVector("_SweepDir",floor.RackRotation(rack)*Vector3.right/Mathf.Max(.1f,size.x));
            ghostProps.SetFloat("_SweepH",1f/Mathf.Max(.1f,size.y));
            ghostSince=Time.unscaledTime;
        }
        float FocusBlend=>Mathf.SmoothStep(0,1,(Time.unscaledTime-focusChanged)/.12f);
        public void CelebrateRack(int rack)
        {
            if((uint)rack>=fixtures.Length || PandaSkin.ReducedMotion)return;
            if(fixtures[rack].sign)fixtures[rack].sign.Celebrate();
            if(!confetti)PrepareConfetti();
            EmitConfetti(rack);
        }
        public Bounds GetRackBounds(int rack)=>fixtures[rack].bounds;

#if UNITY_EDITOR
        public int EditorGhostRack=>ghostRack;
        public Matrix4x4 EditorGhostMatrix=>ghostMatrix;
        public bool TryEditorDisplayMatrix(int id,out Matrix4x4 matrix,bool animate=true)
        {
            matrix=Matrix4x4.identity;
            if(!FirstViewReady||(uint)id>=(uint)entries.Length)return false;
            ref var entry=ref entries[id];
            if(entry.hidden||entry.state==PandaDisplayState.Carried)return false;
            matrix=animate?ToyPose(id):entry.meshMatrix;
            if(entry.state==PandaDisplayState.Loose)ApplyWave(ref matrix,entry.waveCenter);
            return true;
        }
#endif

        void LateUpdate()
        {
            if(!FirstViewReady)return;
            if(!view||!view.isActiveAndEnabled)view=Camera.main;
            if(guided>=0 && (outlinedRack!=guided || rackGuideCamera!=view))SetRackOutline(guided);
            if(!view)return;
            UpdateToyRhythm();
            for(int i=0;i<2&&nextRack<rackQueue.Count;i++)BuildRack(rackQueue[nextRack++]);
            Vector3 eye=view.transform.position;
            farProps.SetVector("_PileStep",step);
            farProps.SetVector("_PilePrevStep",previousStep);
            farProps.SetFloat("_PileClock",Time.time);
            if(prioritizeCells||(priorityOrigin-eye).sqrMagnitude>1f)
            {
                prioritizeCells=false;priorityOrigin=eye;orderedCells.Sort(compareDistance);
            }
            GeometryUtility.CalculateFrustumPlanes(view,planes);
            Array.Clear(counts,0,counts.Length);
            NearInstances=VisibleCells=0;
            int searchedCount=0;
            int remainingBuilds=4;
            string quality=PandaServices.ActiveQuality;
            int closeBudget=quality=="Low"?450:quality=="High"?1250:800;
            float nearDistance=quality=="Low"?6.5f:9f;
            bool instanced=SystemInfo.supportsInstancing;
            foreach(var cell in orderedCells)
            {
                if(cell.ids.Count==0||!GeometryUtility.TestPlanesAABB(planes,cell.bounds))continue;
                float distance=cell.bounds.SqrDistance(eye);
                if(distance>52f*52f)continue;
                VisibleCells++;
                if(distance<=nearDistance*nearDistance&&instanced&&(NearInstances==0||NearInstances+cell.ids.Count<=closeBudget))
                {
                    foreach(int id in cell.ids)
                    {
                        ref var e=ref entries[id]; if(e.hidden)continue;
                        var m=ToyPose(id);
                        if(e.state==PandaDisplayState.Loose&&distance<6.25f)ApplyWave(ref m,e.waveCenter);
                        near[e.type][counts[e.type]++]=m;
                        if(counts[e.type]==InstanceLimit){DrawNear(e.type);counts[e.type]=0;}
                        if(e.type==search && e.state==PandaDisplayState.Loose)
                        {
                            searchedMatrices[searchedCount++]=m;
                            if(searchedCount==InstanceLimit){DrawSearch(searchedCount);searchedCount=0;}
                        }
                        NearInstances++;
                    }
                }
                else
                {
                    foreach(int id in cell.meshOnlyIds)
                    {
                        ref var e=ref entries[id];if(e.hidden)continue;
                        var m=ToyPose(id);if(e.state==PandaDisplayState.Loose)ApplyWave(ref m,e.waveCenter);
                        if(instanced)
                        {
                            near[e.type][counts[e.type]++]=m;
                            if(counts[e.type]==InstanceLimit){DrawNear(e.type);counts[e.type]=0;}
                            if(e.type==search && e.state==PandaDisplayState.Loose)
                            {
                                searchedMatrices[searchedCount++]=m;
                                if(searchedCount==InstanceLimit){DrawSearch(searchedCount);searchedCount=0;}
                            }
                        }
                        else
                        {
                            var model=art.toys[e.type];
                            for(int s=0;s<model.mesh.subMeshCount;s++)
                            {
                                Graphics.DrawMesh(model.mesh,m,model.materials[s],0,view,s,null,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
                                if(e.type==search && e.state==PandaDisplayState.Loose)
                                    Graphics.DrawMesh(model.mesh,m,art.silhouette,0,view,s,searchProps,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
                            }
                        }
                    }
                    if(cell.dirty&&(remainingBuilds>0||cell.far!=null))
                    {
                        RebuildImpostors(cell);remainingBuilds--;
                    }
                    if(cell.far&&cell.far.vertexCount>0)
                        Graphics.DrawMesh(cell.far,Matrix4x4.identity,art.impostor,0,view,0,farProps,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
                }
            }
            for(int i=0;i<counts.Length;i++) if(counts[i]>0)DrawNear(i);
            if(searchedCount>0)DrawSearch(searchedCount);
            float blend=FocusBlend;
            DrawFocus(fadingFocus,fadingStart*(1f-blend));
            DrawFocus(focus,Mathf.Lerp(focusStart,1f,blend));
            if(ghostToy>=0)
            {
                float t=Mathf.Repeat(Time.unscaledTime-ghostSince,2.2f)/.50f;
                ghostProps.SetFloat(Shine,motionEnabled?t:3f);
                DrawCue(floor.ToyType(ghostToy),ghostMatrix,ghostMaterial,ghostProps);
            }
        }
        void DrawFocus(int id,float opacity)
        {
            if(id<0||opacity<=.001f)return;
            ref var e=ref entries[id];
            if(e.state==PandaDisplayState.Carried||e.hidden)return;
            var matrix=ToyPose(id);if(e.state==PandaDisplayState.Loose)ApplyWave(ref matrix,e.waveCenter);
            focusProps.SetFloat(Opacity,opacity);
            focusProps.SetVector(CenterWS,matrix.MultiplyPoint3x4(art.toys[e.type].mesh.bounds.center));
            DrawCue(e.type,matrix,hoverMaterial,focusProps);
        }
        void DrawCue(int type,Matrix4x4 matrix,Material material,MaterialPropertyBlock props)
        {
            var mesh=art.toys[type].mesh;
            for(int s=0;s<mesh.subMeshCount;s++)
                Graphics.DrawMesh(mesh,matrix,material,0,view,s,props,ShadowCastingMode.Off,false,null,LightProbeUsage.Off);
        }
        void DrawNear(int type)
        {
            var model=art.toys[type];var matrices=near[type];int count=counts[type];
            for(int s=0;s<model.mesh.subMeshCount;s++)
                Graphics.DrawMeshInstanced(model.mesh,s,model.materials[Mathf.Min(s,model.materials.Length-1)],matrices,count,null,ShadowCastingMode.Off,false,0,view,LightProbeUsage.Off);
        }
        void DrawSearch(int count)
        {
            var mesh=art.toys[search].mesh;
            for(int s=0;s<mesh.subMeshCount;s++)
                Graphics.DrawMeshInstanced(mesh,s,art.silhouette,searchedMatrices,count,searchProps,ShadowCastingMode.Off,false,0,view,LightProbeUsage.Off);
        }
        // Contact follows the actual horizontal motion of the character controller.
        // Turning, the intro camera and pushing against a wall cannot start a pulse.
        public float WalkThrough(Vector3 from,Vector3 to,float dt)
        {
            var travel=to-from;travel.y=0;float distance=travel.magnitude;
            if(distance>1.2f){touchingLooseToys=false;return 0;}
            if(!FirstViewReady || distance<.0005f || dt<=0f)return 0;
            stride+=distance;
            if(stride<.45f || Time.time-step.w<.15f)return 0;
            stride=0;
            var low=Key(to-Vector3.one*.85f);var high=Key(to+Vector3.one*.85f);
            bool contact=false;
            for(int x=low.x;x<=high.x&&!contact;x++)
            for(int z=low.y;z<=high.y&&!contact;z++)
            {
                if(!cells.TryGetValue(new Vector2Int(x,z),out var cell))continue;
                foreach(int id in cell.ids)
                {
                    ref var e=ref entries[id];
                    if(e.state!=PandaDisplayState.Loose||e.hidden)continue;
                    float dx=e.center.x-to.x,dz=e.center.z-to.z;
                    float radius=.28f+.42f*Mathf.Max(e.size.x,e.size.z);
                    if(dx*dx+dz*dz<=radius*radius){contact=true;break;}
                }
            }
            bool entered=contact&&!touchingLooseToys;
            touchingLooseToys=contact;
            if(!contact || PandaSkin.ReducedMotion)return 0;
            previousStep=step;
            float strength=Mathf.InverseLerp(.08f,3f,distance/dt);
            step=new Vector4(to.x,to.z,Mathf.Lerp(.30f,1f,strength),Time.time);
            return entered?Mathf.Lerp(.13f,.25f,strength):0;
        }
        static Vector4 PulseAt(Vector3 pos,Vector4 impulse,float now)
        {
            const float duration=.46f;
            float age=now-impulse.w;
            if(age<0||age>=duration)return Vector4.zero;
            float dx=pos.x-impulse.x,dz=pos.z-impulse.y;
            float d=Mathf.Sqrt(dx*dx+dz*dz);
            if(d>=1.45f)return Vector4.zero;
            float front=Mathf.Clamp01(1f-Mathf.Abs(d-age*3.8f)/.52f);
            float strength=front*front*(3f-2f*front)*(1f-d/1.45f)*(1f-age/duration)*impulse.z;
            float push=.052f*strength/Mathf.Max(.08f,d);
            return new Vector4(dx*push,.011f*strength,dz*push,.075f*strength);
        }
        Vector4 WaveAt(Vector3 pos)
        {
            float now=Time.time;
            if(now-step.w>=.46f)return Vector4.zero;
            var a=PulseAt(pos,step,now);var b=PulseAt(pos,previousStep,now);
            return a.w>=b.w?a:b;
        }
        void ApplyWave(ref Matrix4x4 m,Vector3 origin)
        {
            var delta=WaveAt(origin);if(delta.w<=0f)return;
            float y=1f-delta.w;m.m10*=y;m.m11*=y;m.m12*=y;
            m.m03+=delta.x;m.m13=m.m13*y+delta.y;m.m23+=delta.z;
        }
        readonly List<Vector3> vertices=new List<Vector3>();
        readonly List<Vector2> uvs=new List<Vector2>(), corners=new List<Vector2>(),types=new List<Vector2>();
        readonly List<Vector3> upAxes=new List<Vector3>();
        readonly List<int> triangles=new List<int>();
        void RebuildImpostors(Cell cell)
        {
            vertices.Clear();uvs.Clear();corners.Clear();types.Clear();triangles.Clear();upAxes.Clear();
            foreach(int id in cell.ids)
            {
                ref var e=ref entries[id];if(e.hidden||e.realAtDistance)continue;
                var sprite=art.portraits[e.type];var rect=sprite.rect;var tex=sprite.texture;
                float x0=rect.xMin/tex.width,x1=rect.xMax/tex.width,y0=rect.yMin/tex.height,y1=rect.yMax/tex.height;
                int start=vertices.Count;
                float half=Mathf.Max(e.size.y,e.size.x)*.56f;
                for(int j=0;j<4;j++)
                {
                    vertices.Add(e.center);upAxes.Add(e.tipped?e.rotation*Vector3.up:Vector3.zero);
                    uvs.Add(new Vector2((j&1)==0?x0:x1,(j&2)==0?y0:y1));
                    corners.Add(new Vector2((j&1)==0?-half:half,(j&2)==0?-half:half));
                      types.Add(new Vector2(e.state==PandaDisplayState.Loose?e.type:-2,id));
                }
                triangles.Add(start);triangles.Add(start+2);triangles.Add(start+1);triangles.Add(start+1);triangles.Add(start+2);triangles.Add(start+3);
            }
            if(!cell.far){cell.far=new Mesh{name="Pile billboard cell"};cell.far.MarkDynamic();}
            var m=cell.far;m.Clear();m.SetVertices(vertices);m.SetUVs(0,uvs);m.SetUVs(1,corners);m.SetUVs(2,types);m.SetUVs(3,upAxes);m.SetTriangles(triangles,0,false);m.bounds=cell.bounds;
            cell.dirty=false;
        }

        internal void NearbyFloorToys(Vector3 center,float radius,List<int> result)
        {
            result.Clear();
            var min=Key(center-Vector3.one*radius);var max=Key(center+Vector3.one*radius);
            for(int x=min.x;x<=max.x;x++)
            for(int z=min.y;z<=max.y;z++)
            {
                if(!cells.TryGetValue(new Vector2Int(x,z),out var cell))continue;
                foreach(int id in cell.ids)
                {
                    ref var entry=ref entries[id];
                    if(entry.state==PandaDisplayState.Loose && !entry.hidden && (entry.center-center).sqrMagnitude<=radius*radius)result.Add(id);
                }
            }
        }
        public int AimToy(Ray ray,float reach)
        {
            if(!FirstViewReady)return -1;
            int best=-1;float closest=reach;
            foreach(var cell in orderedCells)
            {
                if(!cell.bounds.IntersectRay(ray,out var enter)||enter>closest)continue;
                foreach(int id in cell.ids)
                {
                    ref var e=ref entries[id];if(e.hidden||e.state!=PandaDisplayState.Loose)continue;
                    var inv=Quaternion.Inverse(e.rotation);
                    var w=WaveAt(e.waveCenter);
                    var origin=ray.origin-new Vector3(w.x,w.y,w.z);origin.y/=1f-w.w;
                    var direction=ray.direction;direction.y/=1f-w.w;
                    // Ray-test the raised presentation. The saved pose and drop footprint stay unchanged.
                    var local=new Ray(inv*(origin-ToyCenter(id)),inv*direction);
                    var size=e.type==search?e.size*(1+SearchGrowth*searchAmount):e.size;
                    if(new Bounds(Vector3.zero,size).IntersectRay(local,out var hit))
                    {hit/=direction.magnitude;if(hit>=0&&hit<closest){closest=hit;best=id;}}
                }
            }
            return best;
        }
        internal bool IsRackBody(int rack,Transform hit)=>rack>=0 && fixtures[rack].body && hit.IsChildOf(fixtures[rack].body.transform);
        internal int AimStock(Ray ray,float reach,int rack)
        {
            if(!FirstViewReady || rack<0 || fixtures[rack].placed==null)return -1;
            var front=floor.RackRotation(rack)*Vector3.forward;
            if(Vector3.Dot(ray.origin-floor.RackBase(rack),front)<=0)return -1;
            int best=-1;
            foreach(int id in fixtures[rack].placed)
            {
                ref var e=ref entries[id];
                if(e.hidden)continue;
                var inv=Quaternion.Inverse(e.rotation);
                var local=new Ray(inv*(ray.origin-e.center),inv*ray.direction);
                if(new Bounds(Vector3.zero,e.size).IntersectRay(local,out var d) && d<reach)
                {reach=d;best=id;}
            }
            return best;
        }
        public int AimRack(Ray ray,float reach)=>AimRack(ray,reach,out _);
        public int AimRack(Ray ray,float reach,out float closest)
        {
            closest=reach;
            if(!FirstViewReady)return -1;
            int best=-1;
            for(int i=0;i<fixtures.Length;i++)
            {
                ref var fixture=ref fixtures[i];
                if(fixture.bounds.IntersectRay(ray,out var d)&&d<closest){closest=d;best=i;}
                if(fixture.sign&&fixture.sign.Hit(ray,out d)&&d<closest){closest=d;best=i;}
            }
            return best;
        }
        public bool TryDropPoint(Vector3 proposedXZ,Vector3 looseDimensions,out Vector3 centre)
            =>TryDropPoint(proposedXZ,looseDimensions,Quaternion.identity,out centre);
        public bool TryDropPoint(Vector3 proposedXZ,Vector3 size,Quaternion rotation,out Vector3 centre)
        {
            centre=default;if(!FirstViewReady)return false;
            centre=new Vector3(proposedXZ.x,size.y*.5f,proposedXZ.z);
            Vector3 extent=RotatedBounds(Vector3.zero,rotation,size).extents;
            var floorBox=new Bounds(centre,new Vector3(extent.x*2+.11f,2f,extent.z*2+.11f));
            foreach(var c in orderedCells)
            {
                if(!c.bounds.Intersects(floorBox))continue;
                foreach(int id in c.ids)
                {
                    ref var e=ref entries[id];if(e.state!=PandaDisplayState.Loose)continue;
                    Vector3 delta=e.center-proposedXZ;delta.y=0;
                    float radius=extent.magnitude+e.size.magnitude*.5f;
                    if(delta.sqrMagnitude<=radius*radius && GroundFootprintsOverlap(delta,size,rotation,e.size,e.rotation))return false;
                    if(e.tipped)
                    {
                        var rest=e.restCenter-proposedXZ;rest.y=0;
                        if(rest.sqrMagnitude<=radius*radius && GroundFootprintsOverlap(rest,size,rotation,e.size,e.restRotation))return false;
                    }
                }
            }
            return DropRoomClear(centre,size,rotation);
        }
        internal bool OverlapsPile(Vector3 center,Vector3 size,Quaternion facing,List<int> nearby)
        {
            foreach(int id in nearby)
            {
                ref var toy=ref entries[id];
                float height=RotatedBounds(toy.center,toy.rotation,toy.size).extents.y;
                if(Mathf.Abs(center.y-toy.center.y)>=size.y*.5f+height)continue;
                if(GroundFootprintsOverlap(center-toy.center,size,facing,toy.size,toy.rotation))return true;
            }
            return false;
        }
        internal void SweepPile(Vector3 position,Vector3 direction,Vector3 half,Quaternion facing,List<int> nearby,
            ref float distance,ref Vector3 normal)
        {
            foreach(int id in nearby)
            {
                ref var toy=ref entries[id];
                var offset=position-toy.center;
                float reach=distance+half.magnitude+toy.size.magnitude*.5f;
                if(offset.sqrMagnitude>reach*reach)continue;
                var inverse=Quaternion.Inverse(toy.rotation);
                var extent=(toy.size+RotatedBounds(Vector3.zero,inverse*facing,half*2).size)*.5f;
                var ray=new Ray(inverse*offset,inverse*direction);
                if(!new Bounds(Vector3.zero,extent*2).IntersectRay(ray,out float hit) || hit<0 || hit>distance)continue;
                var p=ray.GetPoint(hit);
                var d=extent-new Vector3(Mathf.Abs(p.x),Mathf.Abs(p.y),Mathf.Abs(p.z));
                var axis=d.y<=d.x && d.y<=d.z?Vector3.up*Mathf.Sign(p.y):
                    d.x<=d.z?Vector3.right*Mathf.Sign(p.x):Vector3.forward*Mathf.Sign(p.z);
                if(Vector3.Dot(ray.direction,axis)>=0)continue;
                normal=toy.rotation*axis;distance=hit;
            }
        }
        internal bool DropRoomClear(Vector3 centre,Vector3 size,Quaternion rotation)
        {
            Vector3 extent=RotatedBounds(Vector3.zero,rotation,size).extents;
            float rx=extent.x+.055f,rz=extent.z+.055f;
            float x=centre.x,z=centre.z;
            if(x-rx < -25.9f||x+rx>13.6f||z-rz<1.0f||z+rz>37.2f||(x-rx< -13.9f&&z-rz<19.5f))return false;
            var floorBox=new Bounds(new Vector3(x,1,z),new Vector3(rx*2,2,rz*2));
            foreach(var f in fixtures)if(f.bounds.Intersects(floorBox))return false;
            var half=Vector3.Max(size*.5f-Vector3.up*.008f,Vector3.one*.01f);
            return !Physics.CheckBox(centre,half,rotation,~0,QueryTriggerInteraction.Ignore);
        }
        internal static bool GroundFootprintsOverlap(Vector3 delta,Vector3 a,Quaternion qa,Vector3 b,Quaternion qb)
        {
            if(Mathf.Abs((qa*Vector3.up).y)<.99999f || Mathf.Abs((qb*Vector3.up).y)<.99999f)
            {
                var ar=qa*Vector3.right*a.x;var au=qa*Vector3.up*a.y;var af=qa*Vector3.forward*a.z;
                var br=qb*Vector3.right*b.x;var bu=qb*Vector3.up*b.y;var bf=qb*Vector3.forward*b.z;
                bool Separated(Vector3 edge)
                {
                    var axis=new Vector3(-edge.z,0,edge.x);
                    if(axis.sqrMagnitude<.00000001f)return false;
                    float span=Mathf.Abs(Vector3.Dot(axis,ar))+Mathf.Abs(Vector3.Dot(axis,au))+Mathf.Abs(Vector3.Dot(axis,af))
                             + Mathf.Abs(Vector3.Dot(axis,br))+Mathf.Abs(Vector3.Dot(axis,bu))+Mathf.Abs(Vector3.Dot(axis,bf));
                    return 2*Mathf.Abs(Vector3.Dot(axis,delta))>=span;
                }
                return !(Separated(ar)||Separated(au)||Separated(af)||Separated(br)||Separated(bu)||Separated(bf));
            }
            var right=qa*Vector3.right;var forward=qa*Vector3.forward;
            var otherRight=qb*Vector3.right;var otherForward=qb*Vector3.forward;
            float c=Mathf.Abs(Vector3.Dot(right,otherRight)),s=Mathf.Abs(Vector3.Dot(right,otherForward));
            return 2*Mathf.Abs(Vector3.Dot(delta,right)) < a.x+b.x*c+b.z*s &&
                   2*Mathf.Abs(Vector3.Dot(delta,forward)) < a.z+b.x*s+b.z*c &&
                   2*Mathf.Abs(Vector3.Dot(delta,otherRight)) < b.x+a.x*c+a.z*s &&
                   2*Mathf.Abs(Vector3.Dot(delta,otherForward)) < b.z+a.x*s+a.z*c;
        }
        void OnDisable()=>SetRackOutline(-1);
        void OnDestroy()
        {
            ReleaseToyEffects();
            rackGuideDraw?.Release();
            if(rackGuideMaterial)Destroy(rackGuideMaterial);
            if(hoverMaterial)Destroy(hoverMaterial);
            if(ghostMaterial)Destroy(ghostMaterial);
            if(floor!=null){floor.ToyChanged-=Refresh;floor.RackChanged-=UpdateSign;}
            foreach(var c in orderedCells)if(c.far)Destroy(c.far);
        }
    }
}

