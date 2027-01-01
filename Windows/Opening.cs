using System.Runtime.CompilerServices;
using System.Text.Json;
namespace Lens;

// The first moments of the app. Reading the record of the player and the first look of Windows at its fonts each take about a tenth of a second,
// so they are done side by side, and nobody waits for one after the other.
internal static class Opening
{
    // What goes wrong while the record is read is thrown here, on the thread that asked.
    internal static State Read(Func<State> load)
    {
        var record = Task.Run(load);
        _ = Task.Run(Writing);
        Toolkit();
        return record.GetAwaiter().GetResult();
    }

    // The list of installed fonts above all, then menus, their colours and the tables of the orb. Everything here belongs to the thread of the window.
    static void Toolkit()
    {
        using (var font = SystemFonts.MenuFont) _ = font?.Height;
        using (new ContextMenuStrip()) { }
        RuntimeHelpers.RunClassConstructor(typeof(Orb).TypeHandle);
    }

    // The code that turns a record into text. It is asked for right after the reading, with an empty record nothing of the player is touched.
    static void Writing()
    {
        try { var empty = new State(); _ = JsonSerializer.SerializeToUtf8Bytes(empty); _ = LiveBuild.Signature(empty.Active); }
        catch (Exception) { /* The first real one does the same work itself. */ }
    }
}
