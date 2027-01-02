using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace YokkoNeko.Windows.Library;

// Read the local song catalogue only. Avoid creating SQLite journals or shared-memory files
// in a running game's directory. The chart files remain authoritative on import.
public static class BmsDatabase
{
    private const string Sqlite = "winsqlite3.dll";
    private const int ReadOnlyUri = 1 | 0x40 | 0x40000;

    public static IEnumerable<string> Folders(string file, CancellationToken token)
    {
        var uri = new Uri(file).AbsoluteUri + "?immutable=1";
        int result = sqlite3_open_v2(uri, out var db, ReadOnlyUri, IntPtr.Zero);
        if (db == IntPtr.Zero) yield break;
        try
        {
            if (result != 0) yield break;
            using var cancel = token.Register(() => sqlite3_interrupt(db));
            bool hasFolders = false;
            foreach (var path in Paths(db, "SELECT path FROM folder WHERE typeof(path)='text' LIMIT 100000", token))
            {
                if (path.EndsWith(".lr2folder", StringComparison.OrdinalIgnoreCase) || path.Length == 0) continue;
                hasFolders = true;
                yield return path;
            }
            if (hasFolders) yield break;
            foreach (var song in Paths(db, "SELECT path FROM song WHERE typeof(path)='text' LIMIT 100000", token))
                if (Path.GetDirectoryName(song) is { Length: > 0 } folder) yield return folder;
        }
        finally { sqlite3_close(db); }
    }

    private static IEnumerable<string> Paths(IntPtr db, string sql, CancellationToken token)
    {
        if (sqlite3_prepare_v2(db, sql, -1, out var query, IntPtr.Zero) != 0) yield break;
        try
        {
            while (sqlite3_step(query) == 100)
            {
                token.ThrowIfCancellationRequested();
                if (sqlite3_column_bytes(query, 0) is > 0 and <= 8192 &&
                    Marshal.PtrToStringUTF8(sqlite3_column_text(query, 0)) is { } path) yield return path;
            }
            token.ThrowIfCancellationRequested();
        }
        finally { sqlite3_finalize(query); }
    }

    [DllImport(Sqlite, ExactSpelling = true)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string uri, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Sqlite, ExactSpelling = true)]
    private static extern int sqlite3_prepare_v2(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, int size, out IntPtr query, IntPtr tail);
    [DllImport(Sqlite)] private static extern int sqlite3_step(IntPtr query);
    [DllImport(Sqlite)] private static extern int sqlite3_column_bytes(IntPtr query, int column);
    [DllImport(Sqlite)] private static extern IntPtr sqlite3_column_text(IntPtr query, int column);
    [DllImport(Sqlite)] private static extern int sqlite3_finalize(IntPtr query);
    [DllImport(Sqlite)] private static extern void sqlite3_interrupt(IntPtr db);
    [DllImport(Sqlite)] private static extern int sqlite3_close(IntPtr db);
}
