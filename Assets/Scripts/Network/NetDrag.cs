using System.IO;
using Lab7;
using UnityEngine;

public class NetDrag : NetObject
{
    public int letterIndex;
    public bool isFromMixed;
    public Vector2 position;

    public override void Write(BinaryWriter w)
    {
        w.Write(letterIndex);
        w.Write(isFromMixed);
        w.Write(position.x);
        w.Write(position.y);
    }

    public override void Read(BinaryReader r)
    {
        letterIndex = r.ReadInt32();
        isFromMixed = r.ReadBoolean();
        position = new Vector2(r.ReadSingle(), r.ReadSingle());

        WordsManager words = FindFirstObjectByType<WordsManager>();
        if (words == null) return;

        words.HandleRemoteDrag(new LetterDragDTO
        {
            letterIndex = letterIndex,
            isFromMixed = isFromMixed,
            x = position.x,
            y = position.y
        });
    }

    private void OnDestroy()
    {
        NetworkManager network = NetworkManager.Instance;
        if (network == null || network.isServer || !gameObject.scene.isLoaded) return;

        WordsManager words = FindFirstObjectByType<WordsManager>();
        if (words == null) return;

        words.HandleRemoteDragEnd(new LetterDragDTO { letterIndex = letterIndex, isFromMixed = isFromMixed });
    }
}
