using UnityEngine;

namespace CatPanda
{
    // Logical sign and hit target. All printable geometry is submitted by the floor's shared renderer.
    public sealed class PandaRackSign : MonoBehaviour
    {
        internal PandaRackBoards batch;
        internal Sprite Icon { get; private set; }
        public string Title { get; private set; }
        public string Amount { get; private set; }
        internal bool Island { get; private set; }
        internal float Size { get; private set; }
        internal float Rim { get; private set; }
        internal float PulseTime { get; private set; }=-2f;
        Bounds hitBounds;
        public static PandaRackSign Create(Vector3 at,Quaternion fixture,bool island,bool tall,PandaRackBoards boards)
        {
            var go=new GameObject("Rack marker");
            go.transform.SetParent(boards.transform,false);
            go.transform.SetPositionAndRotation(at,fixture*Quaternion.Euler(0,180,0));
            var sign=go.AddComponent<PandaRackSign>();
            sign.batch=boards;sign.Island=island;sign.Size=tall?.74f:1f;
            boards.Register(sign);
            return sign;
        }
        public void SetHeight(float height,float rim)
        {
            if(transform.position.y==height && Rim==rim)return;
            var p=transform.position;p.y=height;transform.position=p;Rim=rim;
            hitBounds.center=p;batch.Invalidate();
        }
        public void Set(Sprite icon,string title,string amount)
        {
            if(Icon==icon && Title==title && Amount==amount)return;
            bool empty=string.IsNullOrEmpty(amount);
            Icon=icon;Title=title;Amount=amount;
            var across=transform.right*((empty?1.4125f:2f)*Size);
            hitBounds=new Bounds(transform.position,new Vector3(Mathf.Abs(across.x)+.012f,(empty?.5125f:.70f)*Size,Mathf.Abs(across.z)+.012f));
            batch.UseLetters(title);batch.UseLetters(amount);batch.Invalidate();
        }
        public void Celebrate()
        {
            if(PandaSkin.ReducedMotion || !isActiveAndEnabled)return;
            PulseTime=batch.BeginPulse();
        }
        public bool Hit(Ray ray,out float distance)
        {
            distance=0;
            if(!Island && Vector3.Dot(ray.origin-transform.position,transform.forward)>=0)return false;
            return hitBounds.IntersectRay(ray,out distance);
        }
    }
}
