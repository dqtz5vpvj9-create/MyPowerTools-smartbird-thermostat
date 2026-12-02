using Avalonia.Controls;
using MyPowerTools.AvaloniaSdk;

namespace SmartBird.Surface.Views;

internal sealed class SmartBirdWebSurfaceSessionController : IDisposable
{
    private readonly IMptWebSurfaceService? _webSurfaces;
    private readonly string _toolId;
    private readonly string _routeId;
    private readonly Action<Control?> _setView;
    private readonly Action<MptWebSurfaceState, string> _setState;
    private IMptWebSurfaceSession? _session;
    private Uri? _source;
    private bool _replaceOnReload;
    private int _disposed;
    private readonly Avalonia.Threading.DispatcherTimer _loadTimer = new()
    {
        Interval = TimeSpan.FromSeconds(15)
    };

    public SmartBirdWebSurfaceSessionController(
        IMptWebSurfaceService? webSurfaces,
        string toolId,
        string routeId,
        Action<Control?> setView,
        Action<MptWebSurfaceState, string> setState)
    {
        _webSurfaces = webSurfaces;
        _toolId = toolId;
        _routeId = routeId;
        _setView = setView;
        _setState = setState;
        _loadTimer.Tick += OnLoadTimeout;
    }

    public Uri? Source => _source;

    public void SetSource(Uri source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (_webSurfaces is null || Volatile.Read(ref _disposed) != 0)
        {
            return;
        }
        if (_session is not null && _source == source)
        {
            return;
        }

        ReleaseSession();
        try
        {
            var session = _webSurfaces.CreateSession(new MptWebSurfaceRequest(
                _toolId,
                _routeId,
                source,
                []));
            _source = source;
            _session = session;
            session.StateChanged += HandleStateChanged;
            _setView(session.View);
            ShowState(session.State);
        }
        catch (Exception)
        {
            ReleaseSession();
            _setState(MptWebSurfaceState.Unavailable, "无法打开内嵌控制台，请重试或在浏览器中打开。");
        }
    }

    public void Reload(Uri source)
    {
        if (_replaceOnReload) ReleaseSession();
        if (_session is null || _source != source)
        {
            SetSource(source);
            return;
        }
        try
        {
            ShowState(MptWebSurfaceState.Loading);
            _session.Reload();
        }
        catch (Exception)
        {
            ShowState(MptWebSurfaceState.Failed);
        }
    }

    public void Clear() => ReleaseSession();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            ReleaseSession();
        }
    }

    private void HandleStateChanged(object? sender, MptWebSurfaceStateChangedEventArgs eventArguments)
    {
        if (ReferenceEquals(sender, _session)) ShowState(eventArguments.State);
    }

    private void ShowState(MptWebSurfaceState state)
    {
        _loadTimer.Stop();
        _replaceOnReload = state is MptWebSurfaceState.Failed or MptWebSurfaceState.Unavailable;
        if (state == MptWebSurfaceState.Loading) _loadTimer.Start();
        _setState(state, state switch
        {
            MptWebSurfaceState.Unavailable => "内嵌控制台暂不可用，请在浏览器中打开。",
            MptWebSurfaceState.Failed => "控制台加载失败，请重试或在浏览器中打开。",
            _ => ""
        });
    }

    private void OnLoadTimeout(object? sender, EventArgs args)
    {
        _loadTimer.Stop();
        _replaceOnReload = true;
        _setState(MptWebSurfaceState.Failed, "控制台加载超时，请重试或在浏览器中打开。");
    }

    private void ReleaseSession()
    {
        _loadTimer.Stop();
        var session = _session;
        _session = null;
        _source = null;
        if (session is null)
        {
            return;
        }

        session.StateChanged -= HandleStateChanged;
        _setView(null);
        session.Dispose();
    }
}
