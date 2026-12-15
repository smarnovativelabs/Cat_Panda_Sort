using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatPanda.Editor
{
    // This exercises the shipping domain and the imported shipping floor asset.
    // All journals are temporary and unrelated to the player's real save.
    public static class PandaAcceptance
    {
        const string LayoutPath = "Assets/CatPanda/Resources/CatPanda/Floor1.bytes";
        static readonly int[] ExpectedStock =
        {
            96,84,160,1008,480,96,840,90,64,64,96,840,128,
            128,128,120,40,120,1008,128,870,64,64,64,80
        };
        static readonly int[] ExpectedRackUses = {3,7,5,14,12,4,21,9,2,2,3,35,8,8,8,3,1,3,21,4,29,4,4,4,5};

        [MenuItem("Tools/Cat Panda/Verify floor, save and boosters")]
        public static void Run()
        {
            var layout=AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            Require(layout,"Floor 1 data not imported.");
            var bytes=layout.bytes;
            string folder=Path.Combine(Application.temporaryCachePath,"PandaQA-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string sortJournal=Path.Combine(folder,"sort.bin");
            string rewardJournal=Path.Combine(folder,"booster.bin");
            string storeJournal=Path.Combine(folder,"bundles.bin");
            try
            {
                CheckGroundPiles(bytes);
                CheckPickupSpace(bytes,Path.Combine(folder,"pickup-space.bin"));
                CheckPileDrop(bytes,Path.Combine(folder,"pile-drop.bin"));
                CheckBatchPlacement(bytes,Path.Combine(folder,"batch.bin"));
                CheckRackLimit(bytes,Path.Combine(folder,"rack-limit.bin"));
                CheckRackBoosters(bytes,Path.Combine(folder,"rack-boosters.bin"));
                CheckPriorFloorDrop(bytes,Path.Combine(folder,"old-floor-drop.bin"),0xcf);
                CheckPriorFloorDrop(bytes,Path.Combine(folder,"pre-mix-drop.bin"),0xef);
                SortAll(bytes,sortJournal,20261210);
                SortAll(bytes,null,161803);
                CheckBoosterRecovery(bytes,rewardJournal);
                CheckStore(bytes,storeJournal);
                PandaSnapshotAcceptance.Check(bytes,sortJournal,folder);
                Debug.Log("PANDA_ACCEPTANCE_PASS | Full sorts=2 | 6860 unique toys and rack slots | 219 vertical shelves and 25 quotas | completed-floor reload | truncated last transaction recovered | boosters require credits | three cash bundles, prorated slot cap and duplicate grants verified");
            }
            finally
            {
                if(File.Exists(sortJournal))File.Delete(sortJournal);
                if(File.Exists(rewardJournal))File.Delete(rewardJournal);
                if(File.Exists(storeJournal))File.Delete(storeJournal);
                if(Directory.GetFileSystemEntries(folder).Length==0)Directory.Delete(folder);
            }
        }
        internal static void RequireOneRecord(string path,long offset)
        {
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var reader=new BinaryReader(input))
            {
                input.Position=offset;
                // Each journal record has a two-byte length and four-byte checksum.
                int size=reader.ReadUInt16();
                Require(size>0 && input.Length==offset+6+size,"Expected one complete save record per Place press.");
            }
        }
        static void CheckBatchPlacement(byte[] layout,string path)
        {
            try
            {
                var ids=new List<int>();
                int other=-1;
                long before;
                using(var floor=new PandaFloor(layout,path))
                {
                    // Type 1 fills twelve slots. Leave two for an overflowing second press.
                    for(int id=0;id<floor.ToyCount;id++)
                    {
                        if(floor.ToyType(id)==1)ids.Add(id);
                        else other=id;
                    }
                    for(int i=0;i<10;i++)Require(floor.Pick(ids[i]),"Batch pickup failed.");
                    floor.CycleHeld();
                    before=new FileInfo(path).Length;
                    int shown=0;
                    int count=floor.PlaceMatching(floor.SelectedId,0,(id,complete,matches)=>{
                        Require(id==ids[shown==0?0:10-shown] && !complete && matches==10,"Wrong flight order.");
                        shown++;
                        Require(floor.PlacedCount==shown && floor.LastGoalBonus==(shown==10?2:0),"Wrong per-toy goal.");
                    });
                    Require(count==10 && shown==10 && floor.InventoryCount==0 && floor.SupplyBalance("Cash")==202,
                        "Ten-toy placement did not award the first-ten bonus exactly once.");
                    RequireOneRecord(path,before);
                }
                byte[] good=File.ReadAllBytes(path);
                // Interrupt the single transaction after most of the IDs reached disk.
                using(var file=File.OpenWrite(path))file.SetLength(good.Length-1);
                using(var floor=new PandaFloor(layout,path))
                    Require(new FileInfo(path).Length==before && floor.InventoryCount==10 && floor.SelectedId==ids[0] &&
                        floor.RackFilled(0)==0 && floor.PlacedCount==0 && floor.SupplyBalance("Cash")==200,
                        "A torn batch applied partial placement or cash.");
                File.WriteAllBytes(path,good);
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.PlacedCount==10 && floor.RackFilled(0)==10 && floor.InventoryCount==0 &&
                        floor.SupplyBalance("Cash")==202,"Batch did not survive reload.");
                    for(int i=0;i<10;i++)Require(floor.ItemRack(ids[i])==0,"Missing saved toy.");
                    Require(floor.Pick(ids[10]) && floor.Pick(ids[11]) && floor.Pick(ids[12]) && floor.Pick(other),
                        "Mixed inventory setup failed.");
                    before=new FileInfo(path).Length;
                    Require(floor.PlaceMatching(other,0)==0 && floor.PlaceMatching(ids[10],1)==0 &&
                        new FileInfo(path).Length==before,"Invalid placement wrote a record.");
                    Require(floor.PlaceMatching(ids[10],0)==2 && floor.RackFilled(0)==floor.RackSlots(0) &&
                        floor.SelectedId==other && floor.InventoryCount==2,"Overflow or selection lost.");
                    RequireOneRecord(path,before);
                }
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.PlacedCount==12 && floor.InventoryCount==2 && floor.SelectedId==other &&
                        floor.ItemRack(ids[10])==0 && floor.ItemRack(ids[12])==0 && floor.CanPlace(ids[11],1) &&
                        floor.SupplyBalance("Cash")==203,"Partial batch or rack completion bonus replay failed.");
                    before=new FileInfo(path).Length;
                    Require(floor.PlaceMatching(ids[11],1)==1 && floor.InventoryCount==1,"Single place regression.");
                    RequireOneRecord(path,before);
                    Require(floor.Pick(ids[13]) && floor.Pick(ids[14]),"Callback fixture failed.");
                    var interrupted=new InvalidOperationException("Interrupted placement animation");
                    try{floor.PlaceMatching(ids[14],1,(id,complete,matches)=>throw interrupted);}
                    catch(InvalidOperationException ex) when(ex==interrupted){}
                    Require(floor.RackFilled(1)==3 && floor.InventoryCount==1,"Animation failure interrupted a committed batch.");
                }
                using(var floor=new PandaFloor(layout,path))
                    Require(floor.RackFilled(1)==3 && floor.SelectedId==other && floor.PlacedCount==15,
                        "Live and restored placement results differ after animation failure.");
                Debug.Log("PANDA_BATCH_SAVE_PASS | 10 toys in one record, torn batch recovered, 2 free slots, mixed inventory, single place and rewards");
            }
            finally{if(File.Exists(path))File.Delete(path);}
        }
        static void CheckPickupSpace(byte[] layout,string path)
        {
            const int first=0,blocker=1;
            try
            {
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.Pick(first) && floor.CanReturnToPickup(first),"First pickup lost its floor space.");
                    Require(floor.Pick(blocker) && floor.Drop(blocker,floor.DisplayCenter(first),floor.DisplayRotation(first)),
                        "Cannot stage an occupied pickup spot.");
                    Require(!floor.CanReturnToPickup(first),"A different toy now occupies the pickup spot.");
                }
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(!floor.CanReturnToPickup(first) && floor.Pick(blocker),"Occupied pickup spot not restored.");
                    Require(floor.CanReturnToPickup(first) && floor.Drop(first,floor.DisplayCenter(first),floor.DisplayRotation(first)),
                        "Vacating the pickup spot should allow return.");
                    Require(floor.PlacedCount==0 && floor.InventoryCount==1,"Floor Drop changed rack progress.");
                }
                Debug.Log("PANDA_PICKUP_SPACE_PASS | occupied spot, journal reload, cleared spot, independent held items");
            }
            finally{if(File.Exists(path))File.Delete(path);}
        }
        static void CheckPileDrop(byte[] layout,string path)
        {
            const int support=0,child=1;
            Vector3 landing,settled;
            try
            {
                using(var floor=new PandaFloor(layout,path))
                {
                    // Stage both toys on clear floor so only this panda can support the child.
                    var baseCenter=new Vector3(-6f,floor.RestCenter(support).y,.5f);
                    landing=baseCenter+Vector3.up*(baseCenter.y+floor.RestCenter(child).y);
                    Require(floor.Pick(support) && floor.Drop(support,baseCenter,Quaternion.identity) &&
                        floor.Pick(child) && floor.Drop(child,landing,Quaternion.identity,support),"Could not stage a supported drop.");
                    Require(floor.PileSupport(child)==support && floor.SupportsPileToy(support),"Missing pile support.");
                }
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.PileSupport(child)==support && floor.DisplayCenter(child)==landing,"Dropped pile changed on reload.");
                    Require(floor.Pick(support),"Could not remove the underlying panda.");
                    settled=floor.DisplayCenter(child);
                    Require(floor.PileSupport(child)<0 && settled.y<landing.y &&
                        Mathf.Abs(settled.y-(landing.y-2*floor.DisplayCenter(support).y))<.001f,"Child did not settle on the floor.");
                }
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.DisplayCenter(child)==settled && floor.Pick(child) && floor.InventoryCount==2 &&
                        floor.PlacedCount==0,"Settled toy state or ownership changed on reload.");
                }
                Debug.Log("PANDA_PILE_DROP_PASS | supported release, save reload, removal of support, settled toy re-pick");
            }
            finally{if(File.Exists(path))File.Delete(path);}
        }
        static void CheckRackLimit(byte[] layout,string path)
        {
            int fourth=-1,fifth=-1,held=-1;
            try
            {
                using(var floor=new PandaFloor(layout,path))
                {
                    int type=Array.IndexOf(ExpectedRackUses,4);
                    var claimed=new HashSet<int>();
                    for(int id=0;id<floor.ToyCount;id++)
                    {
                        if(floor.ToyType(id)!=type)continue;
                        Require(floor.Pick(id),"Could not hold the quota test toy.");
                        if(fourth>=0){held=id;break;}
                        int rack=floor.ChooseRack(id,Vector3.zero);
                        if(claimed.Count==1 && floor.RackFilled(rack)==1)
                        {
                            int other=0;while(other==rack)other++;
                            Require(floor.Placement(id,other)==PandaPlacement.FinishRack,"Partial rack should be filled first.");
                        }
                        Require(floor.Place(id,rack,out _),"Could not fill an eligible rack.");
                        claimed.Add(rack);
                        if(claimed.Count==4)fourth=rack;
                    }
                    for(int r=0;r<floor.RackCount;r++)if(floor.RackType(r)<0){fifth=r;break;}
                    Require(held>=0&&fifth>=0&&floor.RackFilled(fourth)==1,"Four-rack case missing.");
                }
                using(var restored=new PandaFloor(layout,path))
                {
                    int placed=restored.PlacedCount;
                    Require(restored.Placement(held,fifth)==PandaPlacement.Limit && !restored.Place(held,fifth,out _) &&
                        restored.SelectedId==held && restored.RackType(fifth)==-1 && restored.PlacedCount==placed,"Fifth rack changed the saved stock.");
                    Require(restored.ChooseRack(held,restored.RackBase(fifth))==fourth && restored.Place(held,fourth,out _),"Guide or placement lost the last legal rack.");
                }
                Debug.Log("PANDA_RACK_LIMIT_PASS | four claimed, fifth rejected after reload, held toy placed on fourth");
            }
            finally {if(File.Exists(path))File.Delete(path);}
        }
        static void CheckPriorFloorDrop(byte[] layout,string path,byte historyMask)
        {
            try
            {
                Vector3 home;
                using(var f=new PandaFloor(layout,path))
                {
                    home=f.RestCenter(0);
                    var occupied=f.RestCenter(1);
                    Require(f.Pick(0)&&f.Drop(0,occupied,Quaternion.identity),"Failed to author the drop fixture.");
                }
                // Retain the flags of the historical layout, with a now-occupied destination.
                var old=File.ReadAllBytes(path);
                for(int start=4;start<old.Length;)
                {
                    int size=BitConverter.ToUInt16(old,start),payload=start+6;
                    old[payload]&=historyMask;
                    uint sum=2166136261;
                    for(int k=0;k<size;k++)sum=unchecked((sum^old[payload+k])*16777619);
                    Array.Copy(BitConverter.GetBytes(sum),0,old,start+2,4);
                    start=payload+size;
                }
                File.WriteAllBytes(path,old);
                using(var f=new PandaFloor(layout,path))
                {
                    Require((f.DisplayCenter(0)-home).sqrMagnitude<.000001f,"Old loose drop intersected the new spill.");
                    Require(f.Pick(0),"Migrated toy became unreachable.");
                }
                using(var f=new PandaFloor(layout,path))
                    Require(f.SelectedId==0&&f.InventoryCount==1,"Spill migration was not stable on the second load.");
                Debug.Log("PANDA_SPILL_SAVE_PASS | prior flat-floor drop reconciled; pickup survived the second load");
            }
            finally{if(File.Exists(path))File.Delete(path);}
        }
        static void CheckGroundPiles(byte[] bytes)
        {
            using(var rd=new BinaryReader(new MemoryStream(bytes)))
            using(var floor=new PandaFloor(bytes))
            {
                rd.ReadBytes(4);
                var size=new Vector3[rd.ReadInt32()];
                int racks=rd.ReadInt32(),count=rd.ReadInt32();
                for(int t=0;t<size.Length;t++)
                {
                    rd.ReadBytes(rd.ReadByte());
                    size[t]=new Vector3(rd.ReadSingle(),rd.ReadSingle(),rd.ReadSingle())*1.5f;
                    for(int p=0;p<3;p++){rd.ReadUInt16();int slots=rd.ReadUInt16();rd.BaseStream.Seek(slots*16,SeekOrigin.Current);}
                }
                rd.BaseStream.Seek(racks*13,SeekOrigin.Current);
                var supports=new HashSet<int>();
                var art=PandaArt.Load();
                var vertices=new Vector3[art.toys.Length][];
                for(int t=0;t<vertices.Length;t++)vertices[t]=PandaPilePoseBaker.MeshPoints(art.toys[t]);
                int inFrontOfPlayer=0,sideCount=0,leanCount=0,firstLeaner=-1;
                for(int i=0;i<count;i++)
                {
                    int type=rd.ReadByte(),col=rd.ReadUInt16();rd.BaseStream.Seek(12,SeekOrigin.Current);
                    Require(type==floor.ToyType(i),"Ground pile variant mismatch.");
                    Require(supports.Add(col),"Two starting toys share a vertical support.");
                    var center=floor.DisplayCenter(i);
                    var rotation=floor.DisplayRotation(i);
                    float upright=(rotation*Vector3.up).y;
                    if(upright>.995f)
                        Require(Mathf.Abs(center.y-size[type].y*.5f)<.001f,"Upright toy does not rest on the floor: "+i);
                    else
                    {
                        var cloud=vertices[type];float bottom=float.MaxValue,highest=float.MinValue;
                        foreach(var v in cloud)
                        {
                            float y=(center+rotation*v).y;bottom=Mathf.Min(bottom,y);highest=Mathf.Max(highest,y);
                        }
                        Require(Mathf.Abs(bottom)<.0006f&&highest<1f,"Tipped toy has an invalid floor contact or height: "+i);
                        int support=floor.PileSupport(i);
                        if(support<0){Require(upright<.58f,"Side-rest pose is too upright.");sideCount++;}
                        else
                        {
                            Require(floor.PileSupport(support)<0&&upright>.20f&&upright<.90f,"Invalid lean orientation or support.");
                            var other=vertices[floor.ToyType(support)];var adjacent=floor.DisplayCenter(support);
                            var otherRot=floor.DisplayRotation(support);float gap2=float.MaxValue;
                            foreach(var v in cloud)
                            {
                                var point=center+rotation*v;
                                if(point.y<highest*.36f)continue;
                                foreach(var w in other)gap2=Mathf.Min(gap2,(point-(adjacent+otherRot*w)).sqrMagnitude);
                            }
                            Require(gap2<.011f*.011f,"Leaning toy misses its neighbor: "+i);
                            if(firstLeaner<0)firstLeaner=i;leanCount++;
                        }
                    }
                    var delta=center-PandaFloor.Spawn;
                    if(delta.z>.35f && delta.z<3.5f && Mathf.Abs(delta.x)<1.25f)inFrontOfPlayer++;
                }
                Require(inFrontOfPlayer>=3,"Starting view needs a cluster of reachable toys.");
                CheckGroundMix(floor);
                Require(sideCount>=1600&&sideCount<=3200&&leanCount>=35&&leanCount<=150,"Check the mix of side-resting, leaning and upright toys.");
                int partner=floor.PileSupport(firstLeaner);bool notified=false;
                floor.ToyChanged+=id=>{if(id==firstLeaner)notified=true;};
                Require(floor.Pick(partner)&&notified&&floor.DisplayCenter(firstLeaner)==floor.RestCenter(firstLeaner)
                    &&floor.DisplayRotation(firstLeaner)==floor.RestRotation(firstLeaner),"Picking a support must settle its neighbor.");
                Debug.Log($"PANDA_GROUND_POSES sides={sideCount} leans={leanCount} ground/contact/settle verified");
            }
        }
        static void CheckGroundMix(PandaFloor floor)
        {
            const float radius=PandaPilePoseBaker.GroundPairRadius;
            var families=new string[floor.VariantCount];
            for(int t=0;t<families.Length;t++)families[t]=PandaPilePoseBaker.GroundFamily(floor.DisplayName(t));
            var grid=new Dictionary<(string family,int x,int z),List<int>>();
            var paired=new HashSet<int>();
            for(int i=0;i<floor.ToyCount;i++)
            {
                var p=floor.DisplayCenter(i);
                string family=families[floor.ToyType(i)];
                int x=Mathf.FloorToInt(p.x/radius),z=Mathf.FloorToInt(p.z/radius);
                for(int u=x-1;u<=x+1;u++)for(int v=z-1;v<=z+1;v++)
                {
                    if(!grid.TryGetValue((family,u,v),out var neighbors))continue;
                    foreach(int j in neighbors)
                    {
                        var delta=p-floor.DisplayCenter(j);delta.y=0;
                        if(delta.sqrMagnitude>=radius*radius)continue;
                        Require(paired.Add(i)&&paired.Add(j),"Ground toys form a same-family chain near toy "+i);
                    }
                }
                if(!grid.TryGetValue((family,x,z),out var cell))grid[(family,x,z)]=cell=new List<int>();
                cell.Add(i);
            }
            Debug.Log($"PANDA_GROUND_MIX_PASS | {floor.ToyCount} toy positions, {paired.Count/2} pairs, no same-family triples within {radius} m");
        }
        static void SortAll(byte[] layout,string journal,int seed)
        {
            var rng=new System.Random(seed);
            int[] assignedRacks=new int[6860];
            using(var floor=new PandaFloor(layout,journal))
            {
                Require(floor.ToyCount==6860 && floor.RackCount==219,"Unexpected stock/fixture count.");
                var count=new int[25];var ids=new int[floor.ToyCount];var choices=new List<int>(floor.RackCount);
                for(int id=0;id<ids.Length;id++)
                {
                    count[floor.ToyType(id)]++;ids[id]=id;
                    Require(floor.ToyState(id)==PandaDisplayState.Loose && floor.ItemRack(id)==-1,"Invalid starting owner.");
                }
                for(int t=0;t<count.Length;t++)Require(count[t]==ExpectedStock[t],"Unexpected initial stock: "+t);
                for(int i=ids.Length-1;i>0;i--)
                {
                    int j=rng.Next(i+1);int tmp=ids[i];ids[i]=ids[j];ids[j]=tmp;
                }
                var positions=new HashSet<Vector3>();
                var lastSlot=new Vector3[floor.RackCount];
                var decks=new (float bottom,float top)[]{(1.2912f,1.7193f),(.9493f,1.2554f),(.5876f,.9136f),(.2410f,.5518f)};
                var deckCounts=new int[floor.RackCount,decks.Length];
                var rowStart=new float[floor.RackCount];
                var art=PandaArt.Load();
                int completions=0;
                foreach(int id in ids)
                {
                    Require(floor.Pick(id) && !floor.Pick(id),"Pickup ownership failure at "+id);
                    choices.Clear();
                    for(int r=0;r<floor.RackCount;r++)if(floor.CanPlace(id,r))choices.Add(r);
                    Require(choices.Count>0,"Stranded variant "+floor.ToyType(id));
                    int selected=choices[rng.Next(choices.Count)];
                    int wrong=(selected+1)%floor.RackCount;
                    if(!floor.CanPlace(id,wrong))Require(!floor.Place(id,wrong,out _) && floor.SelectedId==id,"Invalid rack consumed held toy.");
                    Require(floor.Place(id,selected,out bool done) && floor.ItemRack(id)==selected,"Valid place failed.");
                    Require(floor.RackType(selected)==floor.ToyType(id),"Mixed rack.");
                    var rotation=floor.RackRotation(selected);
                    var slot=Quaternion.Inverse(rotation)*(floor.DisplayCenter(id)-floor.RackBase(selected));
                    var size=art.toys[floor.ToyType(id)].size*floor.RackScale(id,selected);
                    int deck=Array.FindIndex(decks,d=>Mathf.Abs(slot.y-size.y/2-d.bottom)<.0002f && slot.y+size.y/2<d.top);
                    Require(deck>=0,"Toy floats or clips a shelf board: "+id);
                    deckCounts[selected,deck]++;
                    Require(Quaternion.Angle(rotation,floor.DisplayRotation(id))<.01f &&
                        Mathf.Abs(slot.x-.00355f)+size.x/2<=1.3695f/2 && Mathf.Abs(slot.z-.03375f)+size.z/2<=.4915f/2,
                        "Toy does not face forward inside its shelf.");
                    if(floor.RackFilled(selected)==1)rowStart[selected]=slot.x;
                    else
                    {
                        var prev=lastSlot[selected];
                        bool sameDeck=Mathf.Abs(slot.y-prev.y)<.0001f;
                        bool sameRow=Mathf.Abs(slot.z-prev.z)<.0001f;
                        Require(slot.y<prev.y-.0001f || sameDeck &&
                            (slot.z>prev.z+.0001f || sameRow && slot.x<prev.x-.0001f),"Shelf fill order changed.");
                        if(!sameDeck || !sameRow)
                        {
                            Require(Mathf.Abs((rowStart[selected]+prev.x)/2-.00355f)<.0001f,"Off-centre shelf row.");
                            rowStart[selected]=slot.x;
                        }
                    }
                    lastSlot[selected]=slot;
                    Require(positions.Add(floor.DisplayCenter(id)),"Duplicate logical display position.");
                    assignedRacks[id]=selected;
                    if(done)completions++;
                }
                Require(completions==floor.RackCount && floor.PlacedCount==6860 && floor.InventoryCount==0,"Floor completion mismatch.");
                Require(floor.SupplyBalance("Cash")==989,"Short goals, rack or milestone payouts differ from the full-floor budget.");
                var used=new int[25];
                for(int r=0;r<floor.RackCount;r++)
                {
                    int type=floor.RackType(r);
                    Require(floor.IsTallShelf(r)&&!floor.IsIslandBin(r),"Horizontal fixture "+r);
                    Require(floor.RackFilled(r)==floor.RackSlots(r) && floor.RackSlots(r)==ExpectedStock[type]/ExpectedRackUses[type],
                        "Unfinished shelf or incorrect capacity "+r);
                    Require(Mathf.Abs((rowStart[r]+lastSlot[r].x)/2-.00355f)<.0001f,"Off-centre final shelf row.");
                    for(int deck=0;deck<decks.Length;deck++)
                        Require(Mathf.Abs(deckCounts[r,deck]-floor.RackSlots(r)/4f)<1f,"Uneven or skipped deck on rack "+r);
                    used[type]++;
                }
                for(int t=0;t<count.Length;t++)Require(used[t]==ExpectedRackUses[t],"Shelf quota mismatch: "+t);
            }
            if(journal==null)return;
            using(var restored=new PandaFloor(layout,journal))
            {
                Require(restored.Restored && restored.PlacedCount==6860,"Completed floor not restored.");
                Require(restored.SupplyBalance("Cash")==989,"Replaying placement bonuses changed the wallet.");
                for(int id=0;id<6860;id++)
                    Require(restored.ToyState(id)==PandaDisplayState.Placed && restored.ItemRack(id)==assignedRacks[id],"Restored owner mismatch "+id);
            }
        }
        static void CheckRackBoosters(byte[] layout,string path)
        {
            var hits=new List<PandaMagnetPickup>();
            int rack,cash,selected;
            try
            {
                using(var floor=new PandaFloor(layout,path))
                {
                    int type=floor.ToyType(0);
                    Require(floor.Pick(0),"Missing rack test toy.");
                    Require(!floor.UseSearch(type) && !floor.UseMagnet(type,hits) && hits.Count==0 &&
                        floor.InventoryCount==1 && floor.SupplyBalance("Cash")==200,"Empty booster used on a held toy.");
                    rack=floor.ChooseRack(0,Vector3.zero);
                    Require(floor.Place(0,rack,out _),"Could not stock the booster rack.");
                    long before=new FileInfo(path).Length;
                    Require(floor.BoosterVariant(rack)==type && !floor.UseSearch(type,rack) && !floor.UseMagnet(type,hits,rack) &&
                        hits.Count==0 && floor.InventoryCount==0 && floor.SupplyBalance("Cash")==200 &&
                        new FileInfo(path).Length==before,"Empty booster changed the wallet, hand or journal on a stocked rack.");
                    Require(floor.GrantSupply("Search",1,"rack-search") && floor.GrantSupply("Magnet",1,"rack-magnet"),
                        "Could not refill boosters.");
                    int empty=rack==0?1:0;
                    Require(floor.BoosterVariant(-1)==-1 && floor.BoosterVariant(empty)==-1 &&
                        !floor.UseSearch(type,empty) && !floor.UseMagnet(type,hits,empty),"Empty rack accepted a booster.");
                    int otherType=(type+1)%ExpectedStock.Length;
                    int other=floor.NearestLoose(otherType,Vector3.zero);
                    Require(floor.Pick(other) && floor.BoosterVariant(rack)==otherType &&
                        !floor.UseSearch(type,rack) && !floor.UseMagnet(type,hits,rack),"Rack overrode the held toy.");
                    Require(floor.Place(other,floor.ChooseRack(other,Vector3.zero),out _),"Could not empty the hand.");
                    cash=floor.SupplyBalance("Cash");
                    Require(cash==200 && floor.BoosterVariant(rack)==type && floor.UseSearch(type,rack),
                        "Invalid attempts charged cash or rack search failed.");
                    Require(floor.UseMagnet(type,hits,rack) && hits.Count==floor.InventoryCapacity,
                        "Rack magnet did not use the available slots.");
                    foreach(var hit in hits)Require(hit.id!=0 && floor.ToyType(hit.id)==type,"Rack magnet collected the wrong toy.");
                    selected=floor.SelectedId;
                    Require(floor.SupplyBalance("Cash")==cash && floor.SupplyBalance("Search")==0 &&
                        floor.SupplyBalance("Magnet")==0,"Rack boosters did not spend exactly one credit each.");
                }
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.InventoryCount==hits.Count && floor.SelectedId==selected && floor.ItemRack(0)==rack &&
                        floor.RackFilled(rack)==1 && floor.SupplyBalance("Cash")==cash &&
                        floor.SupplyBalance("Search")==0 && floor.SupplyBalance("Magnet")==0,
                        "Rack booster state changed on reload.");
                    foreach(var hit in hits)Require(floor.ToyState(hit.id)==PandaDisplayState.Carried,"Rack magnet pickup lost on reload.");
                }
                Debug.Log("PANDA_RACK_BOOSTERS_PASS | held priority, empty rack, zero credits, refill and save replay");
            }
            finally {if(File.Exists(path))File.Delete(path);}
        }
        static void CheckBoosterRecovery(byte[] layout,string path)
        {
            var pickups=new List<PandaMagnetPickup>();var expected=new HashSet<int>();int selected;
            Vector3 restoredDrop=new Vector3(-6.4f,.31f,32.4f);
            Vector3 restoredPlayer=new Vector3(-6.8f,.04f,30.8f);
            const string tx="test-reward-transaction";
            using(var floor=new PandaFloor(layout,path))
            {
                Require(!floor.UseMagnet(0,pickups) && floor.SupplyBalance("Cash")==200,"No-selection magnet charged.");
                Require(floor.GrantSupply("Magnet",1,tx) && floor.GrantSupply("Magnet",1,tx) && floor.SupplyBalance("Magnet")==1,"Reward duplicated.");
                Require(floor.GrantSupply("Slot",1,"slot-receipt") && floor.InventoryCapacity==11,"Slot receipt not applied.");
                Require(floor.Pick(0),"First pick failed.");
                int t=floor.ToyType(0);expected.Add(0);
                Require(floor.GrantSupply("Search",1,"test-search") && floor.UseSearch(t) && !floor.UseSearch(t) &&
                    floor.SupplyBalance("Cash")==200,"Search did not stop at zero credits.");
                Require(floor.UseMagnet(t,pickups) && pickups.Count==10,"Magnet could not fill free inventory.");
                foreach(var hit in pickups)Require(expected.Add(hit.id) && floor.ToyType(hit.id)==t,"Invalid magnet IDs.");
                Require(!floor.UseMagnet(t,pickups) && floor.SupplyBalance("Magnet")==0 && floor.SupplyBalance("Cash")==200,"Full magnet charged twice.");
                floor.CycleHeld();selected=floor.SelectedId;
                Require(floor.Drop(selected,restoredDrop,Quaternion.Euler(0,40,0)),"Drop failed.");
                expected.Remove(selected);
                floor.RememberPlayer(restoredPlayer,new Vector2(22,8));
            }
            long expectedLength=new FileInfo(path).Length;
            // Simulate sudden process death partway through the next record header.
            using(var tail=new FileStream(path,FileMode.Append,FileAccess.Write))tail.Write(new byte[]{5,0,4},0,3);
            using(var floor=new PandaFloor(layout,path))
            {
                Require(new FileInfo(path).Length==expectedLength,"Journal tail was not recovered.");
                Require(floor.Restored && floor.InventoryCount==10 && floor.InventoryCapacity==11,"Restored hand mismatch.");
                foreach(int id in expected)Require(floor.ToyState(id)==PandaDisplayState.Carried,"Restored magnet ownership mismatch.");
                Require(floor.ToyState(selected)==PandaDisplayState.Loose && floor.DisplayCenter(selected)==restoredDrop,"Dropped toy not restored.");
                Require(floor.PlayerPosition==restoredPlayer && floor.PlayerLook==new Vector2(22,8),"Player pose not restored.");
                Require(floor.GrantSupply("Magnet",1,tx) && floor.SupplyBalance("Magnet")==0,"Replayed receipt granted twice.");
                Require(floor.SupplyBalance("Cash")==200 && floor.Pick(selected),"Recovered journal could not append.");
            }
            using(var floor=new PandaFloor(layout,path))Require(floor.InventoryCount==11,"Post-recovery action lost.");
        }
        static void CheckStore(byte[] layout,string path)
        {
            using(var floor=new PandaFloor(layout,path))
            {
                Require(floor.BuyBundle("Search") && floor.SupplyBalance("Search")==5 && floor.SupplyBalance("Cash")==170,"Search bundle mismatch.");
                Require(floor.BuyBundle("Magnet") && floor.SupplyBalance("Magnet")==3 && floor.SupplyBalance("Cash")==80,"Magnet bundle mismatch.");
                Require(!floor.BuyBundle("Slot") && floor.InventoryCapacity==10 && floor.SupplyBalance("Cash")==80,"Unaffordable bundle changed balances.");
                Require(floor.GrantSupply("Cash",270,"qa-cash"),"Cash grant failed.");
                Require(floor.BuyBundle("Slot") && floor.InventoryCapacity==14 && floor.SupplyBalance("Cash")==200,"Slot bundle mismatch.");
                Require(floor.GrantSupply("Slot",44,"qa-slots"),"Could not approach capacity cap.");
                Require(floor.BuyBundle("Slot") && floor.InventoryCapacity==60 && floor.SupplyBalance("Cash")==125,"Partial slot bundle mismatch.");
                Require(!floor.BuyBundle("Slot") && floor.SupplyBalance("Cash")==125,"Over-capacity bundle charged.");
            }
            using(var floor=new PandaFloor(layout,path))
            {
                Require(floor.InventoryCapacity==60 && floor.SupplyBalance("Cash")==125,"Cash or capacity lost on bundle replay.");
                Require(floor.SupplyBalance("Search")==5 && floor.SupplyBalance("Magnet")==3,"Bundle credits lost on replay.");
            }
        }
        static void Require(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException(message);
        }
    }
}
