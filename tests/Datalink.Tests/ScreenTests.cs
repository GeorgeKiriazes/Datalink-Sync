using Datalink.Core.Protocol;
using Datalink.Core.Transport;
using Xunit;

namespace Datalink.Tests;

public class ScreenTests
{
    const double Vga = 525 / 480.0;  // 640 x 480, which the original used, has 45 more lines than can be seen

    /// <summary>Rows of the lines in the original's synchronizing picture (two bytes 0x55), recorded from DATCRT.EXE.</summary>
    [Theory]
    [InlineData(50, new[] { 105, 130, 156, 182, 208, 259, 285, 311, 337, 362 })]
    [InlineData(60, new[] { 78, 108, 139, 170, 201, 263, 294, 325, 356, 387 })]
    [InlineData(70, new[] { 51, 87, 123, 159, 195, 267, 303, 339, 375, 411 })]
    public void LinesAreWhereTheOriginalDrewThem(double refreshRate, int[] original)
    {
        int[] lines = ScreenFrames.Lines(new(0x55, 0x55), 480, new(refreshRate, Vga));
        Assert.Equal(original.Length, lines.Length);
        Assert.All(original.Zip(lines), pair => Assert.InRange(pair.Second, pair.First - 2, pair.First + 2));
    }

    /// <summary>From a recording of DATCRT.EXE sending these packets at 60 Hz: two bytes a refresh, then 0.2 seconds of darkness.</summary>
    [Fact]
    public void BytesAndPausesAreTheOriginals()
    {
        var dark = new ScreenFrame();
        List<ScreenFrame> expected = [new(0x07, 0x20), new(0, 0), new(0x01, 0xC0), new(0x7F, 0), .. Enumerable.Repeat(dark, 13), new(0x04, 0x62), new(0x29, 0x83), .. Enumerable.Repeat(dark, 13)];
        Assert.Equal(expected, ScreenFrames.From([new Packet("", [7, 0x20, 0, 0, 1, 0xC0, 0x7F]), new Packet("", [4, 0x62, 0x29, 0x83])], new(60, Vga)));
        Assert.Empty(ScreenFrames.Lines(dark, 480, new(60)));
    }

    [Fact]
    public void SynchronizingSignalHasTheOriginalsRhythm()
    {
        var sync = PacketBuilder.Build(WatchModel.Datalink150, new WatchData())[0];
        var frames = ScreenFrames.From([sync], new(60));
        var dark = new ScreenFrame();
        Assert.Equal([new(0x55, 0x55), dark, dark, dark, new(0x55, 0x55)], frames.Take(5));
        Assert.Equal([new(0xAA, 0xAA), dark, new(0xAA, 0xAA)], frames.Skip(4 * 100 + 13).Take(3));
        Assert.Equal(400 + 13 + 40 + 13, frames.Count);
    }

    [Theory]
    [InlineData(48.5, 1.0417)]
    [InlineData(60, 1.0417)]
    [InlineData(75, 1.06)]
    [InlineData(85, 1.06)]
    [InlineData(90.5, Vga)]
    [InlineData(120, 1.06)]
    [InlineData(165, 1.06)]
    public void EveryLineFitsOnTheScreenAndBitsTakeAsLongAsTheWatchExpects(double refreshRate, double blanking)
    {
        var screen = new ScreenTiming(refreshRate, blanking);
        Assert.True(screen.Fits);
        const int height = 1080;
        int[] lines = ScreenFrames.Lines(new(0, screen.BytesPerFrame == 2 ? (byte)0 : null), height, screen);
        Assert.Equal(9 * screen.BytesPerFrame, lines.Length);
        Assert.InRange(lines[0], 0, height);
        Assert.InRange(lines[^1] + ScreenFrames.LineHeight(height), 0, height);
        Assert.InRange((lines[8] - lines[0]) / (height * blanking * refreshRate), 7.9 / 2048, 8.1 / 2048);
        // The next refresh must not start before the last byte has ended with its stop bit.
        Assert.True(2048 / refreshRate >= (screen.BytesPerFrame == 2 ? 22 : 10));
    }

    [Fact]
    public void OtherRefreshRatesAreRefused()
    {
        Assert.False(new ScreenTiming(30).Fits);
        Assert.False(new ScreenTiming(240).Fits);
    }

    [Fact]
    public void LateFramesAreCounted()
    {
        Assert.Equal(0, ScreenFrames.Missed([16.7, 15.9, 17.8], 60));
        Assert.Equal(3, ScreenFrames.Missed([16.7, 33.3, 50.1], 60));
    }
}
