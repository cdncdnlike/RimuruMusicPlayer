using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
using RimuruMusicPlayer.Helpers;
using Windows.Devices.Enumeration;
using Windows.Media.Casting;

namespace RimuruMusicPlayer.Playback;

internal sealed record OutputTarget(DeviceInformation Device, bool IsEndpoint)
{
    public string Name => $"{Device.Name}  ·  {(IsEndpoint ? "Output_Windows" : "Output_Cast").GetLocalized()}";
}

// A snapshot can finish before Windows has discovered a wireless receiver.
// Keep both watchers alive until the dialog closes, including after EnumerationCompleted.
internal sealed class OutputDiscovery : IDisposable
{
    private readonly DispatcherQueue _ui = DispatcherQueue.GetForCurrentThread();
    private readonly Dictionary<DeviceWatcher, bool> _watchers = [];
    private readonly Dictionary<(bool, string), DeviceInformation> _known = [];
    private readonly HashSet<DeviceWatcher> _pending = [];
    public ObservableCollection<OutputTarget> Devices { get; } = [];
    private readonly DispatcherQueueTimer _initialScan;
    public bool Scanning => _pending.Count > 0 && _initialScan.IsRunning;

    public OutputDiscovery()
    {
        // Only bound the progress indicator; late arrivals must remain selectable.
        _initialScan = _ui.CreateTimer();
        _initialScan.Interval = TimeSpan.FromSeconds(10);
        _initialScan.IsRepeating = false;
        _initialScan.Tick += (_, _) => { _pending.Clear(); Changed?.Invoke(); };
    }

    public bool CastFailed { get; private set; }
    public event Action? Changed;

    public void Start()
    {
        _initialScan.Start();
        Watch(false);
        Watch(true);
        Changed?.Invoke();
    }

    private void Watch(bool endpoint)
    {
        DeviceWatcher? watcher = null;
        try
        {
            watcher = endpoint ? DeviceInformation.CreateWatcher(DeviceClass.AudioRender)
                : DeviceInformation.CreateWatcher(CastingDevice.GetDeviceSelector(CastingPlaybackTypes.Audio));
            _watchers.Add(watcher, endpoint);
            _pending.Add(watcher);
            watcher.Added += Added;
            watcher.Updated += Updated;
            watcher.Removed += Removed;
            watcher.EnumerationCompleted += Completed;
            watcher.Stopped += Stopped;
            watcher.Start();
        }
        catch (Exception ex)
        {
            if (watcher != null) _pending.Remove(watcher);
            if (!endpoint) CastFailed = true;
            System.Diagnostics.Trace.TraceError(ex.ToString());
        }
    }

    private void Added(DeviceWatcher sender, DeviceInformation device) => _ui.TryEnqueue(() =>
    {
        if (!_watchers.TryGetValue(sender, out var endpoint)) return;
        _known[(endpoint, device.Id)] = device;
        Publish(endpoint, device);
    });

    private void Updated(DeviceWatcher sender, DeviceInformationUpdate update) => _ui.TryEnqueue(() =>
    {
        if (!_watchers.TryGetValue(sender, out var endpoint) || !_known.TryGetValue((endpoint, update.Id), out var device)) return;
        var oldName = device.Name;
        device.Update(update);
        Publish(endpoint, device, oldName != device.Name);
    });

    private void Publish(bool endpoint, DeviceInformation device, bool renamed = false)
    {
        var old = Devices.FirstOrDefault(d => d.IsEndpoint == endpoint && d.Device.Id == device.Id);
        // A network receiver need not be paired or marked enabled until connection.
        var visible = !string.IsNullOrWhiteSpace(device.Name) && (!endpoint || device.IsEnabled);
        if (old != null && (!visible || renamed)) Devices.Remove(old);
        if (visible && (old == null || renamed))
        {
            var index = endpoint ? Devices.Count : Devices.TakeWhile(d => !d.IsEndpoint).Count();
            Devices.Insert(index, new(device, endpoint));
        }
        Changed?.Invoke();
    }

    private void Removed(DeviceWatcher sender, DeviceInformationUpdate update) => _ui.TryEnqueue(() =>
    {
        if (!_watchers.TryGetValue(sender, out var endpoint)) return;
        _known.Remove((endpoint, update.Id));
        var item = Devices.FirstOrDefault(d => d.IsEndpoint == endpoint && d.Device.Id == update.Id);
        if (item != null) Devices.Remove(item);
        Changed?.Invoke();
    });

    private void Completed(DeviceWatcher sender, object args) => _ui.TryEnqueue(() =>
    {
        if (_pending.Remove(sender)) Changed?.Invoke();
    });

    private void Stopped(DeviceWatcher sender, object args) => _ui.TryEnqueue(() =>
    {
        if (!_watchers.TryGetValue(sender, out var endpoint)) return;
        _pending.Remove(sender);
        if (!endpoint) CastFailed = true;
        Changed?.Invoke();
    });

    public void Dispose()
    {
        _initialScan.Stop();
        foreach (var watcher in _watchers.Keys)
        {
            watcher.Added -= Added;
            watcher.Updated -= Updated;
            watcher.Removed -= Removed;
            watcher.EnumerationCompleted -= Completed;
            watcher.Stopped -= Stopped;
            if (watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                watcher.Stop();
        }
        _watchers.Clear();
        _pending.Clear();
        _known.Clear();
        Changed = null;
    }
}
