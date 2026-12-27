using YokkoNeko.Runtime.Skins;

namespace YokkoNeko.Library.Skins;

// Synchronise the active root preset only. Retain the ID of an identical local
// package so repeat syncs preserve HUD profiles and don't grow the library.
public static class ActiveSkinImport
{
    public static (SkinInfo Item, bool Added) Prepare(SkinStore store, string path, string id, CancellationToken token)
    {
        string configuration = id.Length == 0 ? "skin.ini" : id + "/skin.ini";
        var item = store.Install(path, configuration, token).Installed
            ?? throw new InvalidDataException("issue.skin.preset");
        bool keep = false;
        try
        {
            if (item.Format != "osu!mania" || item.Keys.Length == 0 || item.Keys.Any(k => k is not (4 or 7)))
                throw new InvalidDataException("issue.skin.notes");
            string signature = SkinBatch.Contents(store.Package(item.Id));
            foreach (var other in store.List())
            {
                token.ThrowIfCancellationRequested();
                if (other.Id != item.Id && other.Name == item.Name && other.Format == item.Format
                    && SkinBatch.Contents(store.Package(other.Id)) == signature) return (other, false);
            }
            keep = true;
            return (item, true);
        }
        finally
        {
            if (!keep) store.Remove(item.Id);
        }
    }
}
