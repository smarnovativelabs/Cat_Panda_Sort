using System;
using System.IO;
using UnityEngine;

namespace CatPanda
{
    // Append a whole action before publishing it to the world. A truncated final
    // action is discarded on recovery; older actions stay valid, including rewards.
    internal sealed class PandaJournal : IDisposable
    {
        const uint Header=0x31534a50;
        readonly FileStream stream;
        readonly BinaryWriter writer;
        readonly MemoryStream buffer=new MemoryStream(256);
        readonly BinaryWriter record;
        public int Count{get;private set;}
        public PandaJournal(string file,Action<BinaryReader> replay)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            stream=new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);
            try
            {
                writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);record=new BinaryWriter(buffer);
                if(stream.Length==0){writer.Write(Header);writer.Flush();return;}
                using(var reader=new BinaryReader(stream,System.Text.Encoding.UTF8,true))
                {
                    if(stream.Length<4||reader.ReadUInt32()!=Header)throw new InvalidDataException("Unknown Cat Panda save version. Original save retained.");
                    while(stream.Position<stream.Length)
                    {
                        long start=stream.Position;
                        if(stream.Length-start<6){RecoverTail(start);break;}
                        int size=reader.ReadUInt16();uint sum=reader.ReadUInt32();
                        if(size<1||stream.Length-stream.Position<size){RecoverTail(start);break;}
                        var bytes=reader.ReadBytes(size);
                        if(Checksum(bytes,size)!=sum)
                        {
                            if(stream.Position==stream.Length){RecoverTail(start);break;}
                            throw new InvalidDataException("Damaged save history. Original file retained.");
                        }
                        using(var slice=new BinaryReader(new MemoryStream(bytes,false)))replay(slice);
                        Count++;
                    }
                }
            }
            catch{stream.Dispose();throw;}
        }
        void RecoverTail(long end){stream.SetLength(end);stream.Position=end;Debug.LogWarning("Recovered previous complete Cat Panda save transaction.");}
        static uint Checksum(byte[] bytes,int size)
        {
            uint h=2166136261;for(int i=0;i<size;i++)h=unchecked((h^bytes[i])*16777619);return h;
        }
        public void Append(byte op,Action<BinaryWriter> arguments)
        {
            buffer.Position=0;buffer.SetLength(0);record.Write(op);arguments(record);record.Flush();
            int size=checked((ushort)buffer.Length);var bytes=buffer.GetBuffer();long start=stream.Position;
            try{writer.Write((ushort)size);writer.Write(Checksum(bytes,size));writer.Write(bytes,0,size);writer.Flush();Count++;}
            catch{stream.SetLength(start);stream.Position=start;throw;}
        }
        public void Dispose(){record.Dispose();writer.Dispose();stream.Dispose();}
    }
}
