using System.IO;
using Lab7;
using UnityEngine;

public class NetWord : NetObject
{
    private WordsManager words;

    private WordsManager Words
    {
        get
        {
            if (words == null) words = FindFirstObjectByType<WordsManager>();
            return words;
        }
    }

    public override void Write(BinaryWriter w)
    {
        WordsManager manager = Words;
        w.Write(manager != null ? manager.GetOriginalWord() ?? "" : "");
        w.Write(manager != null ? manager.GetCurrentWord() ?? "" : "");
        w.Write(manager != null ? manager.GetMixedCurrentWord() ?? "" : "");
        w.Write(manager != null ? manager.GetStartCurrentWord() ?? "" : "");
        w.Write(manager != null ? manager.GetStartMixedWord() ?? "" : "");
        w.Write(manager != null ? manager.GetOwners() ?? "" : "");
    }

    public override void Read(BinaryReader r)
    {
        WordStateDTO dto = new WordStateDTO
        {
            originalWord = r.ReadString(),
            currentWord = r.ReadString(),
            mixedWord = r.ReadString(),
            startCurrentWord = r.ReadString(),
            startMixedWord = r.ReadString(),
            owners = r.ReadString()
        };

        WordsManager manager = Words;
        if (manager != null) manager.ApplyReplicatedState(dto);
    }
}
