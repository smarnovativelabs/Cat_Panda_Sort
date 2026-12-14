using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CatPanda
{
    public sealed partial class PandaFloor
    {
        // Each assigned ID occurs once. Preserve slot order, including the first toy
        // used to identify a rack for boosters and for migrations to another layout.
        readonly List<int> slotOrder=new List<int>();

        public bool CompactIfNeeded()
        {
            // The former stacked-column layout keeps its original transaction format.
            if(replaying || columns!=null || journal==null || !journal.CheckpointDue)return false;
            if(!journal.Checkpoint(WriteSnapshot))return false;
            recordedRackPlan=rackPlan;
            return true;
        }

        void WriteSnapshot(BinaryWriter w)
        {
            w.Write(rackPlan);
            w.Write(cash);w.Write(capacity);w.Write(searchCredits);w.Write(magnetCredits);
            WriteVector(w,PlayerPosition);w.Write(PlayerLook.x);w.Write(PlayerLook.y);
            w.Write(delivered.Count);
            foreach(string receipt in delivered)w.Write(receipt);

            w.Write(slotOrder.Count);
            foreach(int id in slotOrder){w.Write((ushort)id);w.Write((byte)toys[id].rack);}

            // Untouched toys inherit the baked pose. Even a drop back at the original
            // position must remove any tipped pose and release its leaning neighbour.
            int drops=0;
            foreach(var toy in toys)if(toy.picked && toy.state==PandaDisplayState.Loose)drops++;
            w.Write(drops);
            for(int id=0;id<toys.Length;id++)
                if(toys[id].picked && toys[id].state==PandaDisplayState.Loose)WritePose(w,id);
            w.Write(landedOn.Count);
            foreach(var pair in aboveToy)
                foreach(int child in pair.Value){w.Write((ushort)child);w.Write((ushort)pair.Key);}

            w.Write(hand.Count);w.Write(selected);
            foreach(int id in hand)
            {
                WritePose(w,id);
                w.Write(toys[id].groundPickup);
                pickupBlockers.TryGetValue(id,out var blockers);
                w.Write(blockers?.Count??0);
                if(blockers!=null)foreach(int blocker in blockers)w.Write((ushort)blocker);
            }
        }

        void WritePose(BinaryWriter w,int id)
        {
            w.Write((ushort)id);
            WriteVector(w,toys[id].center);
            var q=toys[id].rotation;
            w.Write(q.x);w.Write(q.y);w.Write(q.z);w.Write(q.w);
        }

        static void RequireSnapshot(bool valid)
        {
            if(!valid)throw new InvalidDataException("Invalid Cat Panda snapshot. Original file retained.");
        }
        static int ReadCount(BinaryReader reader,long limit)
        {
            int count=reader.ReadInt32();
            RequireSnapshot(count>=0 && count<=limit);
            return count;
        }
        int ReadOwner(BinaryReader reader,PandaDisplayState state)
        {
            int id=reader.ReadUInt16();
            RequireSnapshot(ValidId(id) && !toys[id].picked && toys[id].column<0);
            pilePoses?.Remove(id);
            ref var toy=ref toys[id];
            toy.picked=true;toy.state=state;
            return id;
        }
        int ReadPose(BinaryReader reader,PandaDisplayState state)
        {
            int id=ReadOwner(reader,state);
            var p=ReadVector(reader);
            var q=new Quaternion(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            RequireSnapshot(Finite(p.x) && Finite(p.y) && Finite(p.z) && Mathf.Abs(Quaternion.Dot(q,q)-1)<.001f);
            toys[id].center=p;toys[id].rotation=q;
            return id;
        }
        void ReadSnapshot(BinaryReader reader)
        {
            recordedRackPlan=reader.ReadUInt32();
            bool moved=recordedRackPlan!=rackPlan;
            cash=reader.ReadInt32();capacity=reader.ReadInt32();
            searchCredits=reader.ReadInt32();magnetCredits=reader.ReadInt32();
            RequireSnapshot(cash>=0 && capacity>=10 && capacity<=MaximumCapacity && searchCredits>=0 && magnetCredits>=0);
            PlayerPosition=ReadVector(reader);
            PlayerLook=new Vector2(reader.ReadSingle(),reader.ReadSingle());
            RequireSnapshot(Finite(PlayerPosition.x) && Finite(PlayerPosition.z) && PlayerPosition.y>=-1 &&
                PlayerPosition.y<=4 && Finite(PlayerLook.x) && Finite(PlayerLook.y));
            checkLegacyPlayerPosition=moved;
            int receipts=ReadCount(reader,reader.BaseStream.Length);
            for(int i=0;i<receipts;i++)
            {
                string receipt=reader.ReadString();
                RequireSnapshot(receipt.Length>0 && receipt.Length<=512 && delivered.Add(receipt));
            }
            int placed=ReadCount(reader,ToyCount);
            for(int i=0;i<placed;i++)
            {
                int id=ReadOwner(reader,PandaDisplayState.Carried);
                int rack=reader.ReadByte();
                if(moved)RequireSnapshot(RestorePlacement(id,rack));
                else
                {
                    RequireSnapshot(TryPlacementPose(id,rack,out var pose));
                    FillSlot(id,rack,pose);
                }
            }
            int drops=ReadCount(reader,ToyCount-placed);
            for(int i=0;i<drops;i++)
            {
                int id=ReadPose(reader,PandaDisplayState.Loose);
                if(moved)(legacyDrops??=new HashSet<int>()).Add(id);
            }
            int links=ReadCount(reader,drops);
            for(int i=0;i<links;i++)
            {
                int child=reader.ReadUInt16(),support=reader.ReadUInt16();
                RequireSnapshot(ValidId(child) && ValidId(support) && toys[child].picked && !landedOn.ContainsKey(child) &&
                    toys[child].state==PandaDisplayState.Loose && toys[support].state==PandaDisplayState.Loose &&
                    toys[child].center.y>DisplayCenter(support).y);
                SetSupport(child,support);
            }
            int held=ReadCount(reader,capacity);
            selected=reader.ReadInt32();
            for(int i=0;i<held;i++)
            {
                int id=ReadPose(reader,PandaDisplayState.Carried);
                hand.Add(id);toys[id].groundPickup=reader.ReadBoolean();
                int count=ReadCount(reader,drops);
                if(count==0)continue;
                var blockers=pickupBlockers[id]=new HashSet<int>();
                for(int j=0;j<count;j++)
                {
                    int other=reader.ReadUInt16();
                    RequireSnapshot(ValidId(other) && toys[other].picked &&
                        toys[other].state==PandaDisplayState.Loose && blockers.Add(other));
                }
            }
            RequireSnapshot(held==0?selected==-1:hand.Contains(selected));
            RequireSnapshot(reader.BaseStream.Position==reader.BaseStream.Length);
        }
    }
}
