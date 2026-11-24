using System.IO;
using Lab7;
using UnityEngine;

public class NetCursor : NetObject
{
    public Vector2 position;

    public override void Write(BinaryWriter w)
    {
        w.Write(position.x);
        w.Write(position.y);
    }

    public override void Read(BinaryReader r)
    {
        position = new Vector2(r.ReadSingle(), r.ReadSingle());

        NetworkManager.Instance.remoteCursorPosition = position;
        NetworkManager.Instance.hasNewRemoteCursor = true;
    }
}
