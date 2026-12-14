using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace CatPanda.Editor
{
    // Called by Verify floor, save and boosters, using only the suite's temporary files.
    static class PandaSnapshotAcceptance
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException(message);
        }

        internal static void Check(byte[] layout,string sorted,string folder)
        {
            string path=Path.Combine(folder,"checkpoint.bin");
            try
            {
                // Reuse the actual completed legacy journal before testing a partial floor.
                File.Copy(sorted,path);
                using(var floor=new PandaFloor(layout,path))
                {
                    Check(!floor.CompactIfNeeded(),"Reopening an unmodified legacy save rewrote it.");
                    floor.RememberPlayer(PandaFloor.Spawn,new Vector2(30,10));
                    Check(floor.CompactIfNeeded(),"Full-floor checkpoint failed.");
                }
                Compare(layout,path);
                Check(new FileInfo(path).Length<new FileInfo(sorted).Length,"Full-floor history did not shrink.");
                ClearFiles(path);
                CheckMixedFloor(layout,path);
                CheckRecovery(layout,path);
                ClearFiles(path);
                CheckFailedWrite(layout,path);
                Debug.Log("PANDA_SNAPSHOT_PASS | full and partial floors, receipts, pile, inventory, two rotations, backup, torn writes");
            }
            finally{ClearFiles(path);}
        }
        static void ClearFiles(string path)
        {
            foreach(string suffix in new[]{"",".tmp",".bak",".restore",".damaged"})
                if(File.Exists(path+suffix))File.Delete(path+suffix);
        }
        static byte[] ReadActive(string path)
        {
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var reader=new BinaryReader(input))return reader.ReadBytes((int)input.Length);
        }
        static void Compare(byte[] layout,string path)
        {
            using(var old=new PandaFloor(layout,path+".bak"))
            using(var current=new PandaFloor(layout,path))
            {
                Check(current.Restored && current.InventoryCount==old.InventoryCount &&
                    current.InventoryCapacity==old.InventoryCapacity && current.SelectedId==old.SelectedId &&
                    current.PlacedCount==old.PlacedCount && current.PlayerPosition==old.PlayerPosition &&
                    current.PlayerLook==old.PlayerLook,"Checkpoint ownership or player pose mismatch.");
                foreach(string kind in new[]{"Cash","Search","Magnet","Slot"})
                    Check(current.SupplyBalance(kind)==old.SupplyBalance(kind),"Checkpoint balance mismatch "+kind);
                for(int i=0;i<old.ToyCount;i++)
                    Check(current.ToyState(i)==old.ToyState(i) && current.ItemRack(i)==old.ItemRack(i) &&
                        current.DisplayCenter(i)==old.DisplayCenter(i) &&
                        Quaternion.Angle(current.DisplayRotation(i),old.DisplayRotation(i))<.1f &&
                        current.PileSupport(i)==old.PileSupport(i) && current.CanReturnToPickup(i)==old.CanReturnToPickup(i),
                        "Checkpoint changed toy "+i);
                for(int i=0;i<old.RackCount;i++)
                    Check(current.RackType(i)==old.RackType(i) && current.RackFilled(i)==old.RackFilled(i) &&
                        current.RackStockTop(i)==old.RackStockTop(i) && current.Placement(current.SelectedId,i)==old.Placement(old.SelectedId,i),
                        "Checkpoint changed rack "+i);
            }
        }
        static void CheckMixedFloor(byte[] layout,string path)
        {
            const string receipt="checkpoint-test";
            using(var floor=new PandaFloor(layout,path))
            {
                Check(floor.GrantSupply("Cash",300,receipt) && floor.BuyBundle("Slot") &&
                    floor.BuyBundle("Search") && floor.BuyBundle("Magnet"),"Funding failed.");
                Check(floor.Pick(0) && floor.Place(0,0,out _) && floor.Pick(1) &&
                    floor.Drop(1,new Vector3(-6,.25f,.5f),Quaternion.identity) && floor.Pick(2) &&
                    floor.Drop(2,new Vector3(-6,.75f,.5f),Quaternion.Euler(0,40,0),1),"Pile setup failed.");
                Check(floor.Pick(3) && floor.Pick(4) && floor.Drop(4,floor.RestCenter(3),Quaternion.identity)
                    && !floor.CanReturnToPickup(3) && floor.Pick(5) && floor.Pick(6),"Hand setup failed.");
                floor.RememberPlayer(new Vector3(-7,.04f,30),new Vector2(50,15));
                for(int i=0;i<50000;i++)floor.CycleHeld();
                var original=ReadActive(path);
                Check(floor.CompactIfNeeded() && !floor.CompactIfNeeded(),"Unexpected checkpoint timing.");
                Check(File.ReadAllBytes(path+".bak").SequenceEqual(original),"Previous save not retained.");
            }
            Compare(layout,path);
            Debug.Log($"PANDA_SNAPSHOT_TIMING | 50000 selections | legacy {new FileInfo(path+".bak").Length} B, {MedianMs(layout,path+".bak"):F2} ms | compact {new FileInfo(path).Length} B, {MedianMs(layout,path):F2} ms");
            using(var floor=new PandaFloor(layout,path))
            {
                int cash=floor.SupplyBalance("Cash");
                Check(floor.GrantSupply("Cash",300,receipt) && floor.SupplyBalance("Cash")==cash,"Duplicate reward.");
                Check(floor.SelectedId==5,"Selection changed.");
                floor.CycleHeld();
                Check(floor.SelectedId==6 && floor.Pick(4) && floor.CanReturnToPickup(3),"Pickup blocker not cleared.");
                Check(floor.Pick(1) && floor.PileSupport(2)<0 && floor.DisplayCenter(2).y<.75f,"Pile did not settle.");
            }
            using(var floor=new PandaFloor(layout,path))
            {
                Check(floor.SelectedId==1 && floor.PileSupport(2)<0 && floor.CanReturnToPickup(3),"Post-checkpoint tail lost.");
                for(int i=0;i<2048;i++)floor.CycleHeld();
                Check(floor.CompactIfNeeded(),"Second checkpoint failed.");
            }
            Compare(layout,path);
        }
        static double MedianMs(byte[] layout,string path)
        {
            var times=new double[5];
            for(int i=0;i<times.Length;i++)
            {
                var watch=Stopwatch.StartNew();
                using(var floor=new PandaFloor(layout,path))times[i]=watch.Elapsed.TotalMilliseconds;
            }
            Array.Sort(times);return times[2];
        }
        static void CheckRecovery(byte[] layout,string path)
        {
            byte[] good=File.ReadAllBytes(path);
            File.WriteAllBytes(path+".tmp",new byte[]{1,2}); // interrupted before swap
            using(var f=new PandaFloor(layout,path))
                Check(f.InventoryCount==5 && f.Pick(7),"Staging file used as live data.");
            byte[] broken=File.ReadAllBytes(path);
            broken[16]^=1; // snapshot body only, with a complete action after the snapshot
            File.WriteAllBytes(path,broken);
            using(var f=new PandaFloor(layout,path))
                Check(f.InventoryCount==6 && f.SelectedId==7 && f.PlacedCount==1,"Backup or later action not restored.");
            Check(File.ReadAllBytes(path+".damaged").SequenceEqual(broken),"Corrupt base was not preserved.");
            File.WriteAllBytes(path,good.Take(20).ToArray());
            using(var f=new PandaFloor(layout,path))Check(f.InventoryCount==5,"Truncated snapshot accepted.");
            File.Delete(path);
            using(var f=new PandaFloor(layout,path))Check(f.InventoryCount==5,"Missing primary not recovered.");
            File.WriteAllBytes(path,good);
            using(var f=new PandaFloor(layout,path))Check(f.Pick(7),"Post-snapshot append failed.");
            long validLength=new FileInfo(path).Length;
            using(var s=new FileStream(path,FileMode.Append))s.Write(new byte[]{5,0,1},0,3);
            using(var f=new PandaFloor(layout,path))
                Check(f.SelectedId==7 && new FileInfo(path).Length==validLength,"Valid tail lost after partial write.");
            good[3]=(byte)'9';
            File.WriteAllBytes(path,good);
            try{using(var f=new PandaFloor(layout,path))throw new InvalidOperationException("Unknown save was overwritten.");}
            catch(NotSupportedException){Check(File.ReadAllBytes(path).SequenceEqual(good),"Unknown save was modified.");}
        }
        static void CheckFailedWrite(byte[] layout,string path)
        {
            using(var f=new PandaFloor(layout,path))
            {
                Check(f.Pick(0) && f.Pick(1),"Checkpoint threshold setup failed.");
                for(int i=0;i<2045;i++)f.CycleHeld();
                Check(!f.CompactIfNeeded(),"Compacted below 2048 actions.");
                f.CycleHeld();
                var original=ReadActive(path);
                Directory.CreateDirectory(path+".tmp");
                try{Check(!f.CompactIfNeeded() && ReadActive(path).SequenceEqual(original),"Failed staging lost data.");}
                finally{Directory.Delete(path+".tmp");}
                Check(f.Pick(2),"Cannot append after failed staging.");
            }
            using(var f=new PandaFloor(layout,path))
            {
                Check(f.SelectedId==2,"Append after failed staging lost.");
                f.CycleHeld();
                Directory.CreateDirectory(path+".bak");
                try{Check(!f.CompactIfNeeded(),"Unexpectedly replaced a blocked backup.");}
                finally{Directory.Delete(path+".bak");}
                Check(f.Pick(3),"Cannot append after failed swap.");
            }
            using(var f=new PandaFloor(layout,path))Check(f.SelectedId==3,"Append after failed swap lost.");
        }
    }
}
