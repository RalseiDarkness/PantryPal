namespace PantryPal.Controls;

public partial class LoadingPlaceholder : ContentView
{
    public static readonly BindableProperty StatusMessageProperty =
        BindableProperty.Create(
            nameof(StatusMessage),
            typeof(string),
            typeof(LoadingPlaceholder),
            "Loading...",
            propertyChanged: OnStatusMessageChanged);

    public LoadingPlaceholder()
    {
        InitializeComponent();
        StatusText.Text = StatusMessage;
    }

    public string StatusMessage
    {
        get => (string)GetValue(StatusMessageProperty);
        set => SetValue(StatusMessageProperty, value);
    }

    private static void OnStatusMessageChanged(
        BindableObject bindable,
        object oldValue,
        object newValue)
    {
        if (bindable is LoadingPlaceholder control)
        {
            control.StatusText.Text = newValue as string ?? string.Empty;
        }
    }
}
