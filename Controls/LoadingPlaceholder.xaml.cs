using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Views;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace PantryPal.Controls;

// the loading animation, a short looping video shown while we wait for the api
// it only plays while it's visible and the video file has finished opening
public partial class LoadingPlaceholder : ContentView
{
    private const string PulseAnimationName = "LoadingPlaceholderPulse";

    // true once the video file is open and ready
    private bool _mediaReady;

    // true after we asked it to play, so we don't ask twice
    private bool _playRequested;

    // writes debug messages, found the first time it's needed
    private ILogger<LoadingPlaceholder>? _logger;

    // public static readonly BindableProperty StatusMessageProperty =
    //     BindableProperty.Create(
    //         nameof(StatusMessage),
    //         typeof(string),
    //         typeof(LoadingPlaceholder),
    //         "Loading...",
    //         propertyChanged: OnStatusMessageChanged);

    // hooks up the events that tell us when it shows, hides, or the player changes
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

    // runs when a property changes, we only care about IsVisible
    // shown means play, hidden means pause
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

    // the handler is the real windows or phone video player behind the maui one
    // if it goes away reset everything, if it shows up try to play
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

    // runs when the video file finishes opening, now it can play
    private void OnMediaOpened(object? sender, EventArgs e)
    {
        // on windows this can run on a background thread
        // anything that touches the screen has to run on the main thread, so switch to it
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _mediaReady = true;
            _playRequested = false;
            LogPlaybackState("MediaOpened");
            TryStartPlayback();
        });
    }

    // runs when the player changes state, once it's playing paused stopped or failed the play request is done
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

    // the video couldn't play, print why
    private void OnMediaFailed(object? sender, MediaFailedEventArgs e)
    {
        _mediaReady = false;
        _playRequested = false;
        LogPlaybackState("MediaFailed", e.ErrorMessage);
    }

    // plays the video, but only if it's visible, ready, and not already playing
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

    // debug only, prints the sizes of the player and everything around it
    // useful when the video is the wrong size or doesn't show up
    private void LogLayoutDiagnostics(string eventName)
    {
        // walk up from this control to the page and write down each size
        var layoutChain = new List<string>();
        Element? current = this;
        while (current is VisualElement visual)
        {
            layoutChain.Add(
                $"{visual.GetType().Name}(Width={visual.Width}, Height={visual.Height}, Bounds={visual.Bounds})");
            current = visual.Parent;
        }

        // on mac also print the real mac view's size, other platforms just print its type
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

    // debug only, prints what the video player is doing right now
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

    // prints a message with the app's logger
    // if the logger isn't ready yet, like right at startup, use Debug.WriteLine instead
    private void WriteDiagnosticMessage(string message)
    {
        // ??= only looks up the logger if we don't have one yet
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
