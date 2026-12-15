using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace CatPanda
{
    // The layout is immutable. Only player transactions belong in a save.
    public sealed partial class PandaFloor : IPandaPlayerFloor, IDisposable
    {
        sealed class Variant
        {
            public int placed;
            public string name;
            public Vector3 size;
            public readonly int[] quota=new int[3];
            public readonly Vector4[][] slots=new Vector4[3][];
            public readonly List<int> copies=new List<int>();
        }
        struct Toy
        {
            public int type, column, rack;
            public bool groundPickup, picked;
            public PandaDisplayState state;
            public Vector3 center;
            public Quaternion rotation;
        }
        sealed class Rack
        {
            public int profile, type=-1, filled, firstToy=-1;
            public Vector3 position;
            public float stockTop;
            public Quaternion rotation;
            // Half of the authored, unscaled shelf or bin footprint, in metres.
            public Vector2 HalfFootprint=>profile==2?new Vector2(.800207f,.315079f):new Vector2(1.39624f,.632051f);
        }
        readonly Variant[] variants;
        internal float LargestLooseRadius {get; private set;}
        readonly Rack[] racks;
        readonly Toy[] toys;
        readonly PandaPilePoses pilePoses;
        readonly List<int>[] columns;
        readonly int[] partial;
        readonly List<int> hand=new List<int>(15);
        readonly Dictionary<int,int> landedOn=new Dictionary<int,int>();
        readonly Dictionary<int,List<int>> aboveToy=new Dictionary<int,List<int>>();
        readonly Dictionary<int,HashSet<int>> pickupBlockers=new Dictionary<int,HashSet<int>>();
        readonly HashSet<string> delivered=new HashSet<string>(StringComparer.Ordinal);
        readonly PandaJournal journal;
        // Pre-revision journals used the original 46-rack plan and had no layout tag.
        const uint OriginalRackPlan=0xf60062fa;
        readonly uint rackPlan;
        uint recordedRackPlan=OriginalRackPlan;
        int selected=-1, cash=200, searchCredits, magnetCredits, capacity=10;
        bool replaying;
        bool checkLegacyPlayerPosition;
        byte[] layoutDuringReplay;
        HashSet<int> legacyDrops;
        public Func<string,string> LocalizeName;
        public event Action<int> ToyChanged;
        public event Action<int> RackChanged;
        public int ToyCount=>toys.Length;
        public int RackCount=>racks.Length;
        public int InventoryCount=>hand.Count;
        public int InventoryCapacity=>capacity;
        public int SelectedId=>selected;
        public int PlacedCount {get; private set;}
        public const int ShortGoalSize=25;
        const string StarterSearchReceipt="floor1-starter-search",StarterMagnetReceipt="floor1-starter-magnet";
        public int LastGoalBonus { get; private set; }
        public string LastMilestone { get; private set; }
        internal bool FirstCategoryJustCompleted {get; private set;}
        bool firstCategoryComplete;
        public bool Restored {get; private set;}
        public static readonly Vector3 Spawn=new Vector3(-7.84f,.04f,33.75f);
        public static readonly Vector2 SpawnLook=new Vector2(0f,26.5f);
        public Vector3 PlayerPosition {get; private set;}=Spawn;
        public Vector2 PlayerLook {get; private set;}=SpawnLook;
        const byte PickOp=1, PlaceOp=2, DropOp=3, SelectOp=4, SearchOp=5, MagnetOp=6, GrantOp=7, PoseOp=8, BundleOp=9, RewardedPlaceOp=10;
        const byte RackSearchOp=11, RackMagnetOp=12, PileDropOp=13, RackRideOp=14, BatchPlaceOp=15;
        const byte MixedGroundTransaction=16, SpillFloorTransaction=32, RackPlanBoundary=64, FlatFloorTransaction=128;
        public const int RackRidePrice=10, MaximumCapacity=60;
        const int LegacySearchPrice=6, LegacyMagnetPrice=30;

        public PandaFloor(byte[] bytes,string saveFile=null)
        {
            using(var reader=new BinaryReader(new MemoryStream(bytes,false)))
            {
                if(Encoding.ASCII.GetString(reader.ReadBytes(4))!="CPS1")throw new InvalidDataException("Invalid Floor 1 layout.");
                variants=new Variant[reader.ReadInt32()];racks=new Rack[reader.ReadInt32()];toys=new Toy[reader.ReadInt32()];
                if(racks.Length>256)throw new InvalidDataException("Floor rack IDs exceed the journal range.");
                uint plan=2166136261;
                partial=new int[variants.Length];
                for(int t=0;t<variants.Length;t++)
                {
                    var v=variants[t]=new Variant();partial[t]=-1;
                    v.name=Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadByte()));v.size=ReadVector(reader);
                    LargestLooseRadius=Mathf.Max(LargestLooseRadius,v.size.magnitude*.75f);
                    for(int p=0;p<3;p++)
                    {
                        // Quotas and slot counts determine which old assignments remain legal.
                        plan=HashPlan(plan,bytes,(int)reader.BaseStream.Position,4);
                        v.quota[p]=reader.ReadUInt16();v.slots[p]=new Vector4[reader.ReadUInt16()];
                        for(int j=0;j<v.slots[p].Length;j++)
                            v.slots[p][j]=new Vector4(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    }
                }
                rackPlan=HashPlan(plan,bytes,(int)reader.BaseStream.Position,racks.Length*13);
                for(int r=0;r<racks.Length;r++)
                {
                    var b=racks[r]=new Rack();b.profile=reader.ReadByte();
                    b.position=new Vector3(reader.ReadSingle(),0,reader.ReadSingle());
                    b.rotation=Quaternion.Euler(0,reader.ReadSingle(),0);
                }
                var firstInColumn=new int[toys.Length];
                Array.Fill(firstInColumn,-1);
                for(int i=0;i<toys.Length;i++)
                {
                    int t=reader.ReadByte(), col=reader.ReadUInt16();
                    if(col>=toys.Length || t>=variants.Length)throw new InvalidDataException("Invalid loose toy record.");
                    float x=reader.ReadSingle(),z=reader.ReadSingle(),yaw=reader.ReadSingle();
                    float h=variants[t].size.y*1.5f;
                    float baseY=0;
                    int support=-1;
                    if(firstInColumn[col]<0)firstInColumn[col]=i;
                    else
                    {
                        // Only older multi-layer layouts need a list of toys that settle together.
                        if(columns==null)columns=new List<int>[toys.Length];
                        var group=columns[col];
                        if(group==null)
                        {
                            int first=firstInColumn[col];
                            group=columns[col]=new List<int>{first};
                            toys[first].column=col;
                        }
                        var below=toys[group[group.Count-1]];
                        baseY=below.center.y+variants[below.type].size.y*.75f;
                        group.Add(i);support=col;
                    }
                    toys[i]=new Toy{type=t,column=support,rack=-1,center=new Vector3(x,baseY+h*.5f,z),rotation=Quaternion.Euler(0,yaw,0)};
                    variants[t].copies.Add(i);
                }
                if(reader.BaseStream.Position!=bytes.Length)throw new InvalidDataException("Unexpected layout data.");
            }
            pilePoses=PandaPilePoses.Load(bytes,toys.Length);
            if(saveFile!=null)
            {
                replaying=true;
                layoutDuringReplay=bytes;
                try
                {
                    journal=new PandaJournal(saveFile,ReadSnapshot,Replay);
                    FinishLegacyLayout();
                    int starterRecords=(delivered.Contains(StarterSearchReceipt)?1:0)+(delivered.Contains(StarterMagnetReceipt)?1:0);
                    Restored=journal.HasSnapshot || journal.Count>starterRecords;
                }
                catch {journal?.Dispose();throw;}
                finally {replaying=false;layoutDuringReplay=null;legacyDrops=null;}
            }
        }
        static Vector3 ReadVector(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static uint HashPlan(uint hash,byte[] bytes,int from,int length)
        {
            for(int i=from;i<from+length;i++)hash=unchecked((hash^bytes[i])*16777619u);
            return hash;
        }
        static void WriteVector(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        bool ValidId(int id)=>id>=0&&id<toys.Length;
        void Record(byte op,Action<BinaryWriter> payload)
        {
            if(replaying||journal==null)return;
            if(columns==null)op|=FlatFloorTransaction|SpillFloorTransaction|MixedGroundTransaction;
            if(recordedRackPlan==rackPlan){journal.Append(op,payload);return;}
            // Write the revision and the first new action together under the same checksum.
            // Simply opening or closing an older save leaves its bytes untouched.
            journal.Append((byte)(op|RackPlanBoundary),w=>{w.Write(rackPlan);payload(w);});
            recordedRackPlan=rackPlan;
        }
        public int ToyType(int id)=>toys[id].type;
        public PandaDisplayState ToyState(int id)=>toys[id].state;
        public Vector3 DisplayCenter(int id)=>pilePoses!=null&&pilePoses.TryGet(id,out var p)?p.center:toys[id].center;
        public Quaternion DisplayRotation(int id)=>pilePoses!=null&&pilePoses.TryGet(id,out var p)?p.rotation:toys[id].rotation;
        public int PileSupport(int id)=>landedOn.TryGetValue(id,out int support)?support:pilePoses?.Support(id)??-1;
        public bool SupportsPileToy(int id)=>aboveToy.ContainsKey(id)||(pilePoses!=null&&pilePoses.IsSupport(id));
        public Vector3 RestCenter(int id)=>toys[id].center;
        public Quaternion RestRotation(int id)=>toys[id].rotation;
        public Vector3 RackBase(int r)=>racks[r].position;
        public Quaternion RackRotation(int r)=>racks[r].rotation;
        public bool IsTallShelf(int r)=>racks[r].profile==2;
        public bool IsIslandBin(int r)=>racks[r].profile==1;
        // The slot centres in RebakeRackLayout.py use the shortest deck's usable height.
        const float MaxShelfHeight=.305f;
        public float RackScale(int id,int r)=>IsTallShelf(r)?Mathf.Min(1f,MaxShelfHeight/variants[toys[id].type].size.y):1f;
        public int RackType(int r)=>racks[r].type;
        public int RackFilled(int r)=>racks[r].filled;
        public float RackStockTop(int r)=>racks[r].stockTop;
        public int RackSlots(int r)=>racks[r].type<0?0:variants[racks[r].type].slots[racks[r].profile].Length;
        public int VariantCount=>variants.Length;
        public int VariantTotal(int t)=>variants[t].copies.Count;
        public int VariantPlaced(int type)
        {
            return variants[type].placed;
        }
        public string DisplayName(int t)=>LocalizeName?.Invoke(variants[t].name)??variants[t].name;
        public int ItemRack(int id)=>toys[id].rack;
        internal string AnalyticsToyType(int variant)=>variants[variant].name.ToLowerInvariant().Replace(' ','_');
        public bool CanPlace(int id,int r)=>Placement(id,r)==PandaPlacement.Allowed;
        public PandaPlacement Placement(int id,int r)
        {
            if(!ValidId(id)||r<0||r>=racks.Length||toys[id].state!=PandaDisplayState.Carried)return PandaPlacement.Unavailable;
            int t=toys[id].type;
            var rack=racks[r];
            if(partial[t]==r)return PandaPlacement.Allowed;
            if(rack.type>=0)return rack.type==t?PandaPlacement.Full:PandaPlacement.WrongType;
            var remaining=variants[t].quota;
            if(remaining[0]+remaining[1]+remaining[2]==0)return PandaPlacement.Limit;
            if(partial[t]>=0)return PandaPlacement.FinishRack;
            return remaining[rack.profile]>0?PandaPlacement.Allowed:PandaPlacement.WrongProfile;
        }
        public int ChooseRack(int id,Vector3 from)
        {
            int chosen=-1;float best=float.MaxValue;
            for(int r=0;r<racks.Length;r++)if(CanPlace(id,r))
            {
                float distance=(racks[r].position-from).sqrMagnitude;
                if(distance<best){chosen=r;best=distance;}
            }
            return chosen;
        }
        static class OriginalFixtures
        {
            // Original CPS1 fixture centres, in the order used by the old Place records.
            internal static readonly float[] XZ={
                -4.2f,1.5325f, -1.25f,1.5325f, 1.7f,1.5325f, 4.65f,1.5325f, 7.6f,1.5325f, 10f,1.2155f,
                13.2175f,4.08f, 13.2175f,12.6f, 13.2175f,15.55f, 13.2175f,18.5f, 13.2175f,21.45f,
                13.2175f,24.4f, 13.2175f,27.35f, 13.2175f,30.3f, 13.2175f,33.25f, 13.5345f,35.6f,
                -24.4f,36.8675f, -21.45f,36.8675f, -18.5f,36.8675f, -15.55f,36.8675f, -10.55f,36.8675f,
                -7.6f,36.8675f, -4.65f,36.8675f, -1.7f,36.8675f, 1.25f,36.8675f, 4.2f,36.8675f,
                7.15f,36.8675f, 9.55f,37.1845f, -13.3675f,3.3f, -13.3675f,6.25f, -13.3675f,9.2f,
                -13.3675f,12.15f, -13.3675f,15.1f, -13.6845f,17.5f, -24.4f,19.9125f, -21.45f,19.9125f,
                -18.5f,19.9125f, -16.1f,19.5955f, -7.3665f,13f, -4.4335f,13f, 4.1335f,14.9f, 7.0665f,14.9f,
                -8.3665f,28.4f, -5.4335f,28.4f, 2.5335f,31.9f, 5.4665f,31.9f
            };
        }
        bool RestorePlacement(int id,int oldRack)
        {
            if(recordedRackPlan==rackPlan)return Place(id,oldRack,out _);
            if(!ValidId(id)||toys[id].state!=PandaDisplayState.Carried)return false;
            Vector3 from;
            if(recordedRackPlan==OriginalRackPlan)
            {
                var xz=OriginalFixtures.XZ;
                if(oldRack*2>=xz.Length)return false;
                from=new Vector3(xz[2*oldRack],0,xz[2*oldRack+1]);
            }
            else from=oldRack<racks.Length?racks[oldRack].position:PlayerPosition;
            // Continue any partial rack for this toy. Otherwise choose the nearest available
            // fixture whose quota guarantees enough slots for every remaining copy.
            int target=partial[toys[id].type];
            if(target<0)target=ChooseRack(id,from);
            return Place(id,target,out _);
        }
        public bool Pick(int id)
        {
            if(!ValidId(id)||toys[id].state!=PandaDisplayState.Loose||hand.Count>=capacity)return false;
            Record(PickOp,w=>w.Write((ushort)id));Collect(id);return true;
        }
        void Collect(int id)
        {
            foreach(int held in hand)
                if(pickupBlockers.TryGetValue(held,out var blockers) && blockers.Remove(id) && blockers.Count==0)
                    pickupBlockers.Remove(held);
            int formerSupport=PileSupport(id);
            SetSupport(id,-1);
            int settled=pilePoses?.Remove(id)??-1;
            ref var toy=ref toys[id];var col=toy.column;
            // The certified upright footprint survives pickup, including replayed pickups.
            // Legacy stacked columns can settle into the vacated space.
            toy.groundPickup=col<0 && Mathf.Abs(toy.center.y-variants[toy.type].size.y*.75f)<.005f;
            if(col>=0)
            {
                var group=columns[col];int level=group.IndexOf(id);group.RemoveAt(level);
                float h=variants[toy.type].size.y*1.5f;
                for(int j=level;j<group.Count;j++)
                {
                    int above=group[j];toys[above].center.y-=h;ToyChanged?.Invoke(above);
                }
            }
            toy.picked=true;toy.column=-1;toy.state=PandaDisplayState.Carried;hand.Add(id);selected=id;ToyChanged?.Invoke(id);
            if(settled>=0)ToyChanged?.Invoke(settled);
            if(formerSupport>=0)ToyChanged?.Invoke(formerSupport);
            SettleAbove(id);
            if(settled>=0)SettleAbove(settled);
        }
        void RemoveHand(int id)
        {
            pickupBlockers.Remove(id);hand.Remove(id);if(selected==id)selected=hand.Count>0?hand[hand.Count-1]:-1;
        }
        public bool TryPlacementPose(int id,int r,out Pose pose)
        {
            pose=Pose.identity;
            if(!CanPlace(id,r))return false;
            pose=SlotPose(id,r,0);
            return true;
        }
        Pose SlotPose(int id,int r,int offset)
        {
            var rack=racks[r];
            var slot=variants[toys[id].type].slots[rack.profile][rack.filled+offset];
            return new Pose(rack.position+rack.rotation*new Vector3(slot.x,slot.y,slot.z),
                rack.rotation*Quaternion.Euler(0,slot.w,0));
        }
        struct PlacementStep
        {
            public int id,bonus;
            public Pose pose;
            public bool firstCategory,completeRack;
            public string milestone;
        }
        PlacementStep PlanPlacement(int id,int r,int offset,int balance)
        {
            var b=racks[r];var variant=variants[toys[id].type];
            int sorted=PlacedCount+offset+1;
            bool firstCategory=!firstCategoryComplete && variant.placed+offset+1==variant.copies.Count;
            bool completeRack=b.filled+offset+1==variant.slots[b.profile].Length;
            bool shortGoal=sorted%ShortGoalSize==0 || sorted==ToyCount;
            int milestoneBonus=(sorted==10?2:0)+(firstCategory?3:0)+(sorted==(ToyCount+1)/2?5:0)+(sorted==ToyCount?10:0);
            return new PlacementStep{
                id=id,pose=SlotPose(id,r,offset),firstCategory=firstCategory,completeRack=completeRack,
                bonus=Math.Min(int.MaxValue-balance,(shortGoal?2:0)+(completeRack?1:0)+milestoneBonus),
                milestone=sorted==ToyCount?"floor_complete":sorted==(ToyCount+1)/2?"half_floor":
                    firstCategory?"first_category":sorted==10?"first_ten":null
            };
        }
        public bool Place(int id,int r,out bool rackComplete)
        {
            rackComplete=false;
            if(!CanPlace(id,r))return false;
            var step=PlanPlacement(id,r,0,cash);
            RecordSinglePlacement(step,r);
            ApplyPlacement(step,r);
            rackComplete=step.completeRack;
            return true;
        }
        void RecordSinglePlacement(PlacementStep step,int r)
        {
            Record(RewardedPlaceOp,w=>{w.Write((ushort)step.id);w.Write((byte)r);w.Write((byte)step.bonus);});
        }
        // One press fills just this rack, selected toy first, then newest matches.
        // Decide the exact IDs and payouts before writing or publishing any changes.
        public int PlaceMatching(int first,int r,Action<int,bool,int> onPlaced=null)
        {
            if(!CanPlace(first,r))return 0;
            int type=toys[first].type;
            int space=variants[type].slots[racks[r].profile].Length-racks[r].filled;
            var steps=new List<PlacementStep>(Math.Min(space,hand.Count));
            int balance=cash,matching=1;
            void Add(int id)
            {
                var step=PlanPlacement(id,r,steps.Count,balance);
                steps.Add(step);balance+=step.bonus;
            }
            Add(first);
            for(int i=hand.Count-1;i>=0;i--)
            {
                int id=hand[i];
                if(id==first || toys[id].type!=type)continue;
                matching++;
                if(steps.Count<space)Add(id);
            }
            if(steps.Count==1)RecordSinglePlacement(steps[0],r);
            else Record(BatchPlaceOp,w=>{
                w.Write((byte)r);w.Write((byte)steps.Count);
                foreach(var step in steps){w.Write((ushort)step.id);w.Write((byte)step.bonus);}
            });
            // Keep per-item progress visible to the HUD and milestone listeners. If
            // a presentation callback fails, still finish the already saved batch.
            int next=0;
            try
            {
                while(next<steps.Count)
                {
                    var step=steps[next++];
                    ApplyPlacement(step,r);
                    onPlaced?.Invoke(step.id,step.completeRack,matching);
                }
            }
            finally
            {
                while(next<steps.Count)ApplyPlacement(steps[next++],r,false);
            }
            return steps.Count;
        }
        void ApplyPlacement(PlacementStep step,int r,bool notify=true)
        {
            FirstCategoryJustCompleted=step.firstCategory;
            LastMilestone=step.milestone;
            LastGoalBonus=replaying?0:step.bonus;
            FillSlot(step.id,r,step.pose);
            RemoveHand(step.id);
            ChangeCash(LastGoalBonus,notify);
            if(!notify)return;
            ToyChanged?.Invoke(step.id);RackChanged?.Invoke(r);
        }
        // Loading a snapshot fills these slots directly, without picking toys or paying bonuses.
        void FillSlot(int id,int r,Pose pose)
        {
            ref var toy=ref toys[id];int t=toy.type;var b=racks[r];var variant=variants[t];
            variant.placed++;
            firstCategoryComplete|=variant.placed==variant.copies.Count;
            if(b.type<0){b.type=t;b.firstToy=id;variants[t].quota[b.profile]--;partial[t]=r;}
            b.filled++;
            toy.state=PandaDisplayState.Placed;toy.rack=r;
            toy.center=pose.position;toy.rotation=pose.rotation;
            b.stockTop=Mathf.Max(b.stockTop,toy.center.y+variant.size.y*RackScale(id,r)*.5f);
            if(b.filled==variant.slots[b.profile].Length)partial[t]=-1;
            slotOrder.Add(id);
            PlacedCount++;
        }
        public bool CanReturnToPickup(int id)=>ValidId(id) && toys[id].state==PandaDisplayState.Carried && toys[id].groundPickup && !pickupBlockers.ContainsKey(id);
        // The journal records only the released toy. Removing a support replays the same settling.
        int SurfaceBelow(int id,Vector3 point,Quaternion rotation,float ceiling,out float height,List<int> nearby=null)
        {
            var size=variants[toys[id].type].size*1.5f;
            float radius=size.magnitude*.5f;
            height=0;int support=-1;
            int count=nearby?.Count??toys.Length;
            for(int index=0;index<count;index++)
            {
                int i=nearby==null?index:nearby[index];
                if(i==id || toys[i].state!=PandaDisplayState.Loose)continue;
                var otherSize=variants[toys[i].type].size*1.5f;
                var delta=DisplayCenter(i)-point;float range=radius+otherSize.magnitude*.5f;
                if(delta.x*delta.x+delta.z*delta.z>range*range)continue;
                var q=DisplayRotation(i);var vertical=Quaternion.Inverse(q)*Vector3.up;
                float top=point.y+delta.y+.5f*(Mathf.Abs(vertical.x)*otherSize.x+
                    Mathf.Abs(vertical.y)*otherSize.y+Mathf.Abs(vertical.z)*otherSize.z);
                if(top<height || (top==height && i>=support) || point.y+delta.y>=ceiling)continue;
                delta.y=0;
                if(!PandaWorld.GroundFootprintsOverlap(delta,size,rotation,otherSize,q))continue;
                height=top;support=i;
            }
            return support;
        }
        internal bool TryPileLanding(int id,Vector3 point,Quaternion rotation,List<int> nearby,out Pose pose,out int support)
        {
            support=SurfaceBelow(id,point,rotation,float.PositiveInfinity,out float top,nearby);
            pose=default;
            if(support<0 || top>1.20f)return false;
            // The centre of gravity must be over the supporting toy, even if a
            // neighbouring plush shoulder is the highest point underneath this footprint.
            var offset=DisplayCenter(support)-point;offset.y=0;
            var supportSize=variants[toys[support].type].size;
            float stableRadius=.42f*Mathf.Min(supportSize.x,supportSize.z);
            if(offset.sqrMagnitude>stableRadius*stableRadius)return false;
            point.y=top+variants[toys[id].type].size.y*.75f;
            pose=new Pose(point,rotation);return true;
        }
        void SetSupport(int child,int next)
        {
            if(landedOn.TryGetValue(child,out int former))
            {
                var old=aboveToy[former];old.Remove(child);
                if(old.Count==0)aboveToy.Remove(former);
                landedOn.Remove(child);ToyChanged?.Invoke(former);
            }
            if(next<0)return;
            if(!aboveToy.TryGetValue(next,out var children))aboveToy.Add(next,children=new List<int>(1));
            children.Add(child);landedOn.Add(child,next);ToyChanged?.Invoke(next);
        }
        void SettleAbove(int support)
        {
            if(!aboveToy.TryGetValue(support,out var children))return;
            foreach(int child in children.ToArray())
            {
                ref var toy=ref toys[child];float half=variants[toy.type].size.y*.75f;
                int next=SurfaceBelow(child,toy.center,toy.rotation,toy.center.y-.001f,out float height);
                SetSupport(child,next);
                toy.center.y=height+half;UpdatePickupBlockers(child);ToyChanged?.Invoke(child);
                SettleAbove(child);
            }
        }
        public bool Drop(int id,Vector3 center,Quaternion rot,int support=-1)
        {
            if(!ValidId(id)||toys[id].state!=PandaDisplayState.Carried||!Finite(center.x)||!Finite(center.y)||!Finite(center.z)||!Finite(rot.eulerAngles.y))return false;
            if(support>=0 && (!ValidId(support)||ToyState(support)!=PandaDisplayState.Loose||center.y<=DisplayCenter(support).y))return false;
            float yaw=rot.eulerAngles.y;
            Record(support>=0?PileDropOp:DropOp,w=>{
                w.Write((ushort)id);WriteVector(w,center);w.Write(yaw);
                if(support>=0)w.Write((ushort)support);
            });
            if(support>=0)SetSupport(id,support);
            ref var toy=ref toys[id];toy.state=PandaDisplayState.Loose;toy.center=center;toy.rotation=Quaternion.Euler(0,yaw,0);
            RemoveHand(id);
            UpdatePickupBlockers(id);
            ToyChanged?.Invoke(id);return true;
        }
        void UpdatePickupBlockers(int id)
        {
            ref var toy=ref toys[id];var size=variants[toy.type].size*1.5f;
            foreach(int held in hand)
            {
                ref var other=ref toys[held];var otherSize=variants[other.type].size*1.5f;
                bool overlaps=other.groundPickup && toy.center.y-size.y*.5f<other.center.y+otherSize.y*.5f &&
                    PandaWorld.GroundFootprintsOverlap(toy.center-other.center,size,toy.rotation,otherSize,other.rotation);
                pickupBlockers.TryGetValue(held,out var blockers);
                if(overlaps)
                {
                    if(blockers==null)pickupBlockers.Add(held,blockers=new HashSet<int>());
                    blockers.Add(id);
                }
                else if(blockers!=null && blockers.Remove(id) && blockers.Count==0)pickupBlockers.Remove(held);
            }
        }
        internal int HeldAt(int index)=>hand[index];
        internal void SelectHeld(int id)
        {
            if(id==selected||!hand.Contains(id))return;
            Record(SelectOp,w=>w.Write((ushort)id));selected=id;
        }
        public void CycleHeld()
        {
            if(hand.Count<2)return;
            SelectHeld(hand[(1+hand.IndexOf(selected))%hand.Count]);
        }
        public int NearestLoose(int variant,Vector3 origin)
        {
            int best=-1;float distance=float.MaxValue;
            if(variant<0||variant>=variants.Length)return -1;
            foreach(int id in variants[variant].copies)
            {
                if(toys[id].state!=PandaDisplayState.Loose)continue;
                float d=(DisplayCenter(id)-origin).sqrMagnitude;if(d>=distance)continue;best=id;distance=d;
            }
            return best;
        }
        public int BoosterVariant(int aimedRack)
        {
            if(selected>=0)return toys[selected].type;
            return hand.Count==0 && (uint)aimedRack<(uint)racks.Length && racks[aimedRack].filled>0 ? racks[aimedRack].type : -1;
        }
        bool ValidSearchTarget(int variant,int aimedRack) =>
            variant>=0 && BoosterVariant(aimedRack)==variant && NearestLoose(variant,PlayerPosition)>=0;
        public bool UseSearch(int variant,int aimedRack=-1)
        {
            if(searchCredits<=0||!ValidSearchTarget(variant,aimedRack))return false;
            if(selected>=0)Record(SearchOp,w=>w.Write((byte)variant));
            else Record(RackSearchOp,w=>w.Write((ushort)racks[aimedRack].firstToy));
            searchCredits--;return true;
        }
        public bool UseMagnet(int variant,List<PandaMagnetPickup> results,int aimedRack=-1)
        {
            results.Clear();
            if(magnetCredits<=0||variant<0||BoosterVariant(aimedRack)!=variant||hand.Count>=capacity)return false;
            foreach(int id in variants[variant].copies)
            {
                if(toys[id].state!=PandaDisplayState.Loose)continue;
                results.Add(new PandaMagnetPickup(id,DisplayCenter(id),DisplayRotation(id)));
                if(hand.Count+results.Count>=capacity)break;
            }
            if(results.Count==0)return false;
            bool fromRack=selected<0;
            Record(fromRack?RackMagnetOp:MagnetOp,w=>{
                if(fromRack)w.Write((ushort)racks[aimedRack].firstToy);
                w.Write((byte)results.Count);foreach(var a in results)w.Write((ushort)a.id);
            });
            foreach(var a in results)Collect(a.id);
            magnetCredits--;return true;
        }
        internal event Action<int> CashChanged;
        void ChangeCash(int delta,bool notify=true)
        {
            cash=checked(cash+delta);
            if(notify && !replaying && delta!=0)CashChanged?.Invoke(delta);
        }
        internal bool PayRackRide()
        {
            if(cash<RackRidePrice)return false;
            Record(RackRideOp,w=>w.Write(RackRidePrice));
            ChangeCash(-RackRidePrice);
            return true;
        }
        internal void GrantStarterBoosters()
        {
            GrantSupply("Search",5,StarterSearchReceipt);
            GrantSupply("Magnet",2,StarterMagnetReceipt);
        }
        public int SupplyBalance(string k)
        {
            switch(k){case "Cash":return cash;case "Search":return searchCredits;case "Magnet":return magnetCredits;case "Slot":return MaximumCapacity-capacity;default:return 0;}
        }
        public int BundleAmount(string kind)=>kind=="Search"?5:kind=="Magnet"?3:kind=="Slot"?Math.Min(4,MaximumCapacity-capacity):0;
        public int BundleCost(string kind)=>kind=="Search"?30:kind=="Magnet"?90:kind=="Slot"?(150*BundleAmount(kind)+3)/4:0;
        public bool BuyBundle(string kind)
        {
            int amount=BundleAmount(kind),price=BundleCost(kind);
            if(amount<=0||cash<price)return false;
            Record(BundleOp,w=>w.Write(kind));ChangeCash(-price);
            if(kind=="Slot")capacity+=amount;
            else if(kind=="Search")searchCredits+=amount;
            else magnetCredits+=amount;
            return true;
        }
        public bool GrantSupply(string kind,int quantity,string transaction)
        {
            if(string.IsNullOrEmpty(transaction)||transaction.Length>512)return false;
            if(delivered.Contains(transaction))return true;
            if(quantity<=0||quantity>1000000)return false;
            switch(kind)
            {
                case "Cash":case "Search":case "Magnet":if((long)SupplyBalance(kind)+quantity>int.MaxValue)return false;break;
                case "Slot":if(quantity>MaximumCapacity-capacity)return false;break;default:return false;
            }
            Record(GrantOp,w=>{w.Write(kind);w.Write(quantity);w.Write(transaction);});delivered.Add(transaction);
            switch(kind){case "Cash":ChangeCash(quantity);break;case "Search":searchCredits+=quantity;break;case "Magnet":magnetCredits+=quantity;break;case "Slot":capacity+=quantity;break;}
            return true;
        }
        public void RememberPlayer(Vector3 pos,Vector2 look)
        {
            if(!Finite(pos.x)||!Finite(pos.y)||!Finite(pos.z)||pos.y< -1||pos.y>4||!Finite(look.x)||!Finite(look.y))return;
            if((pos-PlayerPosition).sqrMagnitude<.0225f&&(look-PlayerLook).sqrMagnitude<4)return;
            Record(PoseOp,w=>{WriteVector(w,pos);w.Write(look.x);w.Write(look.y);});PlayerPosition=pos;PlayerLook=look;
        }
        // Only old loose drops need reconciliation. Wait for the complete legacy history:
        // a later pick/place may have vacated the intended destination. The first
        // transaction made on this flat floor seals that boundary on every subsequent load.
        void FinishLegacyLayout()
        {
            if(checkLegacyPlayerPosition)
            {
                checkLegacyPlayerPosition=false;
                foreach(var rack in racks)
                {
                    var local=Quaternion.Inverse(rack.rotation)*(PlayerPosition-rack.position);
                    var half=rack.HalfFootprint;
                    float dx=Mathf.Max(0,Mathf.Abs(local.x)-half.x),dz=Mathf.Max(0,Mathf.Abs(local.z)-half.y);
                    if(dx*dx+dz*dz>=.3f*.3f)continue;
                    PlayerPosition=Spawn;break;
                }
            }
            if(legacyDrops==null)return;
            legacyDrops.RemoveWhere(id=>toys[id].state!=PandaDisplayState.Loose);
            if(legacyDrops.Count>0)new SavedDropPlacement(this,legacyDrops).Resolve(layoutDuringReplay);
            legacyDrops=null;
        }

        sealed class SavedDropPlacement
        {
            struct Footprint
            {
                public Vector2 center,right,forward,half;
                public bool Intersects(Footprint b)
                {
                    var delta=b.center-center;
                    float c=Mathf.Abs(Vector2.Dot(right,b.right)),s=Mathf.Abs(Vector2.Dot(right,b.forward));
                    const float epsilon=.0005f;
                    return Mathf.Abs(Vector2.Dot(delta,right))<half.x+b.half.x*c+b.half.y*s-epsilon &&
                        Mathf.Abs(Vector2.Dot(delta,forward))<half.y+b.half.x*s+b.half.y*c-epsilon &&
                        Mathf.Abs(Vector2.Dot(delta,b.right))<b.half.x+half.x*c+half.y*s-epsilon &&
                        Mathf.Abs(Vector2.Dot(delta,b.forward))<b.half.y+half.x*s+half.y*c-epsilon;
                }
            }
            readonly PandaFloor floor;
            readonly HashSet<int> dropped;
            readonly Footprint[] shapes;
            readonly Footprint[] fixtures;
            readonly bool[] returning;
            readonly Dictionary<Vector2Int,List<int>> cells=new Dictionary<Vector2Int,List<int>>();
            readonly Queue<int> queue=new Queue<int>();
            float cellSize=.1f;
            public SavedDropPlacement(PandaFloor floor,HashSet<int> dropped)
            {
                this.floor=floor;this.dropped=dropped;
                shapes=new Footprint[floor.toys.Length];
                returning=new bool[shapes.Length];
                fixtures=new Footprint[floor.racks.Length];
                for(int i=0;i<fixtures.Length;i++)
                {
                    var rack=floor.racks[i];
                    fixtures[i]=Upright(rack.position,rack.rotation,rack.HalfFootprint);
                }
            }
            Vector2Int Cell(Vector2 point)=>new Vector2Int(Mathf.FloorToInt(point.x/cellSize),Mathf.FloorToInt(point.y/cellSize));
            static Footprint Upright(Vector3 center,Quaternion rotation,Vector2 half)
            {
                var axis=rotation*Vector3.right;
                return new Footprint{center=new Vector2(center.x,center.z),right=new Vector2(axis.x,axis.z),
                    forward=new Vector2(-axis.z,axis.x),half=half};
            }
            void SetShape(int id)
            {
                ref var toy=ref floor.toys[id];
                var size=floor.variants[toy.type].size;
                var shape=Upright(toy.center,toy.rotation,new Vector2(size.x,size.z)*.75f);
                if(floor.pilePoses!=null&&floor.pilePoses.TryGet(id,out var pose))
                {
                    // Reserve both the current lean and the upright home it returns to when its support is picked.
                    var relative=Quaternion.Inverse(toy.rotation);
                    var tilt=relative*pose.rotation;
                    var offset=relative*(pose.center-toy.center);
                    var x=tilt*Vector3.right*(size.x*.75f);
                    var y=tilt*Vector3.up*(size.y*.75f);
                    var z=tilt*Vector3.forward*(size.z*.75f);
                    var extent=new Vector2(Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z));
                    var horizontal=new Vector2(offset.x,offset.z);
                    var min=Vector2.Min(-shape.half,horizontal-extent);var max=Vector2.Max(shape.half,horizontal+extent);
                    var middle=(min+max)*.5f;shape.center+=shape.right*middle.x+shape.forward*middle.y;shape.half=(max-min)*.5f;
                }
                shapes[id]=shape;
            }
            void Add(int id)
            {
                var cell=Cell(shapes[id].center);
                if(!cells.TryGetValue(cell,out var list)){list=new List<int>();cells.Add(cell,list);}
                list.Add(id);
            }
            void ReturnHome(int id)
            {
                if(returning[id])return;
                returning[id]=true;queue.Enqueue(id);
            }
            bool Contacts(int id,bool displaceDrops)
            {
                var shape=shapes[id];var cell=Cell(shape.center);
                if(!displaceDrops)foreach(var fixture in fixtures)if(shape.Intersects(fixture))return true;
                for(int x=cell.x-1;x<=cell.x+1;x++)for(int z=cell.y-1;z<=cell.y+1;z++)
                {
                    if(!cells.TryGetValue(new Vector2Int(x,z),out var neighbors))continue;
                    foreach(int other in neighbors)
                    {
                        if(id==other||returning[other]||!shape.Intersects(shapes[other]))continue;
                        if(!displaceDrops)return true;
                        if(dropped.Contains(other))ReturnHome(other);
                    }
                }
                return false;
            }
            public void Resolve(byte[] layout)
            {
                // Fixed loose toys keep their layout poses. A saved drop can use another
                // touched item's empty slot, including a mutual swap.
                for(int i=0;i<floor.toys.Length;i++)
                {
                    if(floor.toys[i].state!=PandaDisplayState.Loose)continue;
                    SetShape(i);
                    cellSize=Mathf.Max(cellSize,shapes[i].half.magnitude*2f);
                }
                for(int i=0;i<floor.toys.Length;i++)
                    if(floor.toys[i].state==PandaDisplayState.Loose&&!dropped.Contains(i))Add(i);
                for(int i=0;i<floor.toys.Length;i++)
                {
                    if(!dropped.Contains(i))continue;
                    ref var toy=ref floor.toys[i];toy.center.y=floor.variants[toy.type].size.y*.75f;
                    if(Contacts(i,false))ReturnHome(i);else Add(i);
                }
                // Every baked home is disjoint from all other baked homes. If restoring
                // one displaces an accepted saved drop, restore that drop too. Each ID
                // enters the queue once; only neighboring grid cells are examined.
                const int recordBytes=15;
                int start=layout.Length-recordBytes*floor.toys.Length;
                using(var r=new BinaryReader(new MemoryStream(layout,false)))
                while(queue.Count>0)
                {
                    int id=queue.Dequeue();r.BaseStream.Position=start+id*recordBytes+3;
                    ref var toy=ref floor.toys[id];
                    toy.center.x=r.ReadSingle();toy.center.z=r.ReadSingle();
                    toy.rotation=Quaternion.Euler(0,r.ReadSingle(),0);
                    SetShape(id);Contacts(id,true);
                }
            }
        }
        void Replay(BinaryReader rd)
        {
            bool ok=true;byte op=rd.ReadByte();
            if((op&RackPlanBoundary)!=0){recordedRackPlan=rd.ReadUInt32();op=(byte)(op&~RackPlanBoundary);}
            bool movedRacks=recordedRackPlan!=rackPlan;
            bool flat=(op&FlatFloorTransaction)!=0;
            bool spill=(op&SpillFloorTransaction)!=0;
            bool mixed=(op&MixedGroundTransaction)!=0;
            op=(byte)(op&~(FlatFloorTransaction|SpillFloorTransaction|MixedGroundTransaction));
            if(mixed&&spill&&!movedRacks)FinishLegacyLayout();
            switch(op)
            {
                case PickOp:ok=Pick(rd.ReadUInt16());break;
                case PlaceOp:ok=RestorePlacement(rd.ReadUInt16(),rd.ReadByte());break;
                case RewardedPlaceOp:
                    ok=RestorePlacement(rd.ReadUInt16(),rd.ReadByte());
                    int savedBonus=rd.ReadByte();
                    if(ok)cash=checked(cash+savedBonus);
                    break;
                case BatchPlaceOp:
                    int rack=rd.ReadByte(),count=rd.ReadByte(),type=-1;
                    if(count<2 || count>hand.Count || rd.BaseStream.Length-rd.BaseStream.Position!=3*count)
                        throw new InvalidDataException("Invalid placement batch.");
                    for(int i=0;i<count;i++)
                    {
                        int id=rd.ReadUInt16(),award=rd.ReadByte();
                        if(!ValidId(id) || (i>0 && toys[id].type!=type) || !RestorePlacement(id,rack))
                            throw new InvalidDataException("Invalid toy in placement batch.");
                        type=toys[id].type;
                        cash=checked(cash+award);
                    }
                    break;
                case PileDropOp:
                    int child=rd.ReadUInt16();var landing=ReadVector(rd);float facing=rd.ReadSingle();
                    ok=Drop(child,landing,Quaternion.Euler(0,facing,0),rd.ReadUInt16());break;
                case DropOp:
                    int dropped=rd.ReadUInt16();ok=Drop(dropped,ReadVector(rd),Quaternion.Euler(0,rd.ReadSingle(),0));
                    if(ok&&(!flat||!spill||!mixed||movedRacks)&&columns==null)
                    {
                        if(legacyDrops==null)legacyDrops=new HashSet<int>();
                        legacyDrops.Add(dropped);
                    }
                    break;
                case SelectOp:int next=rd.ReadUInt16();ok=hand.Contains(next);if(ok)selected=next;break;
                case SearchOp:
                case RackSearchOp:
                    int searchRack=op==RackSearchOp?ReadBoosterRack(rd):-1;
                    int searchType=op==RackSearchOp?racks[searchRack].type:rd.ReadByte();
                    if(!ValidSearchTarget(searchType,searchRack))throw new InvalidDataException("Invalid search target.");
                    ReplayBooster(ref searchCredits,LegacySearchPrice);break;
                case MagnetOp:
                case RackMagnetOp:
                    int magnetType=BoosterVariant(op==RackMagnetOp?ReadBoosterRack(rd):-1);
                    int n=rd.ReadByte();var ids=new HashSet<int>();var ordered=new List<int>(n);
                    if(magnetType<0||n==0||hand.Count+n>capacity)throw new InvalidDataException("Invalid magnet transaction.");
                    for(int j=0;j<n;j++){int id=rd.ReadUInt16();if(!ValidId(id)||toys[id].state!=PandaDisplayState.Loose||toys[id].type!=magnetType||!ids.Add(id))throw new InvalidDataException("Invalid magnet inventory.");ordered.Add(id);}
                    ReplayBooster(ref magnetCredits,LegacyMagnetPrice);
                    foreach(int id in ordered)Collect(id);break;
                case GrantOp:ok=GrantSupply(rd.ReadString(),rd.ReadInt32(),rd.ReadString());break;
                case PoseOp:
                    RememberPlayer(ReadVector(rd),new Vector2(rd.ReadSingle(),rd.ReadSingle()));
                    if(movedRacks)checkLegacyPlayerPosition=true;
                    break;
                case RackRideOp:
                    int fare=rd.ReadInt32();
                    ok=fare>0 && cash>=fare;
                    if(ok)cash-=fare;
                    break;
                case BundleOp:ok=BuyBundle(rd.ReadString());break;
                default:throw new InvalidDataException("Unsupported floor transaction.");
            }
            if(!ok)throw new InvalidDataException("Floor save violates item ownership.");
        }
        // Older journals include uses paid for with cash after the last credit ran out.
        void ReplayBooster(ref int credits,int legacyPrice)
        {
            if(credits>0){credits--;return;}
            if(cash<legacyPrice)throw new InvalidDataException("Unfunded legacy booster transaction.");
            cash-=legacyPrice;
        }
        int ReadBoosterRack(BinaryReader reader)
        {
            // A placed toy keeps its ID even if a later floor revision remaps its rack.
            int id=reader.ReadUInt16();
            if(hand.Count!=0||!ValidId(id)||toys[id].state!=PandaDisplayState.Placed)throw new InvalidDataException("Invalid booster rack.");
            return toys[id].rack;
        }
        public void Dispose(){journal?.Dispose();}
    }
}
