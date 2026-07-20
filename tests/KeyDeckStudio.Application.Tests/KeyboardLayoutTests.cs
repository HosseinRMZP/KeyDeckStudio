using System.Text;
using KeyDeckStudio.Application.KeyboardLayouts;
using KeyDeckStudio.Core.Input;
using KeyDeckStudio.Core.KeyboardLayouts;
using KeyDeckStudio.Infrastructure.KeyboardLayouts;

namespace KeyDeckStudio.Application.Tests;

public sealed class KeyboardLayoutTests
{
    [Fact]
    public async Task BuiltInNumpadLoadsAsValidatedVersionedLayout()
    {
        var repository = new JsonKeyboardLayoutRepository();

        var layout = await repository.GetByIdAsync(
            "standalone-numpad",
            TestContext.Current.CancellationToken);

        Assert.NotNull(layout);
        Assert.Equal(1, layout.Version);
        Assert.Equal(17, layout.Keys.Count);
        Assert.Contains(layout.Keys, key => key.Id == "numpad-enter" && key.IsExtended);
        Assert.Contains(layout.Keys, key => key.Id == "numpad-0" && key.Width == 2);
    }

    [Fact]
    public async Task BuiltInFullSizeAnsiHasCompleteValidatedPhysicalMap()
    {
        var repository = new JsonKeyboardLayoutRepository();
        var layouts = await repository.GetBuiltInAsync(TestContext.Current.CancellationToken);
        var layout = Assert.Single(layouts, item => item.Id == "full-size-ansi-104");

        Assert.Equal(104, layout.Keys.Count);
        Assert.Equal(17, layout.Keys.Count(key => key.Group == KeyboardKeyGroup.Numpad));
        Assert.Equal(104, layout.Keys.Select(key => (key.ScanCode, key.IsExtended)).Distinct().Count());
        Assert.Contains(layout.Keys, key => key.Id == "backspace" && key.Width == 2);
        Assert.Contains(layout.Keys, key => key.Id == "space" && key.Width == 6.25);
        Assert.Contains(layout.Keys, key => key.Id == "numpad-enter" && key.Height == 2);
    }

    [Fact]
    public async Task FullSizeDistinguishesMainAndNumpadKeys()
    {
        var layout = await new JsonKeyboardLayoutRepository().GetByIdAsync(
            "full-size-ansi-104",
            TestContext.Current.CancellationToken);
        var matcher = new KeyboardLayoutMatcher(Assert.IsType<KeyboardLayoutDefinition>(layout));

        Assert.Equal("digit-1", matcher.FindKey(Event(0x02, 0x31, false))?.Id);
        Assert.Equal("numpad-1", matcher.FindKey(Event(0x4f, 0x61, false))?.Id);
        Assert.Equal("main-enter", matcher.FindKey(Event(0x1c, 0x0d, false))?.Id);
        Assert.Equal("numpad-enter", matcher.FindKey(Event(0x1c, 0x0d, true))?.Id);
        Assert.Equal("arrow-up", matcher.FindKey(Event(0x48, 0x26, true))?.Id);
        Assert.Equal("numpad-8", matcher.FindKey(Event(0x48, 0x68, false))?.Id);
    }

    [Fact]
    public async Task BuiltInTklAnsiHasCompleteValidatedPhysicalMapWithoutNumpad()
    {
        var repository = new JsonKeyboardLayoutRepository();
        var layout = await repository.GetByIdAsync(
            "tkl-ansi-87",
            TestContext.Current.CancellationToken);

        Assert.NotNull(layout);
        Assert.Equal(87, layout.Keys.Count);
        Assert.DoesNotContain(layout.Keys, key => key.Group == KeyboardKeyGroup.Numpad);
        Assert.Equal(87, layout.Keys.Select(key => (key.ScanCode, key.IsExtended)).Distinct().Count());
        Assert.Contains(layout.Keys, key => key.Id == "backspace" && key.Width == 2);
        Assert.Contains(layout.Keys, key => key.Id == "space" && key.Width == 6.25);
        Assert.Contains(layout.Keys, key => key.Id == "arrow-up" && key.IsExtended);
        Assert.Contains(layout.Keys, key => key.Id == "print-screen" && key.IsExtended);
    }

    [Fact]
    public async Task TklMapsNavigationButDoesNotClaimNumpadKeys()
    {
        var layout = await new JsonKeyboardLayoutRepository().GetByIdAsync(
            "tkl-ansi-87",
            TestContext.Current.CancellationToken);
        var matcher = new KeyboardLayoutMatcher(Assert.IsType<KeyboardLayoutDefinition>(layout));

        Assert.Equal("digit-1", matcher.FindKey(Event(0x02, 0x31, false))?.Id);
        Assert.Equal("main-enter", matcher.FindKey(Event(0x1c, 0x0d, false))?.Id);
        Assert.Equal("arrow-up", matcher.FindKey(Event(0x48, 0x26, true))?.Id);
        Assert.Null(matcher.FindKey(Event(0x4f, 0x61, false)));
        Assert.Null(matcher.FindKey(Event(0x1c, 0x0d, true)));
    }

    [Fact]
    public async Task BuiltInGenericAnsiRepresentsClassic101KeyLayout()
    {
        var repository = new JsonKeyboardLayoutRepository();
        var layout = await repository.GetByIdAsync(
            "generic-ansi-101",
            TestContext.Current.CancellationToken);

        Assert.NotNull(layout);
        Assert.Equal(101, layout.Keys.Count);
        Assert.Equal(101, layout.Keys.Select(key => (key.ScanCode, key.IsExtended)).Distinct().Count());
        Assert.DoesNotContain(layout.Keys, key => key.Id is "left-windows" or "right-windows" or "application");
        Assert.Contains(layout.Keys, key => key.Id == "space" && key.Width == 9);
        Assert.Equal(17, layout.Keys.Count(key => key.Group == KeyboardKeyGroup.Numpad));
    }

    [Fact]
    public async Task GenericLayoutKeepsMainAndNumpadIdentitiesSeparate()
    {
        var layout = await new JsonKeyboardLayoutRepository().GetByIdAsync(
            "generic-ansi-101",
            TestContext.Current.CancellationToken);
        var matcher = new KeyboardLayoutMatcher(Assert.IsType<KeyboardLayoutDefinition>(layout));

        Assert.Equal("digit-1", matcher.FindKey(Event(0x02, 0x31, false))?.Id);
        Assert.Equal("numpad-1", matcher.FindKey(Event(0x4f, 0x61, false))?.Id);
        Assert.Equal("main-enter", matcher.FindKey(Event(0x1c, 0x0d, false))?.Id);
        Assert.Equal("numpad-enter", matcher.FindKey(Event(0x1c, 0x0d, true))?.Id);
    }

    [Theory]
    [InlineData(0x61)]
    [InlineData(0x23)]
    public async Task NumpadOneMatchesNumLockOnAndOffVirtualKeys(ushort virtualKey)
    {
        var matcher = await CreateNumpadMatcherAsync();
        var keyEvent = Event(scanCode: 0x4f, virtualKey, isExtended: false);

        var key = matcher.FindKey(keyEvent);

        Assert.Equal("numpad-1", key?.Id);
    }

    [Fact]
    public async Task NumberRowOneDoesNotMapToNumpadOne()
    {
        var matcher = await CreateNumpadMatcherAsync();

        var key = matcher.FindKey(Event(scanCode: 0x02, virtualKey: 0x31, isExtended: false));

        Assert.Null(key);
    }

    [Fact]
    public async Task MainEnterDoesNotMapToExtendedNumpadEnter()
    {
        var matcher = await CreateNumpadMatcherAsync();

        var mainEnter = matcher.FindKey(Event(scanCode: 0x1c, virtualKey: 0x0d, isExtended: false));
        var numpadEnter = matcher.FindKey(Event(scanCode: 0x1c, virtualKey: 0x0d, isExtended: true));

        Assert.Null(mainEnter);
        Assert.Equal("numpad-enter", numpadEnter?.Id);
    }

    [Fact]
    public async Task UnknownKeyReturnsNoMapping()
    {
        var matcher = await CreateNumpadMatcherAsync();

        Assert.Null(matcher.FindKey(Event(scanCode: 0x3b, virtualKey: 0x70, isExtended: false)));
    }

    [Fact]
    public void DuplicateKeyIdentifierIsRejected()
    {
        var duplicate = Key("same", 1, 0x1b, row: 0, column: 0);
        var layout = Layout([duplicate, duplicate with { ScanCode = 2, Column = 1 }]);

        Assert.Throws<InvalidDataException>(() => KeyboardLayoutValidator.Validate(layout));
    }

    [Fact]
    public void DuplicateScanAndExtendedMappingIsRejected()
    {
        var layout = Layout([
            Key("first", 1, 0x1b, row: 0, column: 0),
            Key("second", 1, 0x31, row: 0, column: 1),
        ]);

        Assert.Throws<InvalidDataException>(() => KeyboardLayoutValidator.Validate(layout));
    }

    [Fact]
    public async Task UnknownJsonMemberIsRejected()
    {
        const string json = """
            {
              "id":"bad",
              "name":"Bad",
              "version":1,
              "widthUnits":1,
              "heightUnits":1,
              "unexpected":true,
              "keys":[]
            }
            """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        await Assert.ThrowsAsync<System.Text.Json.JsonException>(
            () => JsonKeyboardLayoutRepository.LoadAsync(stream, TestContext.Current.CancellationToken));
    }

    private static async Task<KeyboardLayoutMatcher> CreateNumpadMatcherAsync()
    {
        var layout = await new JsonKeyboardLayoutRepository().GetByIdAsync(
            "standalone-numpad",
            TestContext.Current.CancellationToken);
        return new KeyboardLayoutMatcher(Assert.IsType<KeyboardLayoutDefinition>(layout));
    }

    private static NormalizedKeyEvent Event(ushort scanCode, ushort virtualKey, bool isExtended) =>
        new("kbd_test", scanCode, virtualKey, isExtended, KeyTransition.Down, KeyModifiers.None, false, DateTimeOffset.UtcNow);

    private static KeyboardLayoutDefinition Layout(IReadOnlyList<KeyboardKeyDefinition> keys) =>
        new("test", "Test", 1, 4, 2, keys);

    private static KeyboardKeyDefinition Key(
        string id,
        ushort scanCode,
        ushort virtualKey,
        double row,
        double column) =>
        new(
            id,
            id,
            null,
            scanCode,
            [virtualKey],
            IsExtended: false,
            row,
            column,
            Width: 1,
            Height: 1,
            XOffset: 0,
            YOffset: 0,
            KeyboardKeyGroup.Other,
            NumLockBehavior.None);
}
