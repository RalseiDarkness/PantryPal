using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace PantryPal.Controls;

// Starts the shared looping video only while its host is visible and the media is ready.
public partial class LoadingPlaceholder : ContentView
{
    private const string PulseAnimationName = "LoadingPlaceholderPulse";
    private bool _mediaReady;
    private bool _playRequested;
    private ILogger<LoadingPlaceholder>? _logger;

    // public static readonly BindableProperty StatusMessageProperty =
    //     BindableProperty.Create(
    //         nameof(StatusMessage),
    //         typeof(string),
    //         typeof(LoadingPlaceholder),
    //         "Loading...",
    //         propertyChanged: OnStatusMessageChanged);

    public LoadingPlaceholder()
    {
        InitializeComponent();
        PropertyChanged += OnControlPropertyChanged;
        AnimationPlayer.HandlerChanged += OnAnimationPlayerHandlerChanged;
        LogPlaybackState("Control constructed");
        // StatusText.Text = StatusMessage;
        // PropertyChanged += OnControlPropertyChanged;
        // UpdatePulseAnimation();
    }

    // public string StatusMessage
    // {
    //     get => (string)GetValue(StatusMessageProperty);
    //     set => SetValue(StatusMessageProperty, value);
    // }

    // private static void OnStatusMessageChanged(
    //     BindableObject bindable,
    //     object oldValue,
    //     object newValue)
    // {
    //     if (bindable is LoadingPlaceholder control)
    //     {
    //         control.StatusText.Text = newValue as string ?? string.Empty;
    //     }
    // }

    // private void OnControlPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    // {
    //     if (e.PropertyName == nameof(IsVisible))
    //     {
    //         UpdatePulseAnimation();
    //     }
    // }

    // private void UpdatePulseAnimation()
    // {
    //     this.AbortAnimation(PulseAnimationName);
    //     if (!IsVisible)
    //     {
    //         AnimationPlaceholder.Opacity = 1;
    //         return;
    //     }

    //     new Animation(value => AnimationPlaceholder.Opacity = value, 0.78, 1)
    //         .Commit(
    //             this,
    //             PulseAnimationName,
    //             rate: 16,
    //             length: 850,
    //             easing: Easing.SinInOut,
    //             repeat: () => IsVisible);
    // }

    // Starts playback only while the shared placeholder is visible.
    private void OnControlPropertyChanged(
        object? sender,
        System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(IsVisible))
        {
            return;
        }

        LogPlaybackState("Visibility changed");
        if (IsVisible)
        {
            LogLayoutDiagnostics("Visible");
            TryStartPlayback();
        }
        else if (_mediaReady && AnimationPlayer.Handler is not null)
        {
            _playRequested = false;
            AnimationPlayer.Pause();
            LogPlaybackState("Pause requested");
        }
    }

    // Retries playback when a native handler appears and clears readiness when it is removed.
    private void OnAnimationPlayerHandlerChanged(object? sender, EventArgs e)
    {
        if (AnimationPlayer.Handler is null)
        {
            _mediaReady = false;
            _playRequested = false;
        }

        LogPlaybackState("Handler changed");
        TryStartPlayback();
    }

    // Starts the video after AVPlayer has finished opening its media source.
    private void OnMediaOpened(object? sender, EventArgs e)
    {
        // Windows can raise MediaOpened from a worker thread; MediaElement.Play
        // accesses a WinUI control and must run on the UI thread.
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _mediaReady = true;
            _playRequested = false;
            LogPlaybackState("MediaOpened");
            TryStartPlayback();
        });
    }

    // Clears a pending Play request when the media reaches a stable playback state.
    private void OnAnimationStateChanged(object? sender, EventArgs e)
    {
        if (AnimationPlayer.CurrentState is
            MediaElementState.Playing or
            MediaElementState.Paused or
            MediaElementState.Stopped or
            MediaElementState.Failed)
        {
            _playRequested = false;
        }

        LogPlaybackState("StateChanged");
    }

    // Writes the native playback failure details to the app's debug output.
    private void OnMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _mediaReady = false;
        _playRequested = false;
        LogPlaybackState("MediaFailed", e.ErrorMessage);
    }

    // Starts playback only after the control is visible and the media has opened.
    private void TryStartPlayback()
    {
        if (!IsVisible ||
            AnimationPlayer.Handler is null ||
            !_mediaReady ||
            _playRequested ||
            AnimationPlayer.CurrentState is
                MediaElementState.Playing or
                MediaElementState.Failed)
        {
            return;
        }

        _playRequested = true;
        LogPlaybackState("Play requested");
        LogLayoutDiagnostics("Playback starting");
        AnimationPlayer.Play();
    }

    // Captures control, player, and native view bounds to diagnose rendering issues.
    private void LogLayoutDiagnostics(string eventName)
    {
        var layoutChain = new List<string>();
        Element? current = this;
        while (current is VisualElement visual)
        {
            layoutChain.Add(
                $"{visual.GetType().Name}(Width={visual.Width}, Height={visual.Height}, Bounds={visual.Bounds})");
            current = visual.Parent;
        }

        var platformView = AnimationPlayer.Handler?.PlatformView;
        var nativeLayout = platformView switch
        {
#if MACCATALYST
            UIKit.UIView nativeView =>
                $"NativeViewType={nativeView.GetType().FullName}, " +
                $"NativeBounds={nativeView.Bounds}, NativeFrame={nativeView.Frame}, " +
                $"HasWindow={nativeView.Window is not null}, " +
                $"HasSuperview={nativeView.Superview is not null}, " +
                $"SuperviewType={nativeView.Superview?.GetType().FullName ?? "(none)"}, " +
                $"SuperviewBounds={nativeView.Superview?.Bounds.ToString() ?? "(none)"}, " +
                $"SuperviewFrame={nativeView.Superview?.Frame.ToString() ?? "(none)"}",
#endif
            _ => $"NativePlatformViewType={platformView?.GetType().FullName ?? "(none)"}"
        };

        var message =
            $"[PantryPal] Loading animation layout {eventName}. " +
            $"PlaceholderWidth={Width}, PlaceholderHeight={Height}, PlaceholderBounds={Bounds}, " +
            $"PlayerWidth={AnimationPlayer.Width}, PlayerHeight={AnimationPlayer.Height}, " +
            $"PlayerBounds={AnimationPlayer.Bounds}, LayoutAncestors={string.Join(" -> ", layoutChain)}, " +
            $"{nativeLayout}.";

        WriteDiagnosticMessage(message);
    }

    // Writes playback state and any native error message to the configured logger.
    private void LogPlaybackState(string eventName, string? error = null)
    {
        var source = AnimationPlayer.Source?.ToString() ?? "(none)";
        var handlerType = AnimationPlayer.Handler?.GetType().FullName ?? "(none)";
        var errorMessage = error ?? "(none)";
        var message =
            $"[PantryPal] Loading animation {eventName}. " +
            $"Source={source}, Visible={IsVisible}, " +
            $"HandlerAvailable={AnimationPlayer.Handler is not null}, " +
            $"HandlerType={handlerType}, MediaReady={_mediaReady}, " +
            $"State={AnimationPlayer.CurrentState}, " +
            $"Position={AnimationPlayer.Position}, " +
            $"Duration={AnimationPlayer.Duration}, Error={errorMessage}.";

        WriteDiagnosticMessage(message);
    }

    // Uses the app logger when available, with Debug output as an early-startup fallback.
    private void WriteDiagnosticMessage(string message)
    {
        _logger ??= AnimationPlayer.Handler?.MauiContext?.Services
            .GetService<ILogger<LoadingPlaceholder>>() ??
            Application.Current?.Handler?.MauiContext?.Services
                .GetService<ILogger<LoadingPlaceholder>>();

        if (_logger is not null)
        {
            _logger.LogInformation("{LoadingAnimationDiagnostic}", message);
        }
        else
        {
            Debug.WriteLine(message);
        }
    }
}
