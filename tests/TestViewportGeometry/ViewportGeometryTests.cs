using System.Drawing;
using Eyeware.BeamEyeTracker;
using GazeStick.Services;
using Xunit;

namespace TestViewportGeometry;

public class ViewportGeometryTests
{
    [Fact]
    public void PrimaryScreenAtOrigin_ProducesZeroOriginGeometry()
    {
        var bounds = new Rectangle(0, 0, 2560, 1440);
        var geom = BeamTrackingService.ComputeViewportGeometry(bounds);

        Assert.Equal(0, geom.Point00.X);
        Assert.Equal(0, geom.Point00.Y);
        Assert.Equal(2560, geom.Point11.X);
        Assert.Equal(1440, geom.Point11.Y);
    }

    [Fact]
    public void OffsetMonitor_ProducesNonZeroOrigin()
    {
        var bounds = new Rectangle(1920, 0, 2560, 1440);
        var geom = BeamTrackingService.ComputeViewportGeometry(bounds);

        Assert.Equal(1920, geom.Point00.X);
        Assert.Equal(0, geom.Point00.Y);
        Assert.Equal(1920 + 2560, geom.Point11.X);
        Assert.Equal(1440, geom.Point11.Y);
    }

    [Fact]
    public void NegativeOffsetMonitor_ProducesNegativeOrigin()
    {
        var bounds = new Rectangle(-2560, 0, 2560, 1440);
        var geom = BeamTrackingService.ComputeViewportGeometry(bounds);

        Assert.Equal(-2560, geom.Point00.X);
        Assert.Equal(0, geom.Point00.Y);
        Assert.Equal(0, geom.Point11.X);
        Assert.Equal(1440, geom.Point11.Y);
    }

    [Fact]
    public void ResolutionChange_ProducesNewGeometry()
    {
        var before = BeamTrackingService.ComputeViewportGeometry(new Rectangle(0, 0, 2560, 1440));
        var after = BeamTrackingService.ComputeViewportGeometry(new Rectangle(0, 0, 3840, 2160));

        Assert.Equal(3840, after.Point11.X);
        Assert.Equal(2160, after.Point11.Y);
        Assert.Equal(before.Point00.X, after.Point00.X);
        Assert.Equal(before.Point00.Y, after.Point00.Y);
    }

    [Fact]
    public void GeometryIsSymmetricAboutCenter()
    {
        var bounds = new Rectangle(640, 200, 3840, 2160);
        var geom = BeamTrackingService.ComputeViewportGeometry(bounds);

        int cx = (geom.Point00.X + geom.Point11.X) / 2;
        int cy = (geom.Point00.Y + geom.Point11.Y) / 2;

        Assert.Equal(geom.Point11.X - cx, cx - geom.Point00.X);
        Assert.Equal(geom.Point11.Y - cy, cy - geom.Point00.Y);
    }
}
