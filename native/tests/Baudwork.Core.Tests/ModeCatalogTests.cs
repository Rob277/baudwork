using Baudwork.Core.Data;
using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.Core.Tests;

public class ModeCatalogTests
{
    [Fact]
    public void Totals_match_the_TypeScript_catalogue()
    {
        var totals = ModeCatalog.Totals;
        Assert.Equal(75, totals.Total);
        Assert.Equal(65, totals.Data);
        Assert.Equal(10, totals.Picture);
        // ft8.dll is copied to the test output. If it is missing, those two
        // modes are deliberately catalogue-only rather than counted as working.
        Assert.Equal(Ft8Mode.Available ? 31 : 29, totals.NativeTotal);
        Assert.Equal(Ft8Mode.Available ? 21 : 19, totals.NativeData);
        Assert.Equal(10, totals.NativePicture);
    }

    [Fact]
    public void Catalogue_ids_are_unique()
    {
        var duplicates = ModeCatalog.Infos
            .GroupBy(m => m.Id)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToArray();
        Assert.Empty(duplicates);
    }

    [Fact]
    public void Every_native_id_resolves_to_a_modem()
    {
        foreach (var info in ModeCatalog.Infos.Where(m => m.NativeId is not null
                     && ModeCatalog.Availability(m) == ModeAvailability.Native))
        {
            Assert.True(
                ModeRegistry.TryGet(info.NativeId!, out var mode),
                $"{info.Id} points at missing modem {info.NativeId}");
            Assert.Equal(info.NativeId, mode.Id);
        }
    }

    [Fact]
    public void Catalogue_slot_timing_matches_the_registered_modem()
    {
        foreach (var info in ModeCatalog.Infos.Where(m => m.SlotSeconds is not null
                     && ModeCatalog.Availability(m) == ModeAvailability.Native))
        {
            var mode = ModeRegistry.ById(info.NativeId!);
            Assert.Equal(info.SlotSeconds, mode.SlotSeconds);
        }
    }

    [Fact]
    public void Every_modem_is_listed_in_the_catalogue()
    {
        foreach (var mode in ModeRegistry.All)
        {
            Assert.True(ModeCatalog.TryGet(mode.Id, out var info), $"{mode.Id} is not catalogued");
            Assert.Equal(mode.Id, info.NativeId);
        }
    }

    [Fact]
    public void Registry_count_matches_the_catalogue_native_total()
    {
        Assert.Equal(ModeCatalog.Totals.NativeTotal, ModeRegistry.All.Count);
        Assert.Equal(ModeCatalog.Totals.NativeData, ModeRegistry.All.Count(m => !m.Image));
        Assert.Equal(ModeCatalog.Totals.NativePicture, ModeRegistry.All.Count(m => m.Image));
    }

    [Fact]
    public void Availability_reflects_catalogue_state()
    {
        Assert.Equal(ModeAvailability.Native, ModeCatalog.Availability(ModeCatalog.ById("psk31")));
        Assert.Equal(Ft8Mode.Available ? ModeAvailability.Native : ModeAvailability.Catalog,
            ModeCatalog.Availability(ModeCatalog.ById("ft8")));
        Assert.Equal(ModeAvailability.External, ModeCatalog.Availability(ModeCatalog.ById("varac")));
        Assert.Equal(ModeAvailability.Rx, ModeCatalog.Availability(ModeCatalog.ById("wefax")));
    }

    [Fact]
    public void Every_entry_has_an_ADIF_mode()
    {
        foreach (var info in ModeCatalog.Infos)
        {
            Assert.False(string.IsNullOrWhiteSpace(info.Adif.Mode), $"{info.Id} has no ADIF mode");
        }
    }
}
