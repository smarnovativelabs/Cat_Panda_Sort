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
            81,80,156,960,480,81,840,90,64,64,81,832,120,
            120,120,108,40,108,969,108,864,54,54,54,72
        };
        static readonly int[][] ExpectedRackUses =
        {
            new[]{0,1,0},new[]{1,0,0},new[]{0,0,3},new[]{3,0,3},new[]{3,0,0},
            new[]{0,1,0},new[]{5,0,0},new[]{1,0,0},new[]{0,0,2},new[]{0,0,2},
            new[]{0,1,0},new[]{4,0,0},new[]{1,0,0},new[]{1,0,0},new[]{1,0,0},
            new[]{1,0,0},new[]{0,0,1},new[]{0,1,0},new[]{3,1,3},new[]{0,0,3},
            new[]{4,0,0},new[]{0,1,0},new[]{0,1,0},new[]{0,1,0},new[]{1,0,0}
        };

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
                CheckRackLimit(bytes,Path.Combine(folder,"rack-limit.bin"));
                CheckRackBoosters(bytes,Path.Combine(folder,"rack-boosters.bin"));
                CheckPriorFloorDrop(bytes,Path.Combine(folder,"old-floor-drop.bin"));
                SortAll(bytes,sortJournal,20261210);
                SortAll(bytes,null,161803);
                CheckBoosterRecovery(bytes,rewardJournal);
                CheckStore(bytes,storeJournal);
                Debug.Log("PANDA_ACCEPTANCE_PASS | Full sorts=2 | 6600 unique toys and rack slots | 54 fixtures and 25 quotas | completed-floor reload | truncated last transaction recovered | search 6/magnet 30 | three cash bundles, prorated slot cap and duplicate grants verified");
            }
            finally
            {
                if(File.Exists(sortJournal))File.Delete(sortJournal);
                if(File.Exists(rewardJournal))File.Delete(rewardJournal);
                if(File.Exists(storeJournal))File.Delete(storeJournal);
                if(Directory.GetFileSystemEntries(folder).Length==0)Directory.Delete(folder);
            }
        }
        static void CheckRackLimit(byte[] layout,string path)
        {
            int fourth=-1,fifth=-1,held=-1;
            try
            {
                using(var floor=new PandaFloor(layout,path))
                {
                    int type=Array.FindIndex(ExpectedRackUses,q=>q[0]==4 && q[1]==0 && q[2]==0);
                    var claimed=new HashSet<int>();
                    for(int id=0;id<floor.ToyCount;id++)
                    {
                        if(floor.ToyType(id)!=type)continue;
                        Require(floor.Pick(id),"Could not hold the quota test toy.");
                        if(fourth>=0){held=id;break;}
                        int rack=floor.ChooseRack(id,Vector3.zero);
                        if(claimed.Count==1 && floor.RackFilled(rack)==1)
                        {
                            int other=0;while(other==rack||floor.IsTallShelf(other)||floor.IsIslandBin(other))other++;
                            Require(floor.Placement(id,other)==PandaPlacement.FinishRack,"Partial rack should be filled first.");
                        }
                        Require(floor.Place(id,rack,out _),"Could not fill an eligible rack.");
                        claimed.Add(rack);
                        if(claimed.Count==4)fourth=rack;
                    }
                    for(int r=0;r<floor.RackCount;r++)if(!floor.IsTallShelf(r)&&!floor.IsIslandBin(r)&&floor.RackType(r)<0){fifth=r;break;}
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
        static void CheckPriorFloorDrop(byte[] layout,string path)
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
                // Exercise the previous flat-floor format with a now-occupied destination.
                var old=File.ReadAllBytes(path);
                for(int start=4;start<old.Length;)
                {
                    int size=BitConverter.ToUInt16(old,start),payload=start+6;
                    old[payload]&=0xdf;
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
                Require(sideCount>=1600&&sideCount<=3200&&leanCount>=35&&leanCount<=150,"Check the mix of side-resting, leaning and upright toys.");
                int partner=floor.PileSupport(firstLeaner);bool notified=false;
                floor.ToyChanged+=id=>{if(id==firstLeaner)notified=true;};
                Require(floor.Pick(partner)&&notified&&floor.DisplayCenter(firstLeaner)==floor.RestCenter(firstLeaner)
                    &&floor.DisplayRotation(firstLeaner)==floor.RestRotation(firstLeaner),"Picking a support must settle its neighbor.");
                Debug.Log($"PANDA_GROUND_POSES sides={sideCount} leans={leanCount} ground/contact/settle verified");
            }
        }
        static void SortAll(byte[] layout,string journal,int seed)
        {
            var rng=new System.Random(seed);
            int[] assignedRacks=new int[6600];
            using(var floor=new PandaFloor(layout,journal))
            {
                Require(floor.ToyCount==6600 && floor.RackCount==54,"Unexpected stock/fixture count.");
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
                    Require(positions.Add(floor.DisplayCenter(id)),"Duplicate logical display position.");
                    assignedRacks[id]=selected;
                    if(done)completions++;
                }
                Require(completions==floor.RackCount && floor.PlacedCount==6600 && floor.InventoryCount==0,"Floor completion mismatch.");
                Require(floor.SupplyBalance("Cash")==802,"Short goals, rack or milestone payouts differ from the full-floor budget.");
                var used=new int[25,3];var totals=new int[3];var fixtures=new int[3];
                for(int r=0;r<floor.RackCount;r++)
                {
                    // Island pairs are the final eight fixtures in the approved Floor 1 bake.
                    int profile=floor.IsTallShelf(r)?2:r>=floor.RackCount-8?1:0;
                    Require(floor.RackFilled(r)==floor.RackSlots(r) && floor.RackSlots(r)>0,"Unfinished rack "+r);
                    used[floor.RackType(r),profile]++;totals[profile]+=floor.RackFilled(r);fixtures[profile]++;
                }
                for(int t=0;t<count.Length;t++)
                    for(int p=0;p<3;p++)Require(used[t,p]==ExpectedRackUses[t][p],"Profile quota mismatch: "+t+"/"+p);
                Require(totals[0]==5190 && totals[1]==654 && totals[2]==756,"Wrong slot totals.");
                Require(fixtures[0]==29 && fixtures[1]==8 && fixtures[2]==17,"Wrong fixture profile counts.");
            }
            if(journal==null)return;
            using(var restored=new PandaFloor(layout,journal))
            {
                Require(restored.Restored && restored.PlacedCount==6600,"Completed floor not restored.");
                Require(restored.SupplyBalance("Cash")==802,"Replaying placement bonuses changed the wallet.");
                for(int id=0;id<6600;id++)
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
                    Require(floor.BoosterVariant(-1)==-1 && floor.BoosterVariant(0)==-1 &&
                        !floor.UseSearch(type,0) && !floor.UseMagnet(type,hits,0),"Empty rack accepted a booster.");
                    Require(floor.Pick(0),"Missing rack test toy.");
                    rack=floor.ChooseRack(0,Vector3.zero);
                    Require(floor.Place(0,rack,out _),"Could not stock the booster rack.");
                    int otherType=(type+1)%ExpectedStock.Length;
                    int other=floor.NearestLoose(otherType,Vector3.zero);
                    Require(floor.Pick(other) && floor.BoosterVariant(rack)==otherType &&
                        !floor.UseSearch(type,rack) && !floor.UseMagnet(type,hits,rack),"Rack overrode the held toy.");
                    Require(floor.Place(other,floor.ChooseRack(other,Vector3.zero),out _),"Could not empty the hand.");
                    cash=floor.SupplyBalance("Cash");
                    Require(cash==200 && floor.BoosterVariant(rack)==type && floor.UseSearch(type,rack),
                        "Invalid attempts charged cash or rack search failed.");
                    Require(floor.GrantSupply("Magnet",1,"rack-test-credit") && floor.UseMagnet(type,hits,rack) &&
                        hits.Count==floor.InventoryCapacity,"Rack magnet did not use the available slots.");
                    foreach(var hit in hits)Require(hit.id!=0 && floor.ToyType(hit.id)==type,"Rack magnet collected the wrong toy.");
                    cash-=PandaFloor.SearchPrice;
                    selected=floor.SelectedId;
                    Require(floor.SupplyBalance("Cash")==cash && floor.SupplyBalance("Magnet")==0,"Rack boosters charged twice.");
                }
                using(var floor=new PandaFloor(layout,path))
                {
                    Require(floor.InventoryCount==hits.Count && floor.SelectedId==selected && floor.ItemRack(0)==rack &&
                        floor.RackFilled(rack)==1 && floor.SupplyBalance("Cash")==cash && floor.SupplyBalance("Magnet")==0,
                        "Rack booster state changed on reload.");
                    foreach(var hit in hits)Require(floor.ToyState(hit.id)==PandaDisplayState.Carried,"Rack magnet pickup lost on reload.");
                }
                Debug.Log("PANDA_RACK_BOOSTERS_PASS | held priority, empty rack, search cash, magnet credit and save replay");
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
                Require(floor.UseSearch(t) && floor.SupplyBalance("Cash")==194,"Search debit failed.");
                Require(floor.UseMagnet(t,pickups) && pickups.Count==10,"Magnet could not fill free inventory.");
                foreach(var hit in pickups)Require(expected.Add(hit.id) && floor.ToyType(hit.id)==t,"Invalid magnet IDs.");
                Require(!floor.UseMagnet(t,pickups) && floor.SupplyBalance("Magnet")==0 && floor.SupplyBalance("Cash")==194,"Full magnet charged twice.");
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
                Require(floor.SupplyBalance("Cash")==194 && floor.Pick(selected),"Recovered journal could not append.");
            }
            using(var floor=new PandaFloor(layout,path))Require(floor.InventoryCount==11,"Post-recovery action lost.");
        }
        static void CheckStore(byte[] layout,string path)
        {
            using(var floor=new PandaFloor(layout,path))
            {
                Require(floor.Pick(0) && floor.UseMagnet(floor.ToyType(0),new List<PandaMagnetPickup>()),"Cash magnet failed.");
                Require(floor.SupplyBalance("Cash")==170,"Incorrect cash magnet price.");
                Require(floor.BuyBundle("Search") && floor.SupplyBalance("Search")==5 && floor.SupplyBalance("Cash")==140,"Search bundle mismatch.");
                Require(floor.BuyBundle("Magnet") && floor.SupplyBalance("Magnet")==3 && floor.SupplyBalance("Cash")==50,"Magnet bundle mismatch.");
                Require(!floor.BuyBundle("Slot") && floor.InventoryCapacity==10 && floor.SupplyBalance("Cash")==50,"Unaffordable bundle changed balances.");
                Require(floor.GrantSupply("Cash",300,"qa-cash"),"Cash grant failed.");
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
