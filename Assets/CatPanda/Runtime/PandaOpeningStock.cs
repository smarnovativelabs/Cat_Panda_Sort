using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CatPanda
{
    // A shelf of copies shares one mesh and one material. Only the pose matrices move.
    public sealed class PandaOpeningStock : MonoBehaviour
    {
        public Mesh toy;
        public Material surface;
        public Vector3 meshOffset, meshScale=Vector3.one;
        public Quaternion meshRotation=Quaternion.identity;
        public Vector3[] centers;
        public float halfHeight;
        public Text quantity;
        Camera view;
        Vector3[] landing;
        float[] delays, restYaw, tip;
        Matrix4x4[] matrices;
        Matrix4x4 meshSpace;
        int shown=-1;

        public bool Prepare(Camera camera)
        {
            if(!toy || !surface || !SystemInfo.supportsInstancing || centers==null || centers.Length==0)return false;
            view=camera;
            int n=centers.Length;
            matrices=new Matrix4x4[n];landing=new Vector3[n];delays=new float[n];restYaw=new float[n];tip=new float[n];
            meshSpace=Matrix4x4.TRS(meshOffset,meshRotation,meshScale);
            var random=new System.Random(n);
            for(int i=0;i<n;i++)
            {
                var center=centers[i];
                landing[i]=new Vector3(center.x+Mathf.Lerp(-.7f,.7f,(float)random.NextDouble()),
                    halfHeight*.96f,-1.05f-(float)random.NextDouble()*1.06f);
                delays[i]=(float)random.NextDouble()*.18f;
                restYaw[i]=180f+Mathf.Lerp(-8f,8f,(float)random.NextDouble());
                tip[i]=Mathf.Lerp(-42f,42f,(float)random.NextDouble());
            }
            GetComponent<MeshRenderer>().enabled=false;
            SetFall(0);
            return true;
        }

        public void SetFall(float elapsed)
        {
            var world=transform.localToWorldMatrix;
            int onShelf=0;
            for(int i=0;i<centers.Length;i++)
            {
                float t=Mathf.Clamp01((elapsed-delays[i])/.78f);
                if(t<.08f)onShelf++;
                float outward=1f-(1f-t)*(1f-t);
                var p=Vector3.Lerp(centers[i],landing[i],outward);
                p.y=Mathf.Lerp(centers[i].y,landing[i].y,t*t)+Mathf.Sin(t*Mathf.PI)*.20f;
                var q=Quaternion.Euler(0,restYaw[i]+tip[i]*outward,tip[i]*outward*.45f);
                matrices[i]=world*Matrix4x4.TRS(p,q,Vector3.one)*meshSpace;
            }
            if(quantity && onShelf!=shown){quantity.text=onShelf+" / "+centers.Length;shown=onShelf;}
        }

        void LateUpdate()
        {
            if(matrices==null || !view || !view.enabled)return;
            Graphics.DrawMeshInstanced(toy,0,surface,matrices,matrices.Length,null,ShadowCastingMode.Off,false,gameObject.layer,view,LightProbeUsage.Off);
        }
    }
}
