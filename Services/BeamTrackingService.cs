using Eyeware.BeamEyeTracker;
using GazeStick.Models;
using System.Windows.Forms;

namespace GazeStick.Services;

public sealed class BeamTrackingService : ITrackingService
{
    private API? _api;
    private System.Threading.Timer? _pollTimer;
    private System.Threading.Timer? _geometryPollTimer;
    private System.Threading.Timer? _debounceTimer;
    private double _lastTimestamp = Constants.NullDataTimestamp;
    private bool _disposed;
    private bool _isConnected;

    private ViewportGeometry _currentGeometry;
    private string _targetDisplay = "";
    private System.Threading.Timer? _verifyTimer;

    public event Action<GazePoint>? GazeReceived;
    public event Action<bool>? ConnectionChanged;
    public event Action<string>? ErrorOccurred;
    public event Action<ViewportGeometry>? ViewportChanged;
    public event Action<string>? TargetDisplayMissing;

    public bool IsConnected => _isConnected;
    public ViewportGeometry CurrentGeometry => _currentGeometry;

    public string TargetDisplay
    {
        get => _targetDisplay;
        set
        {
            if (_targetDisplay != value)
            {
                _targetDisplay = value ?? "";
                RequestGeometryUpdate();
            }
        }
    }

    public BeamTrackingService()
    {
        _currentGeometry = ComputeViewportGeometry(ResolveTargetDisplay(""));
    }


    private static bool GeometriesEqual(ViewportGeometry a, ViewportGeometry b)
        => a.Point00.X == b.Point00.X && a.Point00.Y == b.Point00.Y
        && a.Point11.X == b.Point11.X && a.Point11.Y == b.Point11.Y;


    public static ViewportGeometry ComputeViewportGeometry(Rectangle targetBounds)
    {
        return new ViewportGeometry(
            new Eyeware.BeamEyeTracker.Point(targetBounds.Left, targetBounds.Top),
            new Eyeware.BeamEyeTracker.Point(targetBounds.Right, targetBounds.Bottom));
    }

    public static Rectangle ResolveTargetDisplay(string? deviceName)
    {
        var primary = Screen.PrimaryScreen!;
        if (string.IsNullOrWhiteSpace(deviceName))
            return primary.Bounds;

        foreach (var s in Screen.AllScreens)
        {
            if (s.DeviceName.Equals(deviceName, StringComparison.OrdinalIgnoreCase))
                return s.Bounds;
        }
        return primary.Bounds;
    }


    public void Start()
    {
        if (_disposed) return;

        Stop();

        try
        {
            var geom = ComputeViewportGeometry(ResolveTargetDisplay(_targetDisplay));
            _currentGeometry = geom;

            RecreateApi(geom);

            var status = _api!.GetTrackingDataReceptionStatus();
            SetConnected(status == TrackingDataReceptionStatus.ReceivingTrackingData);

            _pollTimer = new System.Threading.Timer(PollGaze, null, 0, 16);

            _geometryPollTimer = new System.Threading.Timer((object? _) => CheckGeometryChange(), null, 10_000, 10_000);

            _debounceTimer = new System.Threading.Timer((object? _) => ApplyPendingUpdate(), null, Timeout.Infinite, Timeout.Infinite);
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke($"Beam API initialization failed: {ex.Message}. Make sure the Beam Eye Tracker app is running.");
            SetConnected(false);
        }
    }

    public void Stop()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;

        _geometryPollTimer?.Dispose();
        _geometryPollTimer = null;

        _debounceTimer?.Dispose();
        _debounceTimer = null;

        _verifyTimer?.Dispose();
        _verifyTimer = null;

        _api?.Dispose();
        _api = null;

        SetConnected(false);
    }

    private void RecreateApi(ViewportGeometry geom)
    {
        _api?.Dispose();
        _api = null;
        _api = new API("GazeStick", geom);
    }


    public void RequestGeometryUpdate()
    {
        if (_disposed) return;

        var newGeom = ComputeViewportGeometry(ResolveTargetDisplay(_targetDisplay));
        if (GeometriesEqual(newGeom, _currentGeometry)) return;

        if (!string.IsNullOrWhiteSpace(_targetDisplay))
        {
            bool found = false;
            foreach (var s in Screen.AllScreens)
            {
                if (s.DeviceName.Equals(_targetDisplay, StringComparison.OrdinalIgnoreCase))
                { found = true; break; }
            }
            if (!found)
                TargetDisplayMissing?.Invoke(_targetDisplay);
        }

        _currentGeometry = newGeom;

        _debounceTimer?.Dispose();
        _debounceTimer = new System.Threading.Timer((object? _) => ApplyPendingUpdate(), null, 2500, Timeout.Infinite);
    }

    private void CheckGeometryChange()
    {
        if (_disposed) return;
        RequestGeometryUpdate();
    }

    private void ApplyPendingUpdate()
    {
        if (_disposed) return;

        try
        {
            Stop();
            Start();

            ViewportChanged?.Invoke(_currentGeometry);

            _verifyTimer?.Dispose();
            _verifyTimer = new System.Threading.Timer((object? _) => VerifySettling(0), null, 2000, Timeout.Infinite);
        }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke($"Viewport geometry update failed: {ex.Message}");
        }
    }

    private void VerifySettling(int pass)
    {
        if (_disposed) return;

        const int MaxPasses = 5;

        if (pass >= MaxPasses) return;

        try
        {
            var geom = ComputeViewportGeometry(ResolveTargetDisplay(_targetDisplay));
            if (!GeometriesEqual(geom, _currentGeometry))
            {
                _currentGeometry = geom;
                Stop();
                Start();
                ViewportChanged?.Invoke(_currentGeometry);
            }

            _verifyTimer?.Dispose();
            _verifyTimer = new System.Threading.Timer((object? _) => VerifySettling(pass + 1), null, 2000, Timeout.Infinite);
        }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke($"Geometry verify failed: {ex.Message}");
        }
    }


    private void PollGaze(object? state)
    {
        var api = _api;
        if (api == null || _disposed) return;

        try
        {
            var status = api.GetTrackingDataReceptionStatus();
            SetConnected(status == TrackingDataReceptionStatus.ReceivingTrackingData);

            if (status != TrackingDataReceptionStatus.ReceivingTrackingData)
                return;

            bool hasNewData = api.WaitForNewTrackingData(ref _lastTimestamp, 1);
            if (!hasNewData) return;

            using var stateSet = api.GetLatestTrackingStateSet();
            var userState = stateSet.UserState;

            if (userState.TimestampInSeconds == Constants.NullDataTimestamp)
                return;

            var gaze = userState.ViewportGaze;
            if (gaze.Confidence == TrackingConfidence.LostTracking)
                return;

            float x = Math.Clamp(gaze.NormalizedPointOfRegard.X, 0.0f, 1.0f);
            float y = Math.Clamp(gaze.NormalizedPointOfRegard.Y, 0.0f, 1.0f);

            GazeReceived?.Invoke(new GazePoint(x, y));
        }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke($"Gaze data polling error: {ex.Message}");
            SetConnected(false);
        }
    }

    private void SetConnected(bool connected)
    {
        if (_isConnected != connected)
        {
            _isConnected = connected;
            ConnectionChanged?.Invoke(connected);
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Stop();
            _disposed = true;
        }
    }
}
