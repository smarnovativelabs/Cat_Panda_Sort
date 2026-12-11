using System.IO;
using UnityEngine;

namespace CatPanda
{
    // The baked mask includes room walls, static props and every rack, even when its view is unloaded.
    // A reverse breadth-first search connects all currently acceptable aisle approaches in one pass.
    internal sealed class PandaRackRoutes
    {
        readonly int width,height;
        readonly float x0,z0,pitch;
        readonly byte[] walk;
        readonly int[] next,rack,steps,queue;
        int variant=-1,placed=-1,destination=-1;

        internal PandaRackRoutes(byte[] bytes)
        {
            using(var reader=new BinaryReader(new MemoryStream(bytes)))
            {
                width=reader.ReadUInt16();height=reader.ReadUInt16();x0=reader.ReadSingle();z0=reader.ReadSingle();pitch=reader.ReadSingle();
                walk=reader.ReadBytes((width*height+7)/8);
            }
            int size=width*height;
            next=new int[size];rack=new int[size];steps=new int[size];queue=new int[size];
        }
        int Cell(int x,int z)=>x<0||z<0||x>=width||z>=height?-1:z*width+x;
        int At(Vector3 point)=>Cell(Mathf.RoundToInt((point.x-x0)/pitch),Mathf.RoundToInt((point.z-z0)/pitch));
        bool Walks(int i)=>i>=0&&(walk[i>>3]&(1<<(i&7)))!=0;
        Vector3 Point(int i)=>new Vector3(x0+i%width*pitch,0,z0+(i/width)*pitch);
        static float Distance(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;

        internal void Prepare(IPandaPlayerFloor floor,int id,int onlyRack=-1)
        {
            int type=floor.ToyType(id);
            if(type==variant && placed==floor.PlacedCount && destination==onlyRack)return;
            variant=type;placed=floor.PlacedCount;destination=onlyRack;
            System.Array.Fill(next,-1);
            int count=0;
            for(int target=0;target<floor.RackCount;target++)
            {
                if((onlyRack>=0 && target!=onlyRack) || !floor.CanPlace(id,target))continue;
                var normal=floor.RackRotation(target)*Vector3.forward;
                float approach=floor.IsTallShelf(target)?1.22f:1.55f;
                for(int side=floor.IsIslandBin(target)?-1:1;side<=1;side+=2)
                {
                    int cell=At(floor.RackBase(target)+side*approach*normal);
                    if(!Walks(cell)||next[cell]>=0)continue;
                    next[cell]=cell;rack[cell]=target;steps[cell]=0;queue[count++]=cell;
                }
            }
            for(int head=0;head<count;head++)
            {
                int p=queue[head],x=p%width,z=p/width;
                Visit(Cell(x-1,z),p,ref count);Visit(Cell(x+1,z),p,ref count);
                Visit(Cell(x,z-1),p,ref count);Visit(Cell(x,z+1),p,ref count);
            }
        }
        void Visit(int i,int parent,ref int count)
        {
            if(!Walks(i)||next[i]>=0)return;
            next[i]=parent;rack[i]=rack[parent];steps[i]=steps[parent]+1;queue[count++]=i;
        }
        internal bool ClearLine(Vector3 from,Vector3 to)
        {
            int samples=Mathf.Max(1,Mathf.CeilToInt(Distance(from,to)/(pitch*.45f)));
            int previous=At(from);
            if(!Walks(previous))return false;
            for(int j=1;j<=samples;j++)
            {
                int cell=At(Vector3.LerpUnclamped(from,to,(float)j/samples));
                if(!Walks(cell))return false;
                if(cell%width!=previous%width && cell/width!=previous/width &&
                    (!Walks(Cell(previous%width,cell/width))||!Walks(Cell(cell%width,previous/width))))return false;
                previous=cell;
            }
            return true;
        }
        internal bool TryWaypoint(Vector3 from,out int target,out Vector3 waypoint,out float remaining,out bool arrived)
        {
            target=-1;waypoint=from;remaining=0;arrived=false;
            int start=At(from);
            if(!Walks(start)||next[start]<0)
            {
                // A player can hug a wall more tightly than the conservative walk mask.
                // Permit only the adjacent aisle cell. The caller checks the short exit against live colliders.
                float best=.59f;int bestCell=-1;
                int x=Mathf.RoundToInt((from.x-x0)/pitch),z=Mathf.RoundToInt((from.z-z0)/pitch);
                for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)
                {
                    int i=Cell(x+dx,z+dz);if(!Walks(i)||next[i]<0)continue;
                    float distance=Distance(from,Point(i));if(distance>=best)continue;
                    best=distance;bestCell=i;
                }
                if(bestCell<0)return false;
                target=rack[bestCell];waypoint=Point(bestCell);remaining=best+steps[bestCell]*pitch;return true;
            }
            target=rack[start];remaining=steps[start]*pitch;int cursor=start;
            for(int j=0;j<32 && next[cursor]!=cursor;j++)
            {
                int candidate=next[cursor];
                if(!ClearLine(from,Point(candidate)))break;
                cursor=candidate;
            }
            waypoint=Point(cursor);
            arrived=next[cursor]==cursor && Distance(from,waypoint)<1.1f;
            return true;
        }
    }
}
