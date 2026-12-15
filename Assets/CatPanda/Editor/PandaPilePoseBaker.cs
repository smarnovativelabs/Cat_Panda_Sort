using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace CatPanda.Editor
{
    // Offline geometry work. No toy mesh is made CPU-readable in the player.
    public static class PandaPilePoseBaker
    {
        internal const float GroundPairRadius=.68f;
        internal static string GroundFamily(string name)
        {
            foreach(string ending in new[]{" Ruby"," Starberry"," Truffle"})
                if(name.EndsWith(ending,StringComparison.Ordinal))return ending;
            return name;
        }

        const string ResourceFolder="Assets/CatPanda/Resources/CatPanda/";
        const int SideTarget=2850, LeanTarget=110;
        internal static Vector3[] MeshPoints(PandaModel model)
        {
            using(var data=MeshUtility.AcquireReadOnlyMeshData(model.mesh))
            using(var points=new NativeArray<Vector3>(model.mesh.vertexCount,Allocator.Temp))
            {
                data[0].GetVertices(points);
                var unique=new HashSet<Vector3>();
                var matrix=model.MeshMatrix;
                for(int i=0;i<points.Length;i++)unique.Add(matrix.MultiplyPoint3x4(points[i])*1.5f);
                return unique.OrderBy(v=>v.x).ThenBy(v=>v.y).ThenBy(v=>v.z).ToArray();
            }
        }
        static float Cross(Vector3 a,Vector3 b,Vector3 c)=>(b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x);
        // Find a supporting hull triangle under the model centre. This prevents toys balancing on one ear.
        static List<Quaternion> StableSides(Vector3[] points)
        {
            var result=new List<Quaternion>();
            foreach(var axis in new[]{Vector3.forward,Vector3.right,-Vector3.forward,-Vector3.right})
            foreach(float angle in new[]{82f,98f,72f,108f})
            {
                var seed=Quaternion.AngleAxis(angle,axis);
                var low=points.Select(v=>seed*v).OrderBy(v=>v.y).Take(24).ToArray();
                bool found=false;
                for(int a=0;a<low.Length-2&&!found;a++)
                for(int b=a+1;b<low.Length-1&&!found;b++)
                for(int c=b+1;c<low.Length&&!found;c++)
                {
                    var normal=Vector3.Cross(low[b]-low[a],low[c]-low[a]).normalized;
                    if(normal.y<0)normal=-normal;
                    if(normal.y<.94f)continue;
                    var align=Quaternion.FromToRotation(normal,Vector3.up);
                    var p=align*low[a];var q=align*low[b];var r=align*low[c];
                    float area=Cross(p,q,r);if(Mathf.Abs(area)<.0001f)continue;
                    float u=Cross(Vector3.zero,q,r)/area,v=Cross(p,Vector3.zero,r)/area;
                    if(u<.01f||v<.01f||u+v>.99f)continue;
                    var rotation=align*seed;
                    if((rotation*Vector3.up).y>.56f || points.Any(pt=>(rotation*pt).y<p.y-.00025f))continue;
                    found=true;
                    if(result.All(old=>Quaternion.Angle(old,rotation)>9))result.Add(rotation);
                }
            }
            return result;
        }
        // A horizontal convex hull is conservative for the plush mesh and keeps
        // ears and tails from forcing the whole pile into bounding-box rows.
        static Vector2[] Hull(Vector3[] cloud)
        {
            var input=cloud.Select(p=>new Vector2(p.x,p.z)).Distinct().OrderBy(p=>p.x).ThenBy(p=>p.y).ToArray();
            var rim=new List<Vector2>();
            void Append(Vector2 p,int floor)
            {
                while(rim.Count>=floor+2)
                {
                    var a=rim[rim.Count-2];var b=rim[rim.Count-1];
                    if((b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x)>.0000001f)break;
                    rim.RemoveAt(rim.Count-1);
                }
                rim.Add(p);
            }
            foreach(var p in input)Append(p,0);
            int end=rim.Count-1;
            for(int i=input.Length-2;i>=0;i--)Append(input[i],end);
            rim.RemoveAt(rim.Count-1);
            return rim.ToArray();
        }
        static bool Separated(Vector2[] a,Vector2[] b)
        {
            for(int i=0;i<a.Length;i++)
            {
                Vector2 p=a[i],v=a[(i+1)%a.Length]-p;
                bool outside=true;
                for(int j=0;j<b.Length;j++)
                {
                    var d=b[j]-p;
                    if(v.x*d.y-v.y*d.x>=-.0015f*v.magnitude){outside=false;break;}
                }
                if(outside)return true;
            }
            return false;
        }
        static Vector2[] TransformHull(Vector2[] hull,Quaternion yaw,Vector3 center)
        {
            var world=new Vector2[hull.Length];
            for(int i=0;i<hull.Length;i++)
            {
                var point=center+yaw*new Vector3(hull[i].x,0,hull[i].y);
                world[i]=new Vector2(point.x,point.z);
            }
            return world;
        }

        struct Body
        {
            public Vector3 center;
            public Quaternion yaw;
            public Bounds rest;
            public int type;
            public Vector2[] hull;
        }
        sealed class Bake
        {
            readonly PandaArt art;
            readonly Body[] bodies;
            readonly string[] families;
            readonly Vector2[] displayed;
            readonly Vector3[][] points;
            readonly List<Quaternion>[] sides;
            readonly Bounds[] fixtures;
            readonly Dictionary<Vector2Int,List<int>> grid=new Dictionary<Vector2Int,List<int>>();
            readonly Dictionary<int,Bounds> present=new Dictionary<int,Bounds>();
            readonly Dictionary<int,Vector2[]> hulls=new Dictionary<int,Vector2[]>();
            readonly HashSet<int> locked=new HashSet<int>();
            readonly List<(int id, PandaPilePoses.Pose pose)> poses=new List<(int,PandaPilePoses.Pose)>();
            readonly List<int> neighbors=new List<int>(60);
            readonly System.Random random=new System.Random(660071);
            readonly int[] order;
            static Vector2Int Cell(Vector3 p)=>new Vector2Int(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.z));
            static Bounds BoundsOf(Vector3[] cloud)
            {
                var b=new Bounds(cloud[0],Vector3.zero);
                for(int i=1;i<cloud.Length;i++)b.Encapsulate(cloud[i]);
                return b;
            }
            static Bounds Box(Vector3 center,Quaternion rot,Vector3 size)
            {
                var x=rot*Vector3.right*(size.x*.5f);var z=rot*Vector3.forward*(size.z*.5f);
                return new Bounds(center,new Vector3(2*(Mathf.Abs(x.x)+Mathf.Abs(z.x)),size.y,2*(Mathf.Abs(x.z)+Mathf.Abs(z.z))));
            }
            public Bake(PandaFloor floor,PandaArt art)
            {
                this.art=art;
                points=art.toys.Select(MeshPoints).ToArray();
                sides=points.Select(StableSides).ToArray();
                var upright=points.Select(Hull).ToArray();
                fixtures=new Bounds[floor.RackCount];
                for(int i=0;i<fixtures.Length;i++)
                    fixtures[i]=Box(floor.RackBase(i),floor.RackRotation(i),(floor.IsTallShelf(i)?art.shelf:art.bin).size);
                bodies=new Body[floor.ToyCount];
                families=Enumerable.Range(0,floor.VariantCount).Select(t=>GroundFamily(floor.DisplayName(t))).ToArray();
                displayed=new Vector2[bodies.Length];
                for(int i=0;i<bodies.Length;i++)
                {
                    var c=floor.RestCenter(i);var q=floor.RestRotation(i);int t=floor.ToyType(i);
                    displayed[i]=new Vector2(c.x,c.z);
                    bodies[i]=new Body{center=c,yaw=q,type=t,hull=TransformHull(upright[t],q,c),rest=Box(c,q,art.toys[t].size*1.5f)};
                    var cell=Cell(c);
                    if(!grid.TryGetValue(cell,out var list))grid[cell]=list=new List<int>();
                    list.Add(i);
                }
                // Seed a few poses in the starter's field of view, then sample all floor quadrants.
                order=Enumerable.Range(1,bodies.Length-1).OrderBy(_=>random.Next()).ToArray();
                var first=order.Where(i=>Starter(bodies[i].center)).Take(60).ToArray();
                order=first.Concat(order.Except(first)).ToArray();
            }
            static bool Starter(Vector3 p)=>p.z>PandaFloor.Spawn.z && p.z<PandaFloor.Spawn.z+3.5f && Mathf.Abs(p.x-PandaFloor.Spawn.x)<2.7f;
            void Neighbors(Vector3 p)
            {
                neighbors.Clear();var key=Cell(p);
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                    if(grid.TryGetValue(key+new Vector2Int(x,z),out var ids))neighbors.AddRange(ids);
            }
            static bool Intersects(Bounds a,Bounds b)=>a.min.x<b.max.x&&b.min.x<a.max.x&&a.min.z<b.max.z&&b.min.z<a.max.z;
            static bool SafeInterior(Bounds a)
            {
                // The walls, room notch and low door trim lie outside this inset. Three artist pillars stand inside it.
                var l=a.min;var h=a.max;
                if(l.x< -24||h.x>12||l.z<2.4f||h.z>35.7f||(l.x< -12.3f&&l.z<21.4f))return false;
                bool Pillar(float x,float z)=>l.x<x+.75f&&h.x>x-.75f&&l.z<z+.68f&&h.z>z-.68f;
                if(Pillar(-2.18f,20.41f)||Pillar(-2.18f,8.77f)||Pillar(5.53f,28.40f))return false;
                // Keep the starting capsule and its narrow central pick ray clear.
                var start=PandaFloor.Spawn;
                return !(l.x<start.x+.37f&&h.x>start.x-.37f&&l.z<start.z+2.9f&&h.z>start.z-.37f);
            }
            bool Clear(int id,int support,Bounds footprint,Vector2[] hull)
            {
                var expanded=footprint;expanded.Expand(.009f);
                if(!SafeInterior(expanded))return false;
                foreach(var b in fixtures)
                {
                    var rack=b;rack.Expand(.12f);
                    if(Intersects(rack,expanded))return false;
                }
                foreach(int other in neighbors)
                {
                    if(other==id||other==support)continue;
                    var neighbor=bodies[other];
                    if(Intersects(neighbor.rest,expanded) && !Separated(hull,neighbor.hull) && !Separated(neighbor.hull,hull))return false;
                    if(present.TryGetValue(other,out var current) && Intersects(current,expanded))
                    {
                        var tipped=hulls[other];
                        if(!Separated(hull,tipped) && !Separated(tipped,hull))return false;
                    }
                }
                return true;
            }
            static Vector3[] Turn(Vector3[] local,Quaternion rotation)
            {
                var cloud=new Vector3[local.Length];
                for(int i=0;i<cloud.Length;i++)cloud[i]=rotation*local[i];
                return cloud;
            }
            bool Add(int id,int support,Vector3 center,Quaternion rotation,Bounds shape,Vector2[] hull)
            {
                shape.center+=center;
                if(!Clear(id,support,shape,hull))return false;
                if(support>=0)
                {
                    var at=new Vector2(center.x,center.z);
                    float radius2=GroundPairRadius*GroundPairRadius;
                    // A lean can return upright after a pickup. Preserve the baked neighbour
                    // pairs in either pose, including a neighbouring toy that has already leaned.
                    for(int j=0;j<bodies.Length;j++)
                    {
                        if(j==id||families[bodies[j].type]!=families[bodies[id].type])continue;
                        var home=new Vector2(bodies[j].center.x,bodies[j].center.z);
                        if((displayed[id]-home).sqrMagnitude<radius2)continue;
                        if((at-home).sqrMagnitude<radius2||(at-displayed[j]).sqrMagnitude<radius2)return false;
                    }
                    displayed[id]=at;
                }
                poses.Add((id,new PandaPilePoses.Pose{support=support,center=center,rotation=rotation}));
                present.Add(id,shape);hulls.Add(id,hull);locked.Add(id);if(support>=0)locked.Add(support);
                return true;
            }
            bool Side(int id)
            {
                var b=bodies[id];var templates=sides[b.type];
                if(templates.Count==0)return false;
                int first=random.Next(templates.Count);
                for(int attempt=0;attempt<3;attempt++)
                for(int i=0;i<templates.Count;i++)
                {
                    var yaw=b.yaw*Quaternion.AngleAxis(attempt==1?90:attempt==2?-45:0,Vector3.up);
                    var rotation=yaw*templates[(first+i)%templates.Count];
                    var cloud=Turn(points[b.type],rotation);var shape=BoundsOf(cloud);
                    var center=b.center;center.y=-shape.min.y;
                    var hull=TransformHull(Hull(cloud),Quaternion.identity,center);
                    if(Add(id,-1,center,rotation,shape,hull))return true;
                }
                return false;
            }
            bool Lean(int id)
            {
                var b=bodies[id];
                // Try a few nearest original neighbors. Capping attempts keeps the bake quick on densely filled floors.
                var close=neighbors.Where(j=>j!=id&&j!=0&&!locked.Contains(j))
                    .OrderBy(j=>(b.center-bodies[j].center).sqrMagnitude).Take(6).ToArray();
                foreach(int support in close)
                {
                    var other=bodies[support];
                    var direction=other.center-b.center;direction.y=0;
                    if(direction.sqrMagnitude>.52f*.52f)continue;
                    direction.Normalize();var axis=Vector3.Cross(Vector3.up,direction);
                    var tangent=axis;
                    var their=Turn(points[other.type],other.yaw);
                    for(int j=0;j<their.Length;j++)their[j]+=other.center;
                    float near=their.Min(p=>Vector3.Dot(p,direction));
                    var theirEdge=their.Where(p=>Vector3.Dot(p,direction)<near+.004f).ToArray();
                    foreach(float angle in new[]{65f,54f,73f,43f,32f})
                    {
                        var rotation=Quaternion.AngleAxis(angle,axis)*b.yaw;
                        var ours=Turn(points[b.type],rotation);var shape=BoundsOf(ours);
                        var center=b.center;center.y=-shape.min.y;
                        float far=ours.Max(p=>Vector3.Dot(p,direction));
                        center+=direction*(near-.0004f-far-Vector3.Dot(center,direction));
                        float bestGap=1f;Vector3 best=default;
                        foreach(var local in ours)
                        {
                            if(Vector3.Dot(local,direction)<far-.004f)continue;
                            var point=local+center;
                            if(point.y<shape.size.y*.38f)continue;
                            foreach(var neighbor in theirEdge)
                            {
                                float gap=Mathf.Abs(neighbor.y-point.y);if(gap>.004f||gap>=bestGap)continue;
                                var correction=tangent*Vector3.Dot(neighbor-point,tangent);
                                var position=center+correction;
                                var delta=position-b.center;delta.y=0;
                                if(delta.sqrMagnitude>.18f*.18f)continue;
                                bestGap=gap;best=position;
                            }
                        }
                        if(bestGap<1 && Add(id,support,best,rotation,shape,TransformHull(Hull(ours),Quaternion.identity,best)))return true;
                    }
                }
                return false;
            }
            public void Write(string path,byte[] layout)
            {
                int side=0,lean=0,starterSide=0,starterLean=0;
                foreach(int id in order)
                {
                    if(locked.Contains(id))continue;
                    var b=bodies[id];if(!SafeInterior(b.rest))continue;
                    bool starter=Starter(b.center);
                    Neighbors(b.center);
                    if(lean<LeanTarget && (!starter||starterLean<8) && (side>=SideTarget||lean*SideTarget<=side*LeanTarget) && Lean(id))
                    {lean++;if(starter)starterLean++;}
                    else if(side<SideTarget && Side(id)){side++;if(starter)starterSide++;}
                    if(side==SideTarget&&lean==LeanTarget)break;
                }
                if(side<1600||lean<35)throw new InvalidDataException($"Insufficient verified poses. Sides {side}, leans {lean}.");
                using(var writer=new BinaryWriter(File.Create(path)))
                {
                    writer.Write(PandaPilePoses.Magic);
                    using(var sha=SHA256.Create())writer.Write(sha.ComputeHash(layout));
                    writer.Write((ushort)poses.Count);
                    foreach(var record in poses.OrderBy(r=>r.id))
                    {
                        var p=record.pose;writer.Write((ushort)record.id);writer.Write((short)p.support);
                        writer.Write(p.center.x);writer.Write(p.center.y);writer.Write(p.center.z);
                        writer.Write(p.rotation.x);writer.Write(p.rotation.y);writer.Write(p.rotation.z);writer.Write(p.rotation.w);
                    }
                }
                Debug.Log($"PANDA_POSES_BAKED side={side} lean={lean} starterSide={starterSide} starterLean={starterLean} bytes={new FileInfo(path).Length}");
            }
        }
        [MenuItem("Tools/Cat Panda/Bake loose toy poses")]
        public static void Build()
        {
            string path=ResourceFolder+"Floor1Poses.bytes";
            var layout=File.ReadAllBytes(ResourceFolder+"Floor1.bytes");
            using(var floor=new PandaFloor(layout))new Bake(floor,PandaArt.Load()).Write(path,layout);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
