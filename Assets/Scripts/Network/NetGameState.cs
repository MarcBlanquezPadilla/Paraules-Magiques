using System.IO;
using Lab7;

public class NetGameState : NetObject
{
    public override void Write(BinaryWriter w)
    {
        GameManager game = GameManager.Instance;
        w.Write(game != null ? game.WordCounter : 0);
        w.Write(game != null ? game.ElapsedTime : 0f);
        w.Write(game != null ? game.Result : (byte)0);
    }

    public override void Read(BinaryReader r)
    {
        int counter = r.ReadInt32();
        float elapsed = r.ReadSingle();
        byte result = r.ReadByte();

        GameManager game = GameManager.Instance;
        if (game != null) game.ApplyReplicatedState(counter, elapsed, result);
    }
}