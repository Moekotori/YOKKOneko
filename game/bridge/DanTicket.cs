using Godot;
using YokkoNeko.Library;
using YokkoNeko.Library.Dans;

namespace YokkoNeko.Bridge;

// No writable dictionary of rule values crosses the scene boundary.
public partial class DanTicket : RefCounted
{
    internal IndexedChart? Chart { get; init; }
    internal DanLaunch? Launch { get; init; }
}
