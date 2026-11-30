using Eyeware.BeamEyeTracker;
using GazeStick.Models;

namespace GazeStick.Services;

public interface ITrackingService : IDisposable
{
    event Action<GazePoint>? GazeReceived;
    event Action<bool>? ConnectionChanged;
    event Action<string>? ErrorOccurred;
    event Action<ViewportGeometry>? ViewportChanged;
    event Action<string>? TargetDisplayMissing;

    bool IsConnected { get; }
    ViewportGeometry CurrentGeometry { get; }

    string TargetDisplay { get; set; }

    void Start();
    void Stop();

    void RequestGeometryUpdate();
}