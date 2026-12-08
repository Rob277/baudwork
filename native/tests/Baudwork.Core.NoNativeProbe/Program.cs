using Baudwork.Core.Data;
using Baudwork.Core.Modes;

static string Flag(bool value) => value ? "true" : "false";

Console.WriteLine($"available={Flag(Ft8Mode.Available)}");

foreach (var id in new[] { "ft8", "ft4" })
{
    var info = ModeCatalog.ById(id);
    Console.WriteLine($"{id}_registered={Flag(ModeRegistry.TryGet(id, out _))}");
    Console.WriteLine($"{id}_availability={ModeCatalog.Availability(info)}");
    Console.WriteLine($"{id}_transmit={Flag(ModeCatalog.CanTransmit(info))}");
}

Console.WriteLine($"native_total={ModeCatalog.Totals.NativeTotal}");
