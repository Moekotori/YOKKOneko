using YokkoNeko.Library.Selection;

internal static class LibraryChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("library: " + label);
    }

    public static async Task Run(string demos)
    {
        var profile = Directory.CreateTempSubdirectory("yokko-mount-");
        try
        {
            var saved = LibrarySources.Read(profile.FullName);
            Check(saved.Active == LibrarySources.BuiltIn && saved.Roots.Length == 0, "first start");
            string first = Path.Combine(demos, "blue_signal_4k.osu");
            var both = saved.Select(first).Select(demos, true);
            both.Save(profile.FullName);
            var state = LibrarySources.Read(profile.FullName);
            Check(state.Roots.Length == 2 && state.Active == LibrarySources.All, "remember multiple sources");
            var single = state.Select(first) with { Focus = "external" };
            var builtin = single.Select(LibrarySources.BuiltIn) with { Focus = "demo" };
            builtin.Save(profile.FullName);
            var restored = LibrarySources.Read(profile.FullName).Select(LibrarySources.ReturnToLibrary);
            Check(restored.Active == first && restored.Focus == "external", "restore source and focus across restart");
            Check(builtin.Remove(0).Select(LibrarySources.ReturnToLibrary).Active == LibrarySources.All,
                "do not re-add a removed source");
            Check(new LibrarySources(state.Roots, LibrarySources.BuiltIn).Select(LibrarySources.ReturnToLibrary).Active
                == LibrarySources.All, "older built-in profiles return to all mounts");
            state.Save(profile.FullName);
            string focus;
            using (var library = await MountedSongs.OpenAsync(profile.FullName, state, demos))
            {
                var snapshot = library.Read(null);
                Check(snapshot.Songs.Charts.Length == 4 && snapshot.Songs.Groups.Length == 2 &&
                    snapshot.Songs.Packs is [{ Four: 2, Seven: 2 }],
                    "overlapping roots must not split songs or duplicate difficulties");
                focus = SongHistory.Identity(snapshot.Songs.Charts.Last());
            }
            var one = state.Remove(0).Select(demos) with { Focus = focus };
            using var initial = new CachedSelection();
            var shuffle = initial.StartAsync(profile.FullName);
            using (var warm = await MountedSongs.OpenAsync(profile.FullName, state, demos,
                mode: LibraryOpenMode.Browse, cached: initial))
            {
                Check(!warm.Watching(demos), "home preload must not open a watcher");
                var page = warm.Read(focus);
                Check((await shuffle).Move(1) != null, "preloading also supplies the home shuffle queue");
                Check(page.Focus >= 0 && page.Songs.Charts.Length == 4, "warm combined list and focus");
                await warm.Validation;
                using var same = await MountedSongs.OpenAsync(profile.FullName, state, demos,
                    mode: LibraryOpenMode.Browse, cached: initial);
                Check(ReferenceEquals(same.Read(focus).Songs, page.Songs), "use the prepared index");
                await same.Validation;
                using var other = await MountedSongs.OpenAsync(profile.FullName, one, demos,
                    mode: LibraryOpenMode.Browse, cached: initial);
                Check(!ReferenceEquals(other.Read(focus).Songs, page.Songs), "never reuse after source changes");
                await other.Validation;
            }
            one.Save(profile.FullName);
            one = LibrarySources.Read(profile.FullName);
            using var again = await MountedSongs.OpenAsync(profile.FullName, one, demos);
            var found = again.Read(one.Focus);
            Check(File.Exists(first) && one.Roots.Length == 1 && found.Reused == 4 && found.Focus >= 0 &&
                SongHistory.Identity(found.Songs.Charts[found.Focus]) == focus, "remove reference only, warm index, restore difficulty");
        }
        finally { profile.Delete(true); }
    }
}
