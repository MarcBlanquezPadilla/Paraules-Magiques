using System.IO;
using Lab7;

public class NetGameState : NetObject
{
    public override void Write(BinaryWriter w)
    {
        GameManager game = GameManager.Instance;
        NetworkManager net = NetworkManager.Instance;
        w.Write(game != null ? game.WordCounter : 0);
        w.Write(game != null ? game.ElapsedTime : 0f);
        w.Write(game != null ? game.BonusTime : 0f);
        w.Write(game != null ? game.Result : (byte)0);
        w.Write(game != null ? game.HostScore : 0);
        w.Write(game != null ? game.ClientScore : 0);
        w.Write(net.gameSeed);
        w.Write(net.LastProcessedInput);
        w.Write(game != null ? game.RaceWordIndex : 0);
        w.Write(game != null && game.LastRaceWinnerHost);
        w.Write(game != null ? game.RaceProgress : 0);
        w.Write(game == null || game.TurnHost);
        w.Write(game != null ? game.BombTimer : 0f);
    }

    public override void Read(BinaryReader r)
    {
        int counter = r.ReadInt32();
        float elapsed = r.ReadSingle();
        float bonusTime = r.ReadSingle();
        byte result = r.ReadByte();
        int hostScore = r.ReadInt32();
        int clientScore = r.ReadInt32();
        int seed = r.ReadInt32();
        int ack = r.ReadInt32();
        int raceIndex = r.ReadInt32();
        bool lastWinnerHost = r.ReadBoolean();
        int hostProgress = r.ReadInt32();
        bool turnHost = r.ReadBoolean();
        float bombTimer = r.ReadSingle();

        NetworkManager.Instance.AckInputs(seed, ack);

        GameManager game = GameManager.Instance;
        if (game == null) return;
        game.ApplyReplicatedState(counter, elapsed, bonusTime, result, hostScore, clientScore);
        if (NetworkManager.Instance.IsRace) game.ApplyRaceState(raceIndex, lastWinnerHost, hostProgress);
        if (NetworkManager.Instance.IsBomb) game.ApplyBombState(turnHost, bombTimer);
    }
}
