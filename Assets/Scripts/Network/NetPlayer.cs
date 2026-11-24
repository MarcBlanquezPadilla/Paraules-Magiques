using System.IO;

namespace Lab7
{
    public class NetPlayer : NetObject
    {
        public int health = 100;
        public override void Write(BinaryWriter w) { base.Write(w); w.Write(health); }
        public override void Read(BinaryReader r)  { base.Read(r); health = r.ReadInt32(); }
    }
}
