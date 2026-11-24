using System.IO;
using UnityEngine;

namespace Lab7
{
    public class NetObject : MonoBehaviour
    {
        public int id;
        public byte type;

        public virtual void Write(BinaryWriter w)
        {
            w.Write(transform.position.x);
            w.Write(transform.position.y);
            w.Write(transform.position.z);
            w.Write(transform.eulerAngles.y);
        }

        public virtual void Read(BinaryReader r)
        {
            transform.position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            transform.rotation = Quaternion.Euler(0f, r.ReadSingle(), 0f);
        }
    }
}
