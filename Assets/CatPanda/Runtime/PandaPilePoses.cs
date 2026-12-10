using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace CatPanda
{
    // The sidecar belongs to one exact immutable layout. Only initially tipped toys have entries.
    public sealed class PandaPilePoses
    {
        public const uint Magic = 0x31545043; // CPT1
        public struct Pose
        {
            public int support;
            public Vector3 center;
            public Quaternion rotation;
        }
        readonly Dictionary<int, Pose> active = new Dictionary<int, Pose>();
        readonly Dictionary<int, int> leaner = new Dictionary<int, int>();

        public static PandaPilePoses Load(byte[] layout, int toyCount)
        {
            var asset = Resources.Load<TextAsset>("CatPanda/Floor1Poses");
            if (!asset) return null;
            using (var reader = new BinaryReader(new MemoryStream(asset.bytes, false)))
            {
                if (reader.ReadUInt32() != Magic) throw new InvalidDataException("Invalid floor pose asset.");
                using (var hash = SHA256.Create())
                    foreach (byte b in hash.ComputeHash(layout))
                        if (reader.ReadByte() != b) return null;
                int count = reader.ReadUInt16();
                var result = new PandaPilePoses();
                for (int i = 0; i < count; i++)
                {
                    int id = reader.ReadUInt16(), support = reader.ReadInt16();
                    if (id >= toyCount || support >= toyCount || support < -1 || support == id)
                        throw new InvalidDataException("Invalid tipped toy or support id.");
                    var pose = new Pose
                    {
                        support = support,
                        center = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())
                    };
                    result.active.Add(id, pose);
                    if (support >= 0) result.leaner.Add(support, id);
                }
                foreach (int support in result.leaner.Keys)
                    if (result.active.ContainsKey(support)) throw new InvalidDataException("A tipped toy cannot support another.");
                if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Unexpected tipped pose data.");
                return result;
            }
        }
        public bool TryGet(int id, out Pose pose) => active.TryGetValue(id, out pose);
        public bool IsSupport(int id) => leaner.ContainsKey(id);
        public int Support(int id) => active.TryGetValue(id, out var pose) ? pose.support : -1;
        // Picking either partner severs the contact permanently, including when replaying a journal.
        public int Remove(int id)
        {
            if (active.TryGetValue(id, out var pose))
            {
                active.Remove(id);
                if (pose.support >= 0) leaner.Remove(pose.support);
            }
            if (!leaner.TryGetValue(id, out int settled)) return -1;
            active.Remove(settled);
            leaner.Remove(id);
            return settled;
        }
    }
}
