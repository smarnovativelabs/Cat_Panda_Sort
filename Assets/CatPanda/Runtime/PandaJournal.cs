using System;
using System.IO;
using UnityEngine;

namespace CatPanda
{
    // Append a whole action before publishing it to the world. A truncated final
    // action is discarded on recovery; older actions stay valid, including rewards.
    internal sealed class PandaJournal : IDisposable
    {
        const uint Header=0x31534a50, SnapshotHeader=0x32534a50; // PJS1, PJS2
        const int MaxSnapshotBytes=32*1024*1024, CheckpointInterval=2048;
        readonly string path;
        FileStream stream;
        BinaryWriter writer;
        readonly MemoryStream buffer=new MemoryStream(256);
        readonly BinaryWriter record;
        public int Count{get;private set;}
        public bool HasSnapshot{get;private set;}
        int nextCheckpoint=CheckpointInterval;
        public bool CheckpointDue=>Count>=nextCheckpoint;
        static FileStream Open(string name,FileMode mode)=>new FileStream(name,mode,
            FileAccess.ReadWrite,FileShare.Read);
        public PandaJournal(string file,Action<BinaryReader> restore,Action<BinaryReader> replay)
        {
            path=file;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            record=new BinaryWriter(buffer);
            try
            {
                string backup=file+".bak";
                bool recovering=!File.Exists(file)&&File.Exists(backup);
                byte[] snapshot=null;
                long tailStart=-1;
                if(!recovering)
                {
                    stream=Open(file,FileMode.OpenOrCreate);
                    if(stream.Length==0&&!File.Exists(backup))
                    {
                        writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
                        writer.Write(Header);writer.Flush();return;
                    }
                    // Validate the complete base before making any changes to the floor.
                    try{snapshot=ReadBase(stream,out tailStart);}
                    catch(InvalidDataException) when(File.Exists(backup))
                    {
                        recovering=true;
                    }
                }
                if(recovering)
                {
                    // The backup ends at the exact instant the snapshot was taken. If
                    // both size markers agree, keep later actions even if its body was damaged.
                    File.Copy(backup,file+".restore",true);
                    if(tailStart>=0 && stream.Length>tailStart)
                    {
                        stream.Position=tailStart;
                        using(var output=new FileStream(file+".restore",FileMode.Append,FileAccess.Write))
                            stream.CopyTo(output);
                    }
                    stream?.Dispose();
                    stream=Open(file+".restore",FileMode.Open);
                    snapshot=ReadBase(stream,out _);
                }
                if(snapshot!=null)
                {
                    using(var state=new BinaryReader(new MemoryStream(snapshot,false)))restore(state);
                    HasSnapshot=true;
                }
                using(var reader=new BinaryReader(stream,System.Text.Encoding.UTF8,true))
                {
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
                if(recovering)
                {
                    stream.Flush(true);stream.Dispose();
                    if(File.Exists(file))File.Replace(file+".restore",file,file+".damaged");
                    else File.Move(file+".restore",file);
                    stream=Open(file,FileMode.Open);stream.Seek(0,SeekOrigin.End);
                    Debug.LogWarning("Recovered Cat Panda progress from the previous journal.");
                }
                writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
                // Merely opening a legacy save must never rewrite it.
                nextCheckpoint=Math.Max(nextCheckpoint,Count+1);
            }
            catch{stream?.Dispose();record.Dispose();throw;}
        }
        // PJS1 has only action records. PJS2 prefixes those records with
        // [length, checksum, snapshot, inverted length]. No partial base is replayed.
        static byte[] ReadBase(FileStream input,out long tailStart)
        {
            tailStart=-1;
            using(var reader=new BinaryReader(input,System.Text.Encoding.UTF8,true))
            {
                if(input.Length<4)throw new InvalidDataException("Truncated Cat Panda save header.");
                uint header=reader.ReadUInt32();
                if(header==Header)return null;
                if(header!=SnapshotHeader)throw new NotSupportedException("Unknown Cat Panda save version. Original save retained.");
                if(input.Length<12)throw new InvalidDataException("Missing Cat Panda snapshot.");
                int size=reader.ReadInt32();uint sum=reader.ReadUInt32();
                if(size<1||size>MaxSnapshotBytes||size>input.Length-16)throw new InvalidDataException("Invalid Cat Panda snapshot size.");
                var bytes=reader.ReadBytes(size);
                if(reader.ReadInt32()!=~size)throw new InvalidDataException("Invalid Cat Panda snapshot boundary.");
                tailStart=input.Position;
                if(bytes.Length!=size||Checksum(bytes,size)!=sum)throw new InvalidDataException("Damaged Cat Panda snapshot.");
                return bytes;
            }
        }
        public bool Checkpoint(Action<BinaryWriter> writeState)
        {
            // Unity's Windows runtime requires closed handles during File.Replace.
            // Always reopen the live path, including after a failed rotation.
            string staged=path+".tmp";
            bool closed=false;
            try
            {
                using(var data=new MemoryStream())
                using(var state=new BinaryWriter(data))
                using(var candidate=Open(staged,FileMode.Create))
                {
                    writeState(state);state.Flush();
                    if(data.Length>MaxSnapshotBytes)throw new IOException("Snapshot too large.");
                    using(var output=new BinaryWriter(candidate,System.Text.Encoding.UTF8,true))
                    {
                        int size=(int)data.Length;
                        output.Write(SnapshotHeader);output.Write(size);output.Write(Checksum(data.GetBuffer(),size));
                        output.Write(data.GetBuffer(),0,size);
                        output.Write(~size);
                    }
                    candidate.Flush(true);
                    candidate.Position=0;
                    var verified=ReadBase(candidate,out _);
                    if(verified==null||verified.Length!=data.Length||candidate.Position!=candidate.Length)
                        throw new IOException("Snapshot verification failed.");
                }
                stream.Flush(true);
                writer.Dispose();stream.Dispose();closed=true;
                File.Replace(staged,path,path+".bak");
            }
            catch(Exception error) when(error is IOException || error is UnauthorizedAccessException ||
                error is NotSupportedException || error is InvalidDataException)
            {
                nextCheckpoint=Count+256;
                Debug.LogWarning("Cat Panda retained the original save. Checkpoint deferred. "+error.Message);
                return false;
            }
            finally
            {
                if(closed)
                {
                    stream=Open(path,FileMode.Open);stream.Seek(0,SeekOrigin.End);
                    writer=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
                }
            }
            HasSnapshot=true;Count=0;nextCheckpoint=CheckpointInterval;
            return true;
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
