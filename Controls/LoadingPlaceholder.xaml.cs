namespace PantryPal.Controls;

public partial class LoadingPlaceholder : ContentView
{
    private const string PulseAnimationName = "LoadingPlaceholderPulse";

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
}
